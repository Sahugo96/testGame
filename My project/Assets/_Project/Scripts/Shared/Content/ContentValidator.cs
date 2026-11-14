using System;
using System.Collections.Generic;
using Game.Shared.Content.Dto;
using Game.Shared.Content.Items;

namespace Game.Shared.Content
{
    /// <summary>Cross-reference checks (01, 7.10 principle 6): broken links, missing required fields and component dependencies.</summary>
    public static class ContentValidator
    {
        public static void Validate(ContentDatabase db, ItemComponentRegistry registry, ICollection<string> knownEffectKeys, List<string> errors)
        {
            GameConfig cfg = db.Config;
            if (cfg.TickRate <= 0)
            {
                errors.Add("config: TickRate must be > 0");
            }
            if (db.BagSections.Count == 0 || db.BagSize <= 0)
            {
                errors.Add("bag_sections: at least one section with Size > 0 is required");
            }
            if (cfg.DefaultPort <= 0 || cfg.NetworkWorldEveryTicks <= 0 || cfg.NetworkStateEveryTicks <= 0 || cfg.MaxPlayerNameLength <= 0)
            {
                errors.Add("config: DefaultPort, NetworkWorldEveryTicks, NetworkStateEveryTicks, MaxPlayerNameLength must be > 0");
            }
            if (cfg.DuelRequestRange <= 0f || cfg.DuelRequestSeconds <= 0f || cfg.DuelCountdownSeconds < 0f || cfg.DuelMaxSeconds <= 0f
                || cfg.DuelRadius <= 0f || cfg.DuelLoserHealth <= 0f || cfg.PvpDamageMultiplier <= 0f)
            {
                errors.Add("config: Duel* values and PvpDamageMultiplier must be > 0 (DuelCountdownSeconds ≥ 0)");
            }
            if (cfg.GroupMaxSize < 2 || cfg.GroupInviteSeconds <= 0f || cfg.LootVoteSeconds <= 0f || cfg.LootVoteRepeatSeconds < 0f
                || cfg.LootRadius <= 0f || cfg.GroupLogSize <= 0)
            {
                errors.Add("config: GroupMaxSize ≥ 2; GroupInviteSeconds, LootVoteSeconds, LootRadius, GroupLogSize > 0; LootVoteRepeatSeconds ≥ 0");
            }
            if (cfg.GroupXpGapShares == null || cfg.GroupXpGapShares.Length == 0 || cfg.GroupXpGapShares[0] != 1f
                || System.Array.Exists(cfg.GroupXpGapShares, v => v < 0f || v > 1f))
            {
                errors.Add("config: GroupXpGapShares must start with 1 and hold values in [0, 1]");
            }
            if (cfg.InterestRadius <= 0f || cfg.InterestCellSize <= 0f || cfg.MetricsWindowTicks <= 0 || cfg.MetricsLogSeconds <= 0f)
            {
                errors.Add("config: InterestRadius, InterestCellSize, MetricsWindowTicks, MetricsLogSeconds must be > 0");
            }
            if (cfg.AutosaveSeconds <= 0f || cfg.PasswordIterations <= 0 || cfg.MinPasswordLength <= 0 || cfg.SessionTokenHours <= 0f || cfg.BackupsToKeep <= 0)
            {
                errors.Add("config: AutosaveSeconds, PasswordIterations, MinPasswordLength, SessionTokenHours, BackupsToKeep must be > 0");
            }
            if (cfg.SkillBarRows <= 0 || cfg.SkillBarSlotsPerRow <= 0 || cfg.ConsumableBarSlots <= 0 || cfg.LoadoutCount <= 0)
            {
                errors.Add("config: SkillBarRows, SkillBarSlotsPerRow, ConsumableBarSlots, LoadoutCount must be > 0");
            }
            if (cfg.EmoteCooldownSeconds < 0f)
            {
                errors.Add("config: EmoteCooldownSeconds must be ≥ 0");
            }
            var emoteIds = new HashSet<string>();
            foreach (EmoteDto emote in cfg.Emotes ?? new EmoteDto[0])
            {
                if (string.IsNullOrEmpty(emote.Id) || string.IsNullOrEmpty(emote.NameKey))
                {
                    errors.Add("config: an emote needs Id and NameKey");
                }
                else if (!emoteIds.Add(emote.Id))
                {
                    errors.Add($"config: emote '{emote.Id}' is listed twice");
                }
            }
            if (cfg.MaxCommandsPerTick <= 0 || cfg.HelloTimeoutSeconds <= 0f)
            {
                errors.Add("config: MaxCommandsPerTick and HelloTimeoutSeconds must be > 0");
            }
            if (cfg.LootSeconds <= 0f || cfg.LootScatterRadius < 0f)
            {
                errors.Add("config: LootSeconds must be > 0 and LootScatterRadius ≥ 0");
            }
            if (cfg.RaidSubgroupSize <= 0 || cfg.RaidMaxSize < cfg.GroupMaxSize || cfg.RaidMaxSize % cfg.RaidSubgroupSize != 0)
            {
                errors.Add("config: RaidMaxSize ≥ GroupMaxSize and a multiple of RaidSubgroupSize");
            }
            if (cfg.ChatMaxLength <= 0 || cfg.ChatMinIntervalSeconds < 0f || cfg.FriendsMax <= 0 || cfg.TradeRange <= 0f || cfg.TradeRequestSeconds <= 0f || cfg.TradeMaxItems <= 0 || cfg.TradeMoveTolerance <= 0f)
            {
                errors.Add("config: chat, friends and trade limits must be positive (ChatMinIntervalSeconds ≥ 0)");
            }
            if (cfg.ChatTabsMax <= 0 || cfg.ChatTabNameMax <= 0 || db.DefaultChatTabs.Length == 0 || db.DefaultChatTabs.Length > cfg.ChatTabsMax)
            {
                errors.Add("config: ChatTabsMax > 0, ChatTabNameMax > 0, 1..ChatTabsMax ChatDefaultTabs");
            }
            foreach (Game.Shared.Protocol.ChatTabSnapshot tab in db.DefaultChatTabs)
            {
                if (string.IsNullOrEmpty(tab.NameKey) || tab.Channels.Length == 0)
                {
                    errors.Add("config.ChatDefaultTabs: every tab needs a NameKey and at least one channel");
                }
            }
            if (cfg.ThreatPerDamage <= 0f || cfg.HealThreatFactor < 0f)
            {
                errors.Add("config: ThreatPerDamage must be > 0 and HealThreatFactor ≥ 0");
            }
            if (cfg.InteractRange <= 0f)
            {
                errors.Add("config: InteractRange must be > 0");
            }
            if (db.MaxLevel == 0)
            {
                errors.Add("levels: the level table is empty");
            }
            ValidateUpgradeRules(db, errors);
            ValidateRecipes(db, errors);
            ValidateStatuses(db, errors);
            ValidateAi(db, errors);
            ValidateSettings(db, errors);
            ValidateMarket(db, errors);
            ValidateItemsModule11(db, errors);
            if (!db.Classes.ContainsKey(cfg.DefaultClassId ?? string.Empty))
            {
                errors.Add($"config: DefaultClassId '{cfg.DefaultClassId}' is not a class");
            }

            foreach (SkillDefinition skill in db.Skills.Values)
            {
                if (skill.Default == null)
                {
                    errors.Add($"skill '{skill.Id}': Default variant is required");
                }
                if (string.IsNullOrEmpty(skill.NameKey))
                {
                    errors.Add($"skill '{skill.Id}': NameKey is empty");
                }
                foreach (SkillVariant variant in new[] { skill.Default, skill.Empowered, skill.Weakened })
                {
                    if (variant == null)
                    {
                        continue;
                    }
                    foreach (EffectDefinition effect in variant.Effects)
                    {
                        if (effect.Key == null || !knownEffectKeys.Contains(effect.Key))
                        {
                            errors.Add($"skill '{skill.Id}': unknown effect '{effect.Key}'");
                        }
                    }
                }
            }
            foreach (SkillMasteryRule rule in db.MasteryRules.Values)
            {
                if (!db.Skills.ContainsKey(rule.SkillId))
                {
                    errors.Add($"skill_mastery: unknown skill '{rule.SkillId}'");
                }
            }

            var slotTypes = new HashSet<string>();
            foreach (EquipmentSlotDto slot in db.EquipmentSlots)
            {
                slotTypes.Add(slot.SlotType);
            }
            foreach (ItemDefinition item in db.Items.Values)
            {
                if (string.IsNullOrEmpty(item.NameKey))
                {
                    errors.Add($"item '{item.Id}': NameKey is empty");
                }
                foreach (ItemComponent component in item.Components)
                {
                    foreach (string required in registry.GetRequirements(component.Type))
                    {
                        if (!item.HasType(required))
                        {
                            errors.Add($"item '{item.Id}': component '{component.Type}' requires '{required}'");
                        }
                    }
                }
                EquipSlotComponent equipSlot = item.Get<EquipSlotComponent>();
                if (equipSlot != null && !slotTypes.Contains(equipSlot.SlotType))
                {
                    errors.Add($"item '{item.Id}': unknown slot type '{equipSlot.SlotType}'");
                }
                LookComponent look = item.Get<LookComponent>();
                if (look != null)
                {
                    foreach (string hidden in look.Hides)
                    {
                        if (!slotTypes.Contains(hidden))
                        {
                            errors.Add($"item '{item.Id}': Look.Hides names unknown slot type '{hidden}'");
                        }
                    }
                    if (equipSlot != null && !db.EquipmentSlots.Exists(s => s.SlotType == equipSlot.SlotType && s.Visible))
                    {
                        errors.Add($"item '{item.Id}': has a Look, but slot type '{equipSlot.SlotType}' is not visible on the character");
                    }
                }
                if (item.Has<EquipmentComponent>() && equipSlot == null)
                {
                    errors.Add($"item '{item.Id}': Equipment needs an EquipSlot");
                }
                if (db.SectionIndexFor(item.Category) < 0)
                {
                    errors.Add($"item '{item.Id}': no backpack section takes category '{item.Category}'");
                }
                UpgradeableComponent upgradeable = item.Get<UpgradeableComponent>();
                if (upgradeable != null && !db.UpgradeRules.ContainsKey(upgradeable.RulesId ?? string.Empty))
                {
                    errors.Add($"item '{item.Id}': unknown upgrade rules '{upgradeable.RulesId}'");
                }
                foreach (string classId in item.ClassRestriction)
                {
                    if (!db.Classes.ContainsKey(classId))
                    {
                        errors.Add($"item '{item.Id}': unknown class '{classId}' in ClassRestriction");
                    }
                }
            }

            foreach (ClassDefinition cls in db.Classes.Values)
            {
                foreach (ClassSkill skill in cls.Skills)
                {
                    if (!db.Skills.ContainsKey(skill.SkillId))
                    {
                        errors.Add($"class '{cls.Id}': unknown skill '{skill.SkillId}'");
                    }
                }
                foreach (StartingItemDto start in cls.StartingItems)
                {
                    if (!db.Items.ContainsKey(start.ItemId))
                    {
                        errors.Add($"class '{cls.Id}': unknown starting item '{start.ItemId}'");
                    }
                }
            }

            foreach (MobDto mob in db.Mobs.Values)
            {
                foreach (MobDropDto drop in mob.Drops ?? new MobDropDto[0])
                {
                    if (!db.Items.ContainsKey(drop.ItemId ?? string.Empty))
                    {
                        errors.Add($"mob '{mob.Id}': unknown drop item '{drop.ItemId}'");
                    }
                }
            }
            if (db.World != null)
            {
                foreach (SpawnDto spawn in db.World.Spawns ?? new SpawnDto[0])
                {
                    if (!db.Mobs.ContainsKey(spawn.MobId))
                    {
                        errors.Add($"world: unknown mob '{spawn.MobId}'");
                    }
                }
                foreach (StationDto station in db.World.Stations ?? new StationDto[0])
                {
                    if (station.Type != StationTypes.Anvil && station.Type != StationTypes.Whetstone && station.Type != StationTypes.Market
                        && station.Type != StationTypes.Mailbox && station.Type != StationTypes.ShopSpot)
                    {
                        errors.Add($"world: unknown station type '{station.Type}' of '{station.Id}'");
                    }
                }
            }
            else
            {
                errors.Add("world: file is missing");
            }
        }

