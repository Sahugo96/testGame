using UnityEngine;

namespace Game.Client.World
{
    /// <summary>Paint regions of the body mesh, in the order of the model file (tools/BodyGen: REGIONS).</summary>
    public enum HumanRegion
    {
        Head,
        Neck,
        Chest,
        Belly,
        Hips,
        /// <summary>The shoulder and the upper half of the upper arm: a short sleeve.</summary>
        Shoulder,
        /// <summary>The lower half of the upper arm.</summary>
        UpperArm,
        Forearm,
        Hand,
        Thigh,
        /// <summary>The shin above a boot.</summary>
        Shin,
        /// <summary>The lower part of the shin: a boot's shaft.</summary>
        Calf,
        Foot,
        Eyes,
    }

    /// <summary>
    /// Colours of the body's regions. The default is the bare body in underwear; tight clothes are simply painted on
    /// (a shirt paints the chest and the sleeves, trousers the legs) before the figure is built.
    /// </summary>
    public sealed class HumanPaint
    {
        public const int RegionCount = (int)HumanRegion.Eyes + 1;

        public readonly Color[] Colors = new Color[RegionCount];
        /// <summary>False when headgear covers the hair.</summary>
        public bool Hair = true;
        public Color HairColor = WorldPalette.Hair;

        public HumanPaint()
        {
            for (int i = 0; i < RegionCount; i++)
            {
                Colors[i] = WorldPalette.Skin;
            }
            Colors[(int)HumanRegion.Hips] = WorldPalette.Underwear;
            Colors[(int)HumanRegion.Eyes] = WorldPalette.Eye;
        }

        public void Set(Color color, params HumanRegion[] regions)
        {
            foreach (HumanRegion region in regions)
            {
                Colors[(int)region] = color;
            }
        }

        /// <summary>A simply dressed figure (a station's seller): a shirt with long sleeves, trousers, shoes.</summary>
        public static HumanPaint Clothed(Color shirt, Color trousers)
        {
            var paint = new HumanPaint();
            paint.Set(shirt, HumanRegion.Chest, HumanRegion.Belly, HumanRegion.Shoulder, HumanRegion.UpperArm, HumanRegion.Forearm);
            paint.Set(trousers, HumanRegion.Hips, HumanRegion.Thigh, HumanRegion.Shin, HumanRegion.Calf);
            paint.Set(WorldPalette.Boots, HumanRegion.Foot);
            return paint;
        }
    }
}
