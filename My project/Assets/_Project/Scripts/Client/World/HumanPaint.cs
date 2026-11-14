using UnityEngine;

namespace Game.Client.World
{
    /// <summary>
    /// Colours of the humanoid's body segments. The default is the bare body in underwear; worn items repaint the
    /// segments they cover (a robe paints the torso and the arms, boots paint the feet) before the figure is built.
    /// </summary>
    public sealed class HumanPaint
    {
        public Color Hips = WorldPalette.Underwear;
        public Color Waist = WorldPalette.Skin;
        public Color Chest = WorldPalette.Skin;
        public Color UpperArm = WorldPalette.Skin;
        public Color Forearm = WorldPalette.Skin;
        public Color Hand = WorldPalette.Skin;
        public Color Thigh = WorldPalette.Skin;
        public Color Shin = WorldPalette.Skin;
        public Color Foot = WorldPalette.Skin;
        /// <summary>False when headgear covers the hair.</summary>
        public bool Hair = true;

        /// <summary>A simply dressed figure (a station's seller): shirt, trousers, boots.</summary>
        public static HumanPaint Clothed(Color shirt, Color trousers) => new HumanPaint
        {
            Hips = WorldPalette.Leather,
            Waist = shirt,
            Chest = shirt,
            UpperArm = shirt,
            Forearm = shirt,
            Thigh = trousers,
            Shin = trousers,
            Foot = WorldPalette.Boots,
        };
    }
}
