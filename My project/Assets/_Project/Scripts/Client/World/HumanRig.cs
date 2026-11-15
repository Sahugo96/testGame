using UnityEngine;

namespace Game.Client.World
{
    /// <summary>Joints of the human body, parents before children (motion clips are applied in this order).</summary>
    public enum HumanBone
    {
        Hips,
        Waist,
        Chest,
        Head,
        UpperArmL,
        ForearmL,
        HandL,
        UpperArmR,
        ForearmR,
        HandR,
        UpperLegL,
        LowerLegL,
        FootL,
        UpperLegR,
        LowerLegR,
        FootR,
    }

    /// <summary>
    /// The skeleton of one character: a joint per <see cref="HumanBone"/>, placed as in the body model
    /// (<see cref="HumanModel"/>). Two poses matter. The bind pose is the one the model was made in: every joint
    /// unrotated, the body upright facing +Z, the arms spread — the skin and motion clips are defined against it.
    /// The idle pose is how the character stands: the arms lowered.
    /// </summary>
    public sealed class HumanRig
    {
        public const int BoneCount = (int)HumanBone.FootR + 1;

        public readonly Transform[] Bones = new Transform[BoneCount];
        /// <summary>The idle pose: each joint's rotation relative to its parent…</summary>
        public readonly Quaternion[] Idle = new Quaternion[BoneCount];
        /// <summary>…and relative to the model (the product along the chain of parents).</summary>
        public readonly Quaternion[] IdleInModel = new Quaternion[BoneCount];
        /// <summary>Height of the hips above the ground: the scale of a clip's up-and-down motion.</summary>
        public float HipHeight;
        public HumanModel Model;

        public Transform Bone(HumanBone bone) => Bones[(int)bone];

        /// <summary>Puts every joint into the idle pose.</summary>
        public void Stand()
        {
            for (int i = 0; i < BoneCount; i++)
            {
                Bones[i].localRotation = Idle[i];
            }
        }

        /// <summary>
        /// A mount on a joint for things the character holds or wears rigidly (a sword, a shield, a hat). It is placed
        /// `along` the bone from the joint (metres, in the bind pose) plus `offset` in the model's axes, and is turned
        /// so that in the idle pose its axes are the model's axes turned by `euler` — so shapes can be laid out in
        /// plain "right, up, forward" terms whatever way the bone itself points.
        /// </summary>
        public Transform Mount(string name, HumanBone bone, float along, Vector3 offset, Vector3 euler)
        {
            Quaternion toBone = Quaternion.Inverse(IdleInModel[(int)bone]);
            var mount = new GameObject(name).transform;
            mount.SetParent(Bones[(int)bone], false);
            mount.localPosition = Model.BindDirections[(int)bone] * along + toBone * offset;
            mount.localRotation = toBone * Quaternion.Euler(euler);
            return mount;
        }
    }
}
