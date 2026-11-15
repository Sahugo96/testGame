using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Network;
using Game.Server;
using Game.Server.Items;
using Game.Server.Net;
using Game.Server.Persistence;
using Game.Shared.Content;
using Game.Shared.Core;
using Game.Shared.Protocol;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Module 13: accounts, login, saved characters surviving a restart, migrations, backups, unique items, audit.</summary>
    public sealed class PersistenceTests
    {
        private string _root;

        [SetUp]
        public void SetUp() => _root = Path.Combine(Path.GetTempPath(), "game-saves-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        private FileStorage Storage() => new FileStorage(_root, new TestJsonCodec());

        private static CharacterPersistence Persistence(ServerHarness h, FileStorage storage)
        {
            h.Server.Context.Items.UniqueRegistry = storage;
            return new CharacterPersistence(h.Server, storage, storage, storage);
        }

        [Test]
        public void AccountSettings_FollowTheAccount_ToAnotherServerProcess()
        {
            var h = new ServerHarness();
            CharacterPersistence persistence = Persistence(h, Storage());
            EntityId id = persistence.Enter("ann", "secret1", null, "Аня", "mage", false, out string error, out _);
            Assert.That(error, Is.Null);
            var settings = new AccountSettingsSnapshot
            {
                SchemaVersion = h.Content.Config.AccountSettings.SchemaVersion,
                Bindings = new[] { new KeyBindingSnapshot { BindingId = "CycleTarget/0", Path = "<Keyboard>/f1" } },
                CameraSensitivity = 2f, ZoomSpeed = 1f, UiScale = 1.1f, PanelOpacity = 0.6f, InvertY = true, Nameplates = false,
            };
            h.Send(id, new SetAccountSettingsCommand { Settings = settings });
            persistence.Leave(id);

            // "Another PC": a new server process over the same saves; another character of the same account.
            var restarted = new ServerHarness();
            CharacterPersistence again = Persistence(restarted, Storage());
            EntityId back = again.Enter("ann", "secret1", null, "АняВоин", "warrior", false, out error, out _);
            restarted.Run(restarted.Server.TickInterval);
            AccountSettingsSnapshot sent = restarted.Player(back).Outbox.Replies.OfType<AccountSettingsMessage>().Last().Settings;
            Assert.That((sent.CameraSensitivity, sent.UiScale, sent.PanelOpacity, sent.InvertY, sent.Nameplates), Is.EqualTo((2f, 1.1f, 0.6f, true, false)));
            Assert.That(sent.Bindings.Single().Path, Is.EqualTo("<Keyboard>/f1"));
        }

        [Test]
        public void Market_ShopAndSaleMail_SurviveServerRestart()
        {
            var h = new ServerHarness();
            CharacterPersistence persistence = Persistence(h, Storage());
            EntityId seller = persistence.Enter("ann", "secret1", null, "Аня", "warrior", false, out string error, out _);
            Assert.That(error, Is.Null);
            EntityId spot = h.FindStation(StationTypes.ShopSpot);
            h.PlaceNear(seller, spot, 1f);
            h.Send(seller, new OpenShopCommand { SpotId = spot, TierId = "small", Name = "Лавка" });
            EntityId merchant = h.Player(seller).Outbox.State.Market.MyMerchantId;
            h.PlaceNear(seller, merchant, 1f);
            ItemInstance shards = h.Player(seller).Bag.Get(h.BagIndexOf(seller, "philosopher_stone_shard"));
            h.Send(seller, new ListLotCommand { ItemInstanceId = shards.SourceId, PricePerUnit = 7 });
            persistence.Leave(seller);

            // A new server process over the same folder: the merchant is back on the spot with the lot (same GUID).
            var restarted = new ServerHarness();
            CharacterPersistence again = Persistence(restarted, Storage());
            EntityId buyer = again.Enter("bob", "secret1", null, "Боб", "mage", false, out error, out _);
            restarted.PlaceNear(buyer, restarted.FindStation(StationTypes.Market), 1f);
            restarted.Send(buyer, new MarketSearchCommand { Rarity = -1 });
            LotSnapshot lot = restarted.Player(buyer).Outbox.Replies.OfType<MarketPageMessage>().Last().Lots.Single();
            Assert.That((lot.Item.InstanceId, lot.PricePerUnit, lot.ShopName), Is.EqualTo((shards.SourceId, 7L, "Лавка")));
            Assert.That(restarted.World.Exists(lot.MerchantId), Is.True);

            // Bought while the seller is offline: income waits in the seller's saved mailbox.
            restarted.Send(buyer, new BuyLotCommand { LotId = lot.LotId, Count = 2, PriceVersion = lot.PriceVersion, RequestId = "q" });
            restarted.Player(buyer).Outbox.Rejections.Clear();
            EntityId back = again.Enter("ann", "secret1", null, null, "warrior", false, out error, out _);
            restarted.Run(restarted.Server.TickInterval);
            Assert.That(restarted.Player(back).Outbox.State.Market.UnreadMail, Is.EqualTo(1));
            Assert.That(restarted.Player(back).Outbox.State.Market.MyMerchantId, Is.EqualTo(lot.MerchantId), "still my shop");
        }

        [Test]
        public void FriendRequest_ReachesAnOfflineAccount_AndFriendshipIsSaved()
        {
            var h = new ServerHarness();
            FileStorage storage = Storage();
            CharacterPersistence persistence = Persistence(h, storage);
            EntityId bob = persistence.Enter("bob", "secret1", null, "Боб", "warrior", false, out string error, out _);
            Assert.That(error, Is.Null);
            persistence.Leave(bob);

            EntityId ann = persistence.Enter("ann", "secret1", null, "Аня", "mage", false, out error, out _);
            h.Send(ann, new FriendAddCommand { Name = "боб" });
            Assert.That(h.Player(ann).Outbox.State.Friends.Single().State, Is.EqualTo(FriendState.Outgoing), "Боб is offline: the request waits in his account");

            bob = persistence.Enter("bob", "secret1", null, null, "warrior", false, out error, out _);
            h.Run(h.Server.TickInterval);
            FriendSnapshot request = h.Player(bob).Outbox.State.Friends.Single();
            Assert.That((request.Name, request.State, request.Online), Is.EqualTo(("Аня", FriendState.Incoming, true)));
            h.Send(bob, new FriendRespondCommand { Name = "Аня", Accept = true });
            Assert.That(h.Player(ann).Outbox.State.Friends.Single().State, Is.EqualTo(FriendState.Friend));
            persistence.SaveAll();

            var restarted = new ServerHarness();
            CharacterPersistence again = Persistence(restarted, Storage());
            EntityId back = again.Enter("ann", "secret1", null, null, "mage", false, out error, out _);
            restarted.Run(restarted.Server.TickInterval);
            FriendSnapshot friend = restarted.Player(back).Outbox.State.Friends.Single();
            Assert.That((friend.Name, friend.State, friend.Online), Is.EqualTo(("Боб", FriendState.Friend, false)));

            // A friend's other character is the same account: no second friendship with it.
            EntityId bobMage = again.Enter("bob", "secret1", null, "БобМаг", "mage", false, out error, out _);
            restarted.Send(back, new FriendAddCommand { Name = "БобМаг" });
            Assert.That(restarted.Rejections(back), Does.Contain(RejectReasons.FriendAlready));
            Assert.That(bobMage.IsValid, Is.True);
        }

        [Test]
        public void Character_SurvivesServerRestart()
        {
            var h = new ServerHarness();
            FileStorage storage = Storage();
            CharacterPersistence persistence = Persistence(h, storage);
            EntityId id = persistence.Enter("alice", "secret1", null, "Алиса", "warrior", false, out string error, out string token);
            Assert.That(error, Is.Null);
            Assert.That(token, Is.Not.Null.And.Not.Empty);

            var player = h.Player(id);
            player.Level = 7;
            player.Experience = 123;
            player.AttributePoints = 4;
            player.Attributes[StatId.Strength] = 42f;
            player.Mastery["power_strike"] = 0.77f;
            ItemInstance sword = player.Equipment["MainHand"];
            sword.UpgradeLevel = 5;
            int shardIndex = h.BagIndexOf(id, "philosopher_stone_shard");
            int shards = player.Bag.Get(shardIndex).Count;
            h.World.Transforms.Get(id).Position = new Vec3(12f, 0f, -7f);
            h.Server.Statuses.Apply(id, id, "iron_skin", 1f);
            h.Run(1f);
            float statusLeft = h.Server.Statuses.Find(id, "iron_skin").Remaining;
            persistence.Leave(id);

            // A new server process over the same save folder.
            var restarted = new ServerHarness();
            CharacterPersistence again = Persistence(restarted, Storage());
            EntityId back = again.Enter("alice", "secret1", null, "ignored", "warrior", false, out error, out _);
            Assert.That(error, Is.Null);
            var restored = restarted.Player(back);
            Assert.That(restored.Level, Is.EqualTo(7));
            Assert.That(restored.Experience, Is.EqualTo(123));
            Assert.That(restored.AttributePoints, Is.EqualTo(4));
            Assert.That(restored.Attributes[StatId.Strength], Is.EqualTo(42f));
            Assert.That(restored.Mastery["power_strike"], Is.EqualTo(0.77f).Within(0.0001f));
            Assert.That(restored.Equipment["MainHand"].SourceId, Is.EqualTo(sword.SourceId), "the same item instance (GUID)");
            Assert.That(restored.Equipment["MainHand"].UpgradeLevel, Is.EqualTo(5));
            Assert.That(restored.Bag.Get(shardIndex).Count, Is.EqualTo(shards));
            Assert.That(restarted.World.Transforms.Get(back).Position.X, Is.EqualTo(12f));
            Assert.That(restarted.World.Identities.Get(back).DisplayName, Is.EqualTo("Алиса"));
            Assert.That(restarted.Server.Statuses.Find(back, "iron_skin").Remaining, Is.EqualTo(statusLeft).Within(0.001f), "status time ran only online");
        }

        [Test]
        public void Login_WrongPassword_Token_NameTaken_SecondLoginReplaces()
        {
            var h = new ServerHarness();
            CharacterPersistence persistence = Persistence(h, Storage());
            EntityId alice = persistence.Enter("alice", "secret1", null, "Алиса", "mage", false, out _, out string token);

            EntityId again = persistence.Enter("alice", "secret1", null, "Алиса", "mage", false, out string error, out _);
            Assert.That(error, Is.Null);
            Assert.That(h.Server.GetPlayer(alice), Is.Null, "the second login replaced the first session");
            persistence.Leave(again);

            persistence.Enter("alice", "wrong", null, "x", "mage", false, out error, out _);
            Assert.That(error, Is.EqualTo(LoginErrors.WrongPassword));

            EntityId byToken = persistence.Enter("alice", null, token, null, "mage", false, out error, out _);
            Assert.That(error, Is.Null, "the session token replaces the password");
            persistence.Leave(byToken);

            persistence.Enter("bob", "secret2", null, "алиса", "mage", false, out error, out _);
            Assert.That(error, Is.EqualTo(LoginErrors.NameTaken), "names are unique per world, case-insensitive");

            persistence.Enter("b", "secret2", null, "Боб", "mage", false, out error, out _);
            Assert.That(error, Is.EqualTo(LoginErrors.BadLogin));
        }

        [Test]
        public void AutoLootSetting_IsSavedWithTheAccount()
        {
            var h = new ServerHarness();
            FileStorage storage = Storage();
            CharacterPersistence persistence = Persistence(h, storage);
            EntityId id = persistence.Enter("gina", "secret1", null, "Джина", "mage", false, out _, out _);
            h.Send(id, new SetAutoLootCommand { Enabled = false });
            persistence.Leave(id);

            var restarted = new ServerHarness();
            EntityId back = Persistence(restarted, Storage()).Enter("gina", "secret1", null, "ДжинаВоин", "warrior", false, out _, out _);
            Assert.That(restarted.Player(back).AutoLoot, Is.False, "an account setting: the same for every character");
        }

        [Test]
        public void Account_StoresOnlyASaltedHash()
        {
            var h = new ServerHarness();
            FileStorage storage = Storage();
            Persistence(h, storage).Enter("carol", "my-password", null, "Кэрол", "mage", false, out _, out _);
            string text = File.ReadAllText(Directory.GetFiles(Path.Combine(_root, "accounts")).Single());
            Assert.That(text, Does.Not.Contain("my-password"));
            AccountRecord account = storage.LoadAccount("carol");
            Assert.That(PasswordHasher.Verify("my-password", account.PasswordHash, account.PasswordSalt, account.PasswordIterations), Is.True);
        }

        [Test]
        public void OldSave_IsMigrated()
        {
            FileStorage storage = Storage();
            var old = new CharacterRecord { SchemaVersion = 0, AccountLogin = "dave", ClassId = "mage", DisplayName = "Дейв", CharacterId = "c1", Level = 3 };
            storage.SaveCharacter(old);
            string path = Directory.GetFiles(Path.Combine(_root, "characters"), "*.json", SearchOption.AllDirectories).Single();
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"SchemaVersion\": 2", "\"SchemaVersion\": 0"));

            CharacterRecord loaded = storage.LoadCharacter("dave", "mage");
            Assert.That(loaded.SchemaVersion, Is.EqualTo(CharacterMigrations.Current));
            Assert.That(loaded.Statuses, Is.Not.Null);
            Assert.That(loaded.Level, Is.EqualTo(3));
        }

        [Test]
        public void Backup_CopiesSaves_AndKeepsTheNewest()
        {
            FileStorage storage = Storage();
            storage.SaveAccount(new AccountRecord { Login = "erin" });
            for (int i = 0; i < 4; i++)
            {
                storage.Backup(2);
            }
            string[] backups = Directory.GetDirectories(Path.Combine(_root, "backups"));
            Assert.That(backups.Length, Is.EqualTo(2));
            Assert.That(Directory.GetFiles(Path.Combine(backups[0], "accounts")).Length, Is.EqualTo(1));
        }

        [Test]
        public void UniqueItem_CannotExistTwice_EvenUnderARace()
        {
            FileStorage storage = Storage();
            int winners = 0;
            Parallel.For(0, 32, i =>
            {
                if (storage.TryReserve("divine_test", Guid.NewGuid().ToString("N"), "owner" + i))
                {
                    Interlocked.Increment(ref winners);
                }
            });
            Assert.That(winners, Is.EqualTo(1));
            Assert.That(Storage().OwnerOf("divine_test"), Is.Not.Null, "the registry is on disk");

            var h = new ServerHarness();
            h.Server.Context.Items.UniqueRegistry = Storage();
            h.Content.Items["amber_amulet"].Rarity = Rarity.Divine;
            ItemInstance first = h.Server.Context.Items.Create("amber_amulet", 1, "a", 0f);
            ItemInstance second = h.Server.Context.Items.Create("amber_amulet", 1, "b", 0f);
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.Null, "a second divine instance is refused");
            Assert.That(h.Audit.Entries.Any(e => e.Action == AuditActions.UniqueRefused), Is.True);
        }

        [Test]
        public void FileAudit_WritesLines()
        {
            var audit = new FileAuditLog(Path.Combine(_root, "audit"));
            audit.Write(new AuditEntry { Action = AuditActions.Create, ActorId = "c1", InstanceId = "i1", DefinitionId = "iron_sword", Count = 1 });
            string file = Directory.GetFiles(Path.Combine(_root, "audit")).Single();
            Assert.That(File.ReadAllText(file), Does.Contain("iron_sword"));
        }

        [Test]
        public void Network_LoginSaveReconnect()
        {
            var h = new ServerHarness();
            CharacterPersistence persistence = Persistence(h, Storage());
            using (var host = new ServerNetworkHost(h.Server, 0, persistence))
            {
                NetworkClientSession first = NetworkClientSession.Connect("127.0.0.1", host.Port, "Фрэнк", "mage", "frank", "pass1", null);
                Pump(h, host, () => { Drain(first); return first.IsWelcomed; });
                h.Player(first.PlayerId).Level = 9;
                string token = first.Token;
                first.Dispose();
                Pump(h, host, () => host.ConnectedPlayers == 0);

                using (NetworkClientSession second = NetworkClientSession.Connect("127.0.0.1", host.Port, null, "mage", "frank", null, token))
                {
                    Pump(h, host, () => { Drain(second); return second.IsWelcomed; });
                    Assert.That(h.Player(second.PlayerId).Level, Is.EqualTo(9));
                }
                using (NetworkClientSession wrong = NetworkClientSession.Connect("127.0.0.1", host.Port, null, "mage", "frank", "nope", null))
                {
                    Pump(h, host, () => { Drain(wrong); return wrong.Error != null; });
                    Assert.That(wrong.Error, Is.EqualTo(LoginErrors.WrongPassword));
                }
            }
        }

        [Test]
        public void OneAccount_CannotNameTwoOfItsCharactersAlike()
        {
            var h = new ServerHarness();
            CharacterPersistence persistence = Persistence(h, Storage());
            EntityId mage = persistence.Enter("ann", "secret1", null, "Аня", "mage", false, out string error, out _);
            Assert.That(error, Is.Null);

            EntityId warrior = persistence.Enter("ann", "secret1", null, "аня", "warrior", false, out error, out _);
            Assert.That(warrior.IsValid, Is.False, "mail, shops and orders are addressed by name: a name is one character");
            Assert.That(error, Is.EqualTo(LoginErrors.NameTaken));
            Assert.That(h.Player(mage), Is.Not.Null, "the refused name did not kick the account's character that is in the game");

            warrior = persistence.Enter("ann", "secret1", null, "АняВоин", "warrior", false, out error, out _);
            Assert.That(error, Is.Null);
            Assert.That(h.World.Identities.Get(warrior).DisplayName, Is.EqualTo("АняВоин"));
        }

        [Test]
        public void OldSave_WithTwoCharactersUnderOneName_SecondIsRenamed_AndMailStaysWithTheFirst()
        {
            // A save made before v36: the account's mage and warrior are both "Аня", the name index does not know the class.
            FileStorage storage = Storage();
            var first = new ServerHarness();
            CharacterPersistence setup = Persistence(first, storage);
            setup.Leave(setup.Enter("ann", "secret1", null, "Аня", "mage", false, out string error, out _));
            setup.Leave(setup.Enter("ann", "secret1", null, "АняВоин", "warrior", false, out error, out _));
            Assert.That(error, Is.Null);
            CharacterRecord record = storage.LoadCharacter("ann", "warrior");
            record.DisplayName = "Аня";
            storage.SaveCharacter(record);
            File.WriteAllText(Path.Combine(_root, "names.json"), new TestJsonCodec().ToJson(new NameIndexRecord
            {
                Entries = new[] { new NameEntryRecord { Name = "аня", Login = "ann" } },
            }));

            var h = new ServerHarness();
            CharacterPersistence persistence = Persistence(h, Storage());
            EntityId bob = persistence.Enter("bob", "secret1", null, "Боб", "mage", false, out error, out _);
            h.PlaceNear(bob, h.FindStation(StationTypes.Mailbox), 1f);
            h.Send(bob, new SendMailCommand { Recipient = "Аня", Subject = "x", Gold = 5, RequestId = "1" });
            Assert.That(h.Rejections(bob), Is.Empty);

            EntityId mage = persistence.Enter("ann", "secret1", null, null, "mage", false, out error, out _);
            Assert.That(h.World.Identities.Get(mage).DisplayName, Is.EqualTo("Аня"), "the first to enter keeps the name");
            Assert.That(Letters(h, mage), Is.EqualTo(1));

            EntityId warrior = persistence.Enter("ann", "secret1", null, null, "warrior", false, out error, out _);
            Assert.That(error, Is.Null);
            Assert.That(h.World.Identities.Get(warrior).DisplayName, Is.EqualTo("Аня2"));
            Assert.That(Letters(h, warrior), Is.EqualTo(0), "the letter to Аня is not this character's");
            Assert.That(h.Player(warrior).Outbox.Chat.Any(m => m.TextKey == NotificationKeys.CharacterRenamed && m.SenderName == "Аня2"), Is.True);
            persistence.Leave(warrior);

            // The new name is saved: next time nothing is renamed again.
            var restarted = new ServerHarness();
            CharacterPersistence again = Persistence(restarted, Storage());
            EntityId back = again.Enter("ann", "secret1", null, null, "warrior", false, out error, out _);
            Assert.That(restarted.World.Identities.Get(back).DisplayName, Is.EqualTo("Аня2"));
            Assert.That(restarted.Player(back).Outbox.Chat.Any(m => m.TextKey == NotificationKeys.CharacterRenamed), Is.False);
        }

        private static int Letters(ServerHarness h, EntityId player)
        {
            h.PlaceNear(player, h.FindStation(StationTypes.Mailbox), 1f);
            h.Send(player, new ViewMailboxCommand());
            return h.Player(player).Outbox.Replies.OfType<MailboxMessage>().Last().Mail.Length;
        }

        private static void Drain(NetworkClientSession session)
        {
            while (session.TryReceive(out _))
            {
            }
        }

        private static void Pump(ServerHarness h, ServerNetworkHost host, Func<bool> done)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 8000)
            {
                host.Poll();
                h.Server.Tick();
                if (done())
                {
                    return;
                }
                Thread.Sleep(2);
            }
            Assert.Fail("Timed out waiting for the network");
        }
    }
}
