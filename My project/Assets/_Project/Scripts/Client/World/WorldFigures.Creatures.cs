using UnityEngine;

namespace Game.Client.World
{
    /// <summary>Figures of mobs and the humanoid body that players (<see cref="CharacterLooks"/>) and sellers are built on.</summary>
    public static partial class WorldFigures
    {
        private const float LegX = 0.15f;
        private const float HipY = 0.88f;
        private const float ShoulderX = 0.42f;
        private const float UpperArmLength = 0.3f;
        private const float ForearmLength = 0.3f;
        private const float ThighLength = 0.42f;
        private const float ShinLength = 0.4f;
        /// <summary>The click volume of a character: the same whatever is worn, so that changing clothes does not move the camera.</summary>
        private static readonly Vector3 HumanSize = new Vector3(1.1f, 2.1f, 0.9f);
        private const float HumanLieHeight = 0.2f;

        /// <summary>
        /// The humanoid: hips, waist, chest, head, arms with elbows and legs with knees, each on its own joint
        /// (<see cref="HumanRig"/>), so that motion clips can bend it. Legs and arms also swing while walking.
        /// The segments take their colours from `paint`; gear is hung on the joints by the callers.
        /// </summary>
        internal static HumanRig HumanBody(FigureBuilder b, HumanPaint paint)
        {
            var rig = new HumanRig { HipHeight = HipY };
            Transform hips = Put(rig, HumanBone.Hips, b.Bone("Hips", null, V(0f, HipY, 0f)));
            b.Box(V(0f, 0.03f, 0f), V(0.66f, 0.12f, 0.38f), paint.Hips);
            Transform waist = Put(rig, HumanBone.Waist, b.Bone("Waist", hips, V(0f, 0.06f, 0f)));
            b.Box(V(0f, 0.15f, 0f), V(0.6f, 0.3f, 0.34f), paint.Waist);
            Transform chest = Put(rig, HumanBone.Chest, b.Bone("Chest", waist, V(0f, 0.28f, 0f)));
            b.Box(V(0f, 0.16f, 0f), V(0.64f, 0.34f, 0.36f), paint.Chest);
            b.Box(V(0f, 0.36f, 0f), V(0.2f, 0.08f, 0.2f), WorldPalette.Skin);
            Put(rig, HumanBone.Head, b.Bone("Head", chest, V(0f, 0.38f, 0f)));
            b.Ball(V(0f, 0.16f, 0f), V(0.44f, 0.46f, 0.44f), WorldPalette.Skin);
            b.Box(V(-0.09f, 0.19f, 0.2f), V(0.06f, 0.07f, 0.04f), WorldPalette.Eye);
            b.Box(V(0.09f, 0.19f, 0.2f), V(0.06f, 0.07f, 0.04f), WorldPalette.Eye);
            if (paint.Hair)
            {
                b.Ball(V(0f, 0.27f, -0.04f), V(0.47f, 0.3f, 0.47f), WorldPalette.Hair);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                bool left = side < 0;
                Transform upperArm = Put(rig, left ? HumanBone.UpperArmL : HumanBone.UpperArmR, b.Bone("UpperArm", chest, V(ShoulderX * side, 0.24f, 0f)));
                b.Box(V(0f, -0.15f, 0f), V(0.2f, 0.32f, 0.22f), paint.UpperArm);
                Transform forearm = Put(rig, left ? HumanBone.ForearmL : HumanBone.ForearmR, b.Bone("Forearm", upperArm, V(0f, -UpperArmLength, 0f)));
                b.Box(V(0f, -0.14f, 0f), V(0.18f, 0.3f, 0.2f), paint.Forearm);
                Put(rig, left ? HumanBone.HandL : HumanBone.HandR, b.Bone("Hand", forearm, V(0f, -ForearmLength, 0f)));
                b.Ball(V(0f, -0.02f, 0f), Cube(0.2f), paint.Hand);

                Transform thigh = Put(rig, left ? HumanBone.UpperLegL : HumanBone.UpperLegR, b.Bone("UpperLeg", hips, V(LegX * side, 0f, 0f)));
                b.Box(V(0f, -0.21f, 0f), V(0.24f, 0.44f, 0.26f), paint.Thigh);
                Transform shin = Put(rig, left ? HumanBone.LowerLegL : HumanBone.LowerLegR, b.Bone("LowerLeg", thigh, V(0f, -ThighLength, 0f)));
                b.Box(V(0f, -0.2f, 0f), V(0.22f, 0.4f, 0.24f), paint.Shin);
                Put(rig, left ? HumanBone.FootL : HumanBone.FootR, b.Bone("Foot", shin, V(0f, -ShinLength, 0f)));
                b.Box(V(0f, 0.01f, 0.05f), V(0.26f, 0.14f, 0.38f), paint.Foot);

                // An arm swings opposite to the leg of the same side.
                b.Swing(thigh, side);
                b.Swing(upperArm, -side);
            }
            b.ToModel();
            b.Figure.Rig = rig;
            b.Figure.Size = HumanSize;
            b.Figure.LieHeight = HumanLieHeight;
            return rig;
        }

