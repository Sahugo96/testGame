using System.Collections.Generic;
using System.Linq;
using Game.Network;
using Game.Shared.Content.Dto;
using Game.Shared.Content.Items;
using Game.Shared.Core;
using Game.Shared.Protocol;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Appearance (04, 7.9.1): the server tells the clients which items a player wears in the visible slots — ids only,
    /// sent when the player comes into view and when they change clothes. New slots: face, costume, artifact, totem.
    /// </summary>
    public sealed class AppearanceTests
    {
        private ServerHarness _h;
        private EntityId _warrior;

        [SetUp]
        public void SetUp()
        {
            _h = new ServerHarness();
            _warrior = _h.AddPlayer("warrior");
            _h.Server.Tick();
        }

        private EntitySnapshot Entity(EntityId id) => _h.Player(_warrior).Outbox.World.Entities.First(e => e.Id == id);

        private string LookIn(string slotId)
        {
            int index = _h.Content.VisibleSlots.FindIndex(s => s.Id == slotId);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), slotId + " is not a visible slot");
            return Entity(_warrior).Look[index];
        }

        private void Equip(string itemId) => _h.Send(_warrior, new EquipItemCommand { BagIndex = _h.BagIndexOf(_warrior, itemId) });

        [Test]
        public void Look_ListsWornItemsOfVisibleSlotsOnly()
        {
            Equip("amber_amulet");

            Assert.That(Entity(_warrior).Look.Length, Is.EqualTo(_h.Content.VisibleSlots.Count));
            Assert.That(LookIn("Head"), Is.EqualTo("iron_helm"));
            Assert.That(LookIn("MainHand"), Is.EqualTo("iron_sword"));
            Assert.That(LookIn("Legs"), Is.Null, "nothing is worn on the legs");
            Assert.That(Entity(_warrior).Look, Has.No.Member("amber_amulet"), "a necklace is not seen on the character");
            Assert.That(_h.Content.VisibleSlots.Exists(s => s.SlotType == "Ring" || s.SlotType == "Artifact" || s.SlotType == "Totem"), Is.False);
        }

        [Test]
        public void Look_FollowsEquipment_AndKeepsItsArrayWhileNothingChanges()
        {
            string[] before = Entity(_warrior).Look;
            _h.Server.Tick();
            Assert.That(Entity(_warrior).Look, Is.SameAs(before), "no new array while the clothes are the same");

            _h.Send(_warrior, new UnequipItemCommand { SlotId = "Head" });
            Assert.That(LookIn("Head"), Is.Null);
            Equip("swordsman_helm");
            Assert.That(LookIn("Head"), Is.EqualTo("swordsman_helm"));
        }

        [Test]
        public void OnlyPlayersHaveALook()
        {
            foreach (EntitySnapshot entity in _h.Player(_warrior).Outbox.World.Entities)
            {
                Assert.That(entity.Look == null, Is.EqualTo(entity.Kind != EntityKind.Player), entity.Kind.ToString());
            }
        }

        [Test]
        public void NewSlots_TakeTheirItems()
        {
            Equip("carnival_mask");
            Equip("festive_costume");
            Equip("ember_artifact");
            Equip("wolf_totem");

            Assert.That(LookIn("Face"), Is.EqualTo("carnival_mask"));
            Assert.That(LookIn("Costume"), Is.EqualTo("festive_costume"));
            Assert.That(LookIn("Head"), Is.EqualTo("iron_helm"), "a costume changes the look on the client, the armour stays worn");
            Assert.That(_h.Player(_warrior).Equipment["Artifact"].DefinitionId, Is.EqualTo("ember_artifact"));
            Assert.That(_h.Player(_warrior).Equipment["Totem"].DefinitionId, Is.EqualTo("wolf_totem"));
        }

        [Test]
        public void Look_TravelsOnce_ThenOnlyWhenItChanges()
        {
            var sent = new Dictionary<EntityId, EntitySnapshot>();
            WorldSnapshot first = Roundtrip(sent);
            Assert.That(first.Entities.First(e => e.Id == _warrior).Look, Is.EqualTo(Entity(_warrior).Look));

            _h.Server.Tick();
            int unchangedBytes = ProtocolCodec.EncodeWorld(_h.Player(_warrior).Outbox.World, sent).Length;
            WorldSnapshot second = (WorldSnapshot)ProtocolCodec.Decode(ProtocolCodec.EncodeWorld(_h.Player(_warrior).Outbox.World, sent));
            Assert.That(second.Entities.First(e => e.Id == _warrior).LookOmitted, Is.True, "the same look is not sent again");

            _h.Send(_warrior, new UnequipItemCommand { SlotId = "Head" });
            byte[] changed = ProtocolCodec.EncodeWorld(_h.Player(_warrior).Outbox.World, sent);
            EntitySnapshot after = ((WorldSnapshot)ProtocolCodec.Decode(changed)).Entities.First(e => e.Id == _warrior);
            Assert.That(after.LookOmitted, Is.False);
            Assert.That(after.Look[_h.Content.VisibleSlots.FindIndex(s => s.Id == "Head")], Is.Null);
            Assert.That(changed.Length, Is.GreaterThan(unchangedBytes));
        }

        private WorldSnapshot Roundtrip(Dictionary<EntityId, EntitySnapshot> sent) =>
            (WorldSnapshot)ProtocolCodec.Decode(ProtocolCodec.EncodeWorld(_h.Player(_warrior).Outbox.World, sent));

        [Test]
        public void ItemsWithALook_NameKnownSlots_AndAClosedHelmetHidesTheFace()
        {
            foreach (ItemDefinition item in _h.Content.Items.Values)
            {
                LookComponent look = item.Get<LookComponent>();
                EquipSlotComponent slot = item.Get<EquipSlotComponent>();
                bool visible = slot != null && _h.Content.VisibleSlots.Exists(s => s.SlotType == slot.SlotType);
                Assert.That(look != null, Is.EqualTo(visible), item.Id + ": an item has a look exactly when its slot is seen on the character");
            }
            Assert.That(_h.Content.Items["swordsman_helm"].Get<LookComponent>().Hides, Does.Contain("Face"));
            Assert.That(_h.Content.Items["iron_helm"].Get<LookComponent>().Hides, Is.Empty);
            foreach (EquipmentSlotDto slot in _h.Content.VisibleSlots.Where(s => s.SlotType != "Costume" && s.SlotType != "Face" && !s.IsMainHand && !s.IsOffHand))
            {
                Assert.That(_h.Content.Items["festive_costume"].Get<LookComponent>().Hides, Does.Contain(slot.SlotType), "the costume covers " + slot.SlotType);
            }
        }
    }
}