        /// <summary>Module 11: currencies, affix pools, sockets and ingredients, socket limits per slot group.</summary>
        /// <summary>Module 17: account settings limits are consistent; graphics presets name a quality level and sane values.</summary>
        private static void ValidateSettings(ContentDatabase db, List<string> errors)
        {
            AccountSettingsDefaultsDto s = db.Config.AccountSettings;
            if (s == null)
            {
                errors.Add("config.AccountSettings is required");
                return;
            }
            if (s.SchemaVersion <= 0 || s.MaxBindings <= 0 || s.MaxBindingIdLength <= 0 || s.MaxPathLength <= 0
                || !InRange(s.CameraSensitivity, s.CameraSensitivityMin, s.CameraSensitivityMax) || s.CameraSensitivityMin <= 0f
                || !InRange(s.ZoomSpeed, s.ZoomSpeedMin, s.ZoomSpeedMax) || s.ZoomSpeedMin <= 0f
                || !InRange(s.UiScale, s.UiScaleMin, s.UiScaleMax) || s.UiScaleMin <= 0f
                || !InRange(s.PanelOpacity, s.PanelOpacityMin, 1f) || s.PanelOpacityMin <= 0f)
            {
                errors.Add("config.AccountSettings: positive limits, every default within its Min..Max");
            }
            var ids = new HashSet<string>();
            foreach (GraphicsPresetDto preset in db.Config.GraphicsPresets ?? new GraphicsPresetDto[0])
            {
                if (string.IsNullOrEmpty(preset.Id) || !ids.Add(preset.Id) || string.IsNullOrEmpty(preset.NameKey) || string.IsNullOrEmpty(preset.QualityLevel)
                    || preset.RenderScale <= 0f || preset.ShadowDistance < 0f || preset.Msaa < 1 || preset.LodBias <= 0f || preset.MinVideoMemoryMb < 0)
                {
                    errors.Add($"config.GraphicsPresets '{preset.Id}': unique Id, NameKey, QualityLevel, RenderScale > 0, Msaa ≥ 1, LodBias > 0");
                }
            }
            if (ids.Count == 0 || db.Config.FpsLimits == null || db.Config.FpsLimits.Length == 0 || db.Config.ResolutionConfirmSeconds <= 0f)
            {
                errors.Add("config: GraphicsPresets, FpsLimits and ResolutionConfirmSeconds are required");
            }
        }