        private static Transform Put(HumanRig rig, HumanBone bone, Transform joint)
        {
            rig.Bones[(int)bone] = joint;
            return joint;
        }

        /// <summary>A player's shop: the seller with a pack behind a rug with goods.</summary>
        private static void Merchant(FigureBuilder b, Color tint)
        {
            HumanRig rig = HumanBody(b, HumanPaint.Clothed(tint, WorldPalette.Trousers));
            b.Figure.Limbs.Clear();   // the seller stands still
            b.Figure.Rig = null;      // and plays no motion clips
            b.In(rig.Bones[(int)HumanBone.Head]);
            b.Tube(V(0f, 0.35f, 0f), V(0.7f, 0.05f, 0.7f), WorldPalette.Straw);
            b.Tube(V(0f, 0.42f, 0f), V(0.36f, 0.14f, 0.36f), WorldPalette.Straw);
            b.In(rig.Bones[(int)HumanBone.Chest]);
            b.Box(V(0f, 0.03f, -0.3f), V(0.52f, 0.62f, 0.3f), WorldPalette.Leather);
            b.Tube(V(0f, 0.4f, -0.3f), V(0.2f, 0.56f, 0.2f), V(0f, 0f, 90f), WorldPalette.Cream);
            b.ToModel();
            b.Box(V(0f, 0.02f, 1f), V(1.7f, 0.04f, 1.1f), WorldPalette.Red);
            b.Box(V(0f, 0.045f, 1f), V(1.4f, 0.02f, 0.8f), WorldPalette.Cream);
            b.Box(V(-0.5f, 0.2f, 1f), V(0.34f, 0.3f, 0.34f), V(0f, 15f, 0f), WorldPalette.Wood);
            b.Ball(V(0f, 0.17f, 0.9f), Cube(0.24f), WorldPalette.GoodsRed);
            b.Ball(V(0.2f, 0.15f, 1.12f), Cube(0.2f), WorldPalette.GoodsGreen);
            b.Tube(V(0.55f, 0.2f, 1f), V(0.2f, 0.3f, 0.2f), WorldPalette.GoodsBlue);
            b.Figure.Size = V(1.8f, 2.1f, 1.8f);
        }

        /// <summary>A training dummy: a stuffed sack on a post with a target on its chest.</summary>
        private static void Dummy(FigureBuilder b, Color tint)
        {
            b.Tube(V(0f, 0.05f, 0f), V(0.9f, 0.1f, 0.9f), WorldPalette.WoodDark);
            b.Tube(V(0f, 0.65f, 0f), V(0.14f, 1.2f, 0.14f), WorldPalette.Wood);
            b.Pill(V(0f, 1.15f, 0f), V(0.62f, 0.9f, 0.5f), Vector3.zero, tint);
            b.Tube(V(0f, 1.38f, 0f), V(0.1f, 1.3f, 0.1f), V(0f, 0f, 90f), WorldPalette.Wood);
            b.Ball(V(-0.68f, 1.38f, 0f), Cube(0.2f), WorldPalette.Straw);
            b.Ball(V(0.68f, 1.38f, 0f), Cube(0.2f), WorldPalette.Straw);
            b.Ball(V(0f, 1.78f, 0f), V(0.4f, 0.42f, 0.4f), WorldPalette.Straw);
            b.Tube(V(0f, 1.98f, 0f), V(0.38f, 0.14f, 0.38f), WorldPalette.Iron);
            b.Tube(V(0f, 1.18f, 0.245f), V(0.36f, 0.03f, 0.36f), V(90f, 0f, 0f), WorldPalette.Cream);
            b.Tube(V(0f, 1.18f, 0.257f), V(0.2f, 0.03f, 0.2f), V(90f, 0f, 0f), WorldPalette.Red);
            b.Figure.Size = V(1.1f, 2.05f, 0.9f);
            b.Figure.LieHeight = 0.25f;
        }

