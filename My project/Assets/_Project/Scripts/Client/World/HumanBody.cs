using System.Collections.Generic;
using UnityEngine;

namespace Game.Client.World
{
    /// <summary>
    /// Builds a character's body inside a figure: the joints in the idle pose and the skinned meshes — the painted
    /// body and the parts worn over it. Everything a character is made of besides rigid things on mounts.
    /// </summary>
    public static class HumanBody
    {
        /// <summary>The click volume of a character: the same whatever is worn, so that changing clothes does not move the camera.</summary>
        private static readonly Vector3 Size = new Vector3(0.9f, 1.85f, 0.7f);
        private const float LieHeight = 0.12f;
        /// <summary>The idle pose: how far from straight down the upper arm hangs, sideways and forwards (degrees).</summary>
        private const float ArmSpreadDegrees = 14f;
        private const float ArmForwardDegrees = 4f;
        /// <summary>The skinned meshes move with the joints; this box around the model is surely big enough for any pose.</summary>
        private static readonly Bounds PoseBounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(2.6f, 2.6f, 2.6f));

        /// <summary>A part worn over the body and its colour.</summary>
        public struct Worn
        {
            public string Part;
            public Color Color;

            public Worn(string part, Color color)
            {
                Part = part;
                Color = color;
            }
        }

        /// <summary>Null if the body model could not be loaded (the figure then stays empty).</summary>
        public static HumanRig Create(FigureBuilder b, HumanPaint paint, List<Worn> worn)
        {
            HumanModel model = HumanModel.Get();
            b.Figure.Size = Size;
            b.Figure.LieHeight = LieHeight;
            if (model == null)
            {
                return null;
            }
            var rig = new HumanRig { Model = model, HipHeight = model.Joints[(int)HumanBone.Hips].y };
            for (int i = 0; i < HumanRig.BoneCount; i++)
            {
                int parent = model.Parents[i];
                Vector3 local = parent < 0 ? model.Joints[i] : model.Joints[i] - model.Joints[parent];
                rig.Bones[i] = b.Bone(((HumanBone)i).ToString(), parent < 0 ? null : rig.Bones[parent], local);
                rig.Idle[i] = Quaternion.identity;
            }
            // The model's arms are spread; standing idle they hang down, slightly away from the body.
            rig.Idle[(int)HumanBone.UpperArmL] = ArmDown(model.BindDirections[(int)HumanBone.UpperArmL], -1f);
            rig.Idle[(int)HumanBone.UpperArmR] = ArmDown(model.BindDirections[(int)HumanBone.UpperArmR], 1f);
            for (int i = 0; i < HumanRig.BoneCount; i++)
            {
                int parent = model.Parents[i];
                rig.IdleInModel[i] = parent < 0 ? rig.Idle[i] : rig.IdleInModel[parent] * rig.Idle[i];
            }
            rig.Stand();

            Skin(b, rig, HumanModel.BodyPart, WorldPrimitives.Palette(paint.Colors, model.PaletteSize));
            if (paint.Hair)
            {
                Skin(b, rig, "hair", WorldPrimitives.Colored(paint.HairColor));
            }
            if (worn != null)
            {
                foreach (Worn item in worn)
                {
                    Skin(b, rig, item.Part, WorldPrimitives.Colored(item.Color));
                }
            }
            // Legs and arms swing while walking; an arm goes opposite to the leg of its side.
            b.Swing(rig.Bone(HumanBone.UpperLegL), -1f);
            b.Swing(rig.Bone(HumanBone.UpperLegR), 1f);
            b.Swing(rig.Bone(HumanBone.UpperArmL), 1f);
            b.Swing(rig.Bone(HumanBone.UpperArmR), -1f);
            b.ToModel();
            b.Figure.Rig = rig;
            return rig;
        }

        private static Quaternion ArmDown(Vector3 bindDirection, float side)
        {
            Vector3 idle = Quaternion.Euler(-ArmForwardDegrees, 0f, side * ArmSpreadDegrees) * Vector3.down;
            return Quaternion.FromToRotation(bindDirection, idle);
        }

        private static void Skin(FigureBuilder b, HumanRig rig, string part, Material material)
        {
            Mesh mesh = rig.Model.Part(part);
            if (mesh == null)
            {
                return;
            }
            var go = new GameObject(part);
            go.transform.SetParent(b.Figure.Model, false);
            SkinnedMeshRenderer renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = rig.Bones;
            renderer.localBounds = PoseBounds;
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
        }
    }
}