        private static bool InRange(float value, float min, float max) => min <= value && value <= max;

        /// <summary>Module 20: shop levels, merchant look when there are shop spots, positive market and mail limits.</summary>
        private static void ValidateMarket(ContentDatabase db, List<string> errors)
        {
            GameConfig cfg = db.Config;
            var tiers = new HashSet<string>();
            foreach (ShopTierDto tier in cfg.ShopTiers ?? new ShopTierDto[0])
            {
                if (string.IsNullOrEmpty(tier.Id) || !tiers.Add(tier.Id) || string.IsNullOrEmpty(tier.NameKey))
                {
                    errors.Add($"config.ShopTiers '{tier.Id}': unique Id and NameKey are required");
                }
                if (tier.Commission < 0f || tier.Commission >= 1f || tier.MaxLots <= 0 || tier.DurationHours <= 0f || tier.RentCost < 0)
                {
                    errors.Add($"config.ShopTiers '{tier.Id}': Commission in [0, 1), MaxLots > 0, DurationHours > 0, RentCost ≥ 0");
                }
            }
            if (tiers.Count == 0)
            {
                errors.Add("config.ShopTiers: at least one shop level");
            }
            bool hasSpots = Array.Exists(db.World?.Stations ?? new StationDto[0], s => s.Type == StationTypes.ShopSpot);
            if (hasSpots && (db.World.MerchantVisual == null || string.IsNullOrEmpty(db.World.MerchantVisual.Id)))
            {
                errors.Add("world: MerchantVisual is required when there are shop spots");
            }
            if (cfg.ShopNameMax <= 0 || cfg.MarketPriceMax <= 0 || cfg.MarketPageSize <= 0 || cfg.MarketSearchMinIntervalSeconds < 0f
                || cfg.MarketRequestMemory <= 0 || cfg.MailExpireDays <= 0f || cfg.MailboxMax <= 0 || cfg.MailMaxAttachments <= 0
                || cfg.MailFeePerAttachment < 0 || cfg.MailSubjectMax <= 0 || cfg.MailBodyMax <= 0 || cfg.UpgradeOrderHours <= 0f || cfg.UpgradeOrdersMax <= 0)
            {
                errors.Add("config: market, mail and upgrade order limits must be positive");
            }
        }