        private static void Wolf(FigureBuilder b, Color tint)
        {
            Color dark = WorldPalette.Tone(tint, 0.7f);
            Color light = WorldPalette.Tone(tint, 1.25f);
            b.Pill(V(0f, 0.62f, -0.05f), V(0.46f, 1.15f, 0.46f), V(90f, 0f, 0f), tint);
            b.Ball(V(0f, 0.66f, 0.3f), V(0.54f, 0.56f, 0.6f), tint);
            b.Ball(V(0f, 0.86f, 0.64f), V(0.4f, 0.38f, 0.42f), tint);
            b.Box(V(0f, 0.8f, 0.88f), V(0.17f, 0.15f, 0.26f), light);
            b.Box(V(0f, 0.84f, 1.02f), V(0.08f, 0.07f, 0.05f), WorldPalette.Eye);
            b.Box(V(-0.12f, 1.07f, 0.58f), V(0.1f, 0.17f, 0.06f), V(-15f, 0f, 10f), dark);
            b.Box(V(0.12f, 1.07f, 0.58f), V(0.1f, 0.17f, 0.06f), V(-15f, 0f, -10f), dark);
            b.GlowBall(V(-0.1f, 0.92f, 0.81f), Cube(0.06f), WorldPalette.BeastEye);
            b.GlowBall(V(0.1f, 0.92f, 0.81f), Cube(0.06f), WorldPalette.BeastEye);
            b.Box(V(0f, 0.72f, -0.74f), V(0.1f, 0.1f, 0.5f), V(-35f, 0f, 0f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                // Diagonal pairs move together.
                b.Limb("LegFront", V(0.16f * side, 0.5f, 0.38f), side);
                b.Box(V(0f, -0.25f, 0f), V(0.13f, 0.5f, 0.14f), dark);
                b.Limb("LegBack", V(0.16f * side, 0.5f, -0.42f), -side);
                b.Box(V(0f, -0.25f, 0f), V(0.13f, 0.5f, 0.14f), dark);
            }
            b.ToModel();
            b.Figure.Size = V(0.8f, 1.2f, 1.9f);
            b.Figure.LieHeight = 0.25f;
        }

        private static void Golem(FigureBuilder b, Color tint)
        {
            Color dark = WorldPalette.Tone(tint, 0.85f);
            tint = WorldPalette.Tone(tint, 1.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Limb("Leg", V(0.34f * side, 0.86f, 0f), side);
                b.Box(V(0f, -0.43f, 0f), V(0.42f, 0.86f, 0.5f), dark);
                b.Limb("Arm", V(0.82f * side, 1.82f, 0f), -side);
                b.Ball(V(0f, 0f, 0f), Cube(0.6f), dark);
                b.Box(V(0f, -0.62f, 0f), V(0.36f, 1.1f, 0.42f), tint);
                b.Ball(V(0f, -1.25f, 0f), V(0.55f, 0.5f, 0.55f), dark);
            }
            b.ToModel();
            b.Box(V(0f, 1.42f, 0f), V(1.25f, 1f, 0.75f), tint);
            b.Box(V(0f, 0.95f, 0f), V(0.9f, 0.3f, 0.6f), dark);
            b.GlowBox(V(0f, 1.46f, 0.37f), V(0.28f, 0.28f, 0.06f), V(0f, 0f, 45f), WorldPalette.GolemCore);
            b.Box(V(0f, 2.14f, 0.05f), V(0.52f, 0.44f, 0.5f), tint);
            b.GlowBox(V(-0.12f, 2.17f, 0.3f), V(0.1f, 0.06f, 0.03f), Vector3.zero, WorldPalette.GolemCore);
            b.GlowBox(V(0.12f, 2.17f, 0.3f), V(0.1f, 0.06f, 0.03f), Vector3.zero, WorldPalette.GolemCore);
            b.Ball(V(0.3f, 1.93f, -0.1f), V(0.5f, 0.12f, 0.45f), WorldPalette.Moss);
            b.Ball(V(-0.82f, 2.1f, 0f), V(0.4f, 0.1f, 0.4f), WorldPalette.Moss);
            b.Figure.Size = V(2.2f, 2.5f, 1.1f);
            b.Figure.LieHeight = 0.4f;
        }

        /// <summary>The cube monster: a cube with a face.</summary>
        private static void CubeCreature(FigureBuilder b, Color tint)
        {
            Transform body = b.Joint("Body", V(0f, 0.5f, 0f));
            b.Box(Vector3.zero, Cube(0.94f), tint);
            b.Box(V(0f, 0.475f, 0f), V(0.7f, 0.02f, 0.7f), WorldPalette.Tone(tint, 1.3f));
            b.Box(V(-0.2f, 0.12f, 0.47f), V(0.14f, 0.2f, 0.03f), WorldPalette.Eye);
            b.Box(V(0.2f, 0.12f, 0.47f), V(0.14f, 0.2f, 0.03f), WorldPalette.Eye);
            b.Box(V(0f, -0.16f, 0.47f), V(0.34f, 0.06f, 0.03f), WorldPalette.Eye);
            b.ToModel();
            b.Bob(body, 0.04f, 0.5f);
            b.Figure.Size = Cube(1f);
            b.Figure.LieHeight = 0.47f;
        }
    }
}
