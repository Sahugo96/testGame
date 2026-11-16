using Game.Shared.Content;

namespace Game.Shared.Rules
{
    /// <summary>
    /// How the upgrade level strengthens an item (04, 7.14.1). The growth is arithmetic: every level adds the same share
    /// (StatBonusPerLevel) of the item's original bonus, nothing compounds. Only bonuses grow: a penalty of the item
    /// (a negative value) and a Multiply modifier stay as they are in the definition.
    /// </summary>
    public static class UpgradeMath
    {
        public static float StatMultiplier(int upgradeLevel, float statBonusPerLevel) => 1f + upgradeLevel * statBonusPerLevel;

        /// <summary>Value of one item modifier (base stat or rolled affix) under the multiplier of the item's upgrade level.</summary>
        public static float Scale(ModifierOp op, float value, float multiplier) =>
            op == ModifierOp.Multiply || value <= 0f ? value : value * multiplier;
    }
}