        private static void ValidateItemsModule11(ContentDatabase db, List<string> errors)
        {
            GameConfig cfg = db.Config;
            if (!db.Currencies.ContainsKey(cfg.GoldCurrencyId ?? string.Empty) || cfg.StartingGold < 0 || cfg.WalletIdempotencyMemory <= 0)
            {
                errors.Add($"config: GoldCurrencyId '{cfg.GoldCurrencyId}' must be a currency and StartingGold ≥ 0");
            }
            foreach (CurrencyDto currency in db.Currencies.Values)
            {
                if (string.IsNullOrEmpty(currency.NameKey) || currency.Cap <= 0)
                {
                    errors.Add($"currencies '{currency.Id}': NameKey and Cap > 0 are required");
                }
            }
            if (cfg.AffixCountByRarity == null || cfg.AffixCountByRarity.Length != Enum.GetValues(typeof(Rarity)).Length)
            {
                errors.Add("config: AffixCountByRarity needs one number per rarity");
            }
            var socketTypes = new HashSet<string>(cfg.SocketTypes ?? new string[0]);
            if (!socketTypes.Contains(cfg.UniversalSocketType ?? string.Empty))
            {
                errors.Add("config: UniversalSocketType must be one of SocketTypes");
            }
            foreach (AffixPoolDto pool in db.AffixPools.Values)
            {
                foreach (AffixStatDto stat in pool.Stats ?? new AffixStatDto[0])
                {
                    if (!Enum.TryParse(stat.Stat, out StatId _) || !Enum.TryParse(stat.Op, out ModifierOp _) || stat.Max < stat.Min)
                    {
                        errors.Add($"affixes '{pool.Id}': bad stat '{stat.Stat}' / op '{stat.Op}' or Max < Min");
                    }
                }
            }
            var capByGroup = new Dictionary<string, int>();
            foreach (EquipmentSlotDto slot in db.EquipmentSlots)
            {
                if (capByGroup.TryGetValue(slot.Group ?? string.Empty, out int cap) && cap != slot.SocketCap)
                {
                    errors.Add($"equipment_slots: SocketCap differs inside group '{slot.Group}' (question 47)");
                }
                capByGroup[slot.Group ?? string.Empty] = slot.SocketCap;
            }
            foreach (ItemDefinition item in db.Items.Values)
            {
                SocketsComponent sockets = item.Get<SocketsComponent>();
                if (sockets != null && sockets.Types.Exists(t => !socketTypes.Contains(t)))
                {
                    errors.Add($"items '{item.Id}': unknown socket type");
                }
                SocketIngredientComponent ingredient = item.Get<SocketIngredientComponent>();
                if (ingredient != null && (!socketTypes.Contains(ingredient.SocketType) || item.Rarity == Rarity.Divine))
                {
                    errors.Add($"items '{item.Id}': ingredient socket type unknown, or a divine item as an ingredient (question 48)");
                }
                AffixesComponent affixes = item.Get<AffixesComponent>();
                if (affixes != null && !db.AffixPools.ContainsKey(affixes.PoolId ?? string.Empty))
                {
                    errors.Add($"items '{item.Id}': unknown affix pool '{affixes.PoolId}'");
                }
            }
            foreach (MobDto mob in db.Mobs.Values)
            {
                if (mob.GoldMin < 0 || mob.GoldMax < mob.GoldMin)
                {
                    errors.Add($"mob '{mob.Id}': GoldMin ≥ 0 and GoldMax ≥ GoldMin");
                }
            }
        }

        private static void ValidateAi(ContentDatabase db, List<string> errors)
        {
            GameConfig cfg = db.Config;
            if (cfg.MobGlobalCooldownSeconds < 0f || cfg.MobAggroThreat <= 0f || cfg.MobReturnArriveDistance <= 0f)
            {
                errors.Add("config: MobGlobalCooldownSeconds ≥ 0, MobAggroThreat and MobReturnArriveDistance > 0");
            }
            foreach (AiProfile profile in db.AiProfiles.Values)
            {
                if (profile.Behavior != AiBehavior.Passive && (profile.MoveSpeed <= 0f || profile.LeashRadius <= 0f || profile.Abilities.Count == 0))
                {
                    errors.Add($"ai_profiles '{profile.Id}': a fighting profile needs MoveSpeed, LeashRadius and at least one ability");
                }
                if (profile.Herd && profile.AssistRadius <= 0f)
                {
                    errors.Add($"ai_profiles '{profile.Id}': a herd profile needs AssistRadius > 0");
                }
                if (profile.Behavior == AiBehavior.Aggressive && profile.AggroRadius <= 0f)
                {
                    errors.Add($"ai_profiles '{profile.Id}': Aggressive needs AggroRadius > 0");
                }
                foreach (string ability in profile.Abilities)
                {
                    if (!db.Skills.TryGetValue(ability ?? string.Empty, out SkillDefinition skill) || skill.TargetType != TargetType.Enemy)
                    {
                        errors.Add($"ai_profiles '{profile.Id}': ability '{ability}' must be an Enemy-target skill");
                    }
                }
            }
            foreach (MobDto mob in db.Mobs.Values)
            {
                if (!string.IsNullOrEmpty(mob.AiProfile) && !db.AiProfiles.ContainsKey(mob.AiProfile))
                {
                    errors.Add($"mob '{mob.Id}': unknown AI profile '{mob.AiProfile}'");
                }
            }
        }

        private static void ValidateStatuses(ContentDatabase db, List<string> errors)
        {
            foreach (StatusEffectDefinition status in db.StatusEffects.Values)
            {
                if (string.IsNullOrEmpty(status.NameKey))
                {
                    errors.Add($"status_effects '{status.Id}': NameKey is required");
                }
                if (status.Duration < 0f)
                {
                    errors.Add($"status_effects '{status.Id}': Duration must be ≥ 0 (0 = until removed)");
                }
                bool ticking = status.Category == StatusCategory.DoT || status.Category == StatusCategory.HoT;
                if (ticking && (status.TickInterval <= 0f || status.TickAmount <= 0f))
                {
                    errors.Add($"status_effects '{status.Id}': DoT/HoT need TickInterval > 0 and TickAmount > 0");
                }
                if (status.Category == StatusCategory.Shield && status.ShieldAmount <= 0f)
                {
                    errors.Add($"status_effects '{status.Id}': Shield needs ShieldAmount > 0");
                }
                if (status.Category == StatusCategory.Control && status.Control == ControlType.None)
                {
                    errors.Add($"status_effects '{status.Id}': Control needs at least one Control type");
                }
            }
            foreach (SkillDefinition skill in db.Skills.Values)
            {
                foreach (SkillVariantKind kind in new[] { SkillVariantKind.Default, SkillVariantKind.Empowered, SkillVariantKind.Weakened })
                {
                    SkillVariant variant = skill.GetVariant(kind);
                    if (variant == null || variant.Kind != kind)
                    {
                        continue;
                    }
                    foreach (EffectDefinition effect in variant.Effects)
                    {
                        if (effect.Key == EffectKeys.ApplyStatus && !db.StatusEffects.ContainsKey(effect.StatusId ?? string.Empty))
                        {
                            errors.Add($"skills '{skill.Id}': unknown status '{effect.StatusId}'");
                        }
                    }
                }
            }
            foreach (ItemDefinition item in db.Items.Values)
            {
                ConsumableComponent consumable = item.Get<ConsumableComponent>();
                if (consumable != null && consumable.EffectKey == EffectKeys.ApplyStatus && !db.StatusEffects.ContainsKey(consumable.StatusId ?? string.Empty))
                {
                    errors.Add($"items '{item.Id}': unknown status '{consumable.StatusId}'");
                }
            }
        }

        private static void ValidateRecipes(ContentDatabase db, List<string> errors)
        {
            foreach (RecipeDto recipe in db.Recipes.Values)
            {
                if (string.IsNullOrEmpty(recipe.NameKey))
                {
                    errors.Add($"recipes '{recipe.Id}': NameKey is required");
                }
                if (recipe.Station != StationTypes.Anvil && recipe.Station != StationTypes.Whetstone)
                {
                    errors.Add($"recipes '{recipe.Id}': unknown station type '{recipe.Station}'");
                }
                if (recipe.CraftTime < 0f || recipe.SuccessChance <= 0f || recipe.SuccessChance > 1f)
                {
                    errors.Add($"recipes '{recipe.Id}': CraftTime must be ≥ 0 and SuccessChance in (0, 1]");
                }
                if (recipe.Inputs == null || recipe.Inputs.Length == 0 || recipe.Outputs == null || recipe.Outputs.Length == 0)
                {
                    errors.Add($"recipes '{recipe.Id}': at least one input and one output are required");
                    continue;
                }
                foreach (ItemCountDto entry in recipe.Inputs)
                {
                    ValidateItemCount(db, recipe.Id, entry, errors);
                }
                foreach (ItemCountDto entry in recipe.Outputs)
                {
                    ValidateItemCount(db, recipe.Id, entry, errors);
                }
            }
        }

        private static void ValidateItemCount(ContentDatabase db, string recipeId, ItemCountDto entry, List<string> errors)
        {
            if (entry == null || !db.Items.ContainsKey(entry.ItemId ?? string.Empty) || entry.Count <= 0)
            {
                errors.Add($"recipes '{recipeId}': unknown item '{entry?.ItemId}' or Count ≤ 0");
            }
        }

        private static void ValidateUpgradeRules(ContentDatabase db, List<string> errors)
        {
            foreach (UpgradeRuleDto rule in db.UpgradeRules.Values)
            {
                if (!db.Items.ContainsKey(rule.MaterialItemId ?? string.Empty))
                {
                    errors.Add($"upgrade_rules '{rule.Id}': unknown material '{rule.MaterialItemId}'");
                }
                if (rule.Steps == null || rule.Steps.Length != rule.MaxLevel)
                {
                    errors.Add($"upgrade_rules '{rule.Id}': Steps must have exactly MaxLevel ({rule.MaxLevel}) entries");
                }
            }
        }
    }
}
