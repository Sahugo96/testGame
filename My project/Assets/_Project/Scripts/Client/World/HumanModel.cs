using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Game.Client.World
{
    /// <summary>
    /// The human body model: `Resources/Models/human.bytes`, made by `tools/BodyGen` from the CC0 MakeHuman base mesh.
    /// Holds the joints, the body mesh (every vertex belongs to one paint region — <see cref="HumanRegion"/> — and
    /// looks its colour up in a palette) and the parts worn over the body (hair, hood, armour shells, helmets, skirt),
    /// all skinned to the same joints. Loaded once and shared by every character.
    /// </summary>
    public sealed class HumanModel
    {
        private const string ResourcePath = "Models/human";
        private const int FormatVersion = 1;
        private const int InfluencesPerVertex = 4;
        public const string BodyPart = "body";

        private static HumanModel _instance;
        private static bool _failed;

        private readonly Dictionary<string, Mesh> _parts = new Dictionary<string, Mesh>();

        public int[] Parents { get; private set; }
        /// <summary>Joint positions in the bind pose, in the model's space (metres, feet on the ground).</summary>
        public Vector3[] Joints { get; private set; }
        /// <summary>Where each bone points in the bind pose (towards the next joint of the limb); zero for the body, head and feet.</summary>
        public Vector3[] BindDirections { get; private set; }
        public Matrix4x4[] BindPoses { get; private set; }
        public int PaletteSize { get; private set; }
        public Vector3 HeadCentre { get; private set; }
        public Vector3 HeadRadii { get; private set; }
        public Vector3 Eyes { get; private set; }
        public Vector3 Brow { get; private set; }

        /// <summary>The model, or null if the file is missing or unreadable (logged once).</summary>
        public static HumanModel Get()
        {
            if (_instance != null && _instance.Part(BodyPart) == null)
            {
                _instance = null;   // the meshes were destroyed with the previous play session: build them again
            }
            if (_instance == null && !_failed)
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
                if (asset == null)
                {
                    _failed = true;
                    Debug.LogError($"[World] Resources/{ResourcePath}.bytes is missing: characters cannot be shown. Run tools/BodyGen/build.py.");
                    return null;
                }
                var model = new HumanModel();
                string error = model.Read(asset.bytes);
                if (error != null)
                {
                    _failed = true;
                    Debug.LogError($"[World] Resources/{ResourcePath}.bytes cannot be read: {error}.");
                    return null;
                }
                _instance = model;
            }
            return _instance;
        }

        /// <summary>The mesh of a part ("body", "hair", "cuirass", …); null if the model has no such part.</summary>
        public Mesh Part(string name) => _parts.TryGetValue(name, out Mesh mesh) ? mesh : null;

        private string Read(byte[] bytes)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "HMDL")
                {
                    return "not a model file";
                }
                int version = reader.ReadUInt16();
                int bones = reader.ReadByte();
                int regions = reader.ReadByte();
                PaletteSize = reader.ReadByte();
                if (version != FormatVersion || bones != HumanRig.BoneCount || regions != HumanPaint.RegionCount)
                {
                    return $"format {version} with {bones} joints and {regions} regions, expected {FormatVersion}, {HumanRig.BoneCount}, {HumanPaint.RegionCount}";
                }
                Parents = new int[bones];
                Joints = new Vector3[bones];
                BindPoses = new Matrix4x4[bones];
                for (int i = 0; i < bones; i++)
                {
                    Parents[i] = reader.ReadSByte();
                    Joints[i] = ReadVector(reader);
                    // In the bind pose a joint is unrotated: the mesh-to-joint transform is a shift by its position.
                    BindPoses[i] = Matrix4x4.Translate(-Joints[i]);
                }
                HeadCentre = ReadVector(reader);
                HeadRadii = ReadVector(reader);
                Eyes = ReadVector(reader);
                Brow = ReadVector(reader);
                BindDirections = new Vector3[bones];
                Direct(HumanBone.UpperArmL, HumanBone.ForearmL, HumanBone.HandL);
                Direct(HumanBone.UpperArmR, HumanBone.ForearmR, HumanBone.HandR);
                Direct(HumanBone.UpperLegL, HumanBone.LowerLegL, HumanBone.FootL);
                Direct(HumanBone.UpperLegR, HumanBone.LowerLegR, HumanBone.FootR);
                BindDirections[(int)HumanBone.FootL] = Vector3.zero;
                BindDirections[(int)HumanBone.FootR] = Vector3.zero;

                int count = reader.ReadByte();
                for (int i = 0; i < count; i++)
                {
                    Mesh mesh = ReadMesh(reader);
                    _parts[mesh.name] = mesh;
                }
            }
            return _parts.ContainsKey(BodyPart) ? null : "no body in the file";
        }

        /// <summary>A limb of three joints: the first two bones point at the next joint, the last continues the second.</summary>
        private void Direct(HumanBone first, HumanBone second, HumanBone last)
        {
            BindDirections[(int)first] = (Joints[(int)second] - Joints[(int)first]).normalized;
            BindDirections[(int)second] = (Joints[(int)last] - Joints[(int)second]).normalized;
            BindDirections[(int)last] = BindDirections[(int)second];
        }

        private Mesh ReadMesh(BinaryReader reader)
        {
            string name = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadByte()));
            int vertexCount = (int)reader.ReadUInt32();
            int triangleCount = (int)reader.ReadUInt32();
            bool painted = reader.ReadByte() != 0;
            var vertices = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                vertices[i] = ReadVector(reader);
            }
            for (int i = 0; i < vertexCount; i++)
            {
                normals[i] = ReadVector(reader);
            }
            byte[] joints = reader.ReadBytes(vertexCount * InfluencesPerVertex);
            var weights = new BoneWeight[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                int at = i * InfluencesPerVertex;
                weights[i] = new BoneWeight
                {
                    boneIndex0 = joints[at], boneIndex1 = joints[at + 1], boneIndex2 = joints[at + 2], boneIndex3 = joints[at + 3],
                    weight0 = reader.ReadSingle(), weight1 = reader.ReadSingle(), weight2 = reader.ReadSingle(), weight3 = reader.ReadSingle(),
                };
            }
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals };
            if (painted)
            {
                // The paint region of a vertex is its place in the palette texture (one texel per region).
                byte[] regions = reader.ReadBytes(vertexCount);
                var uv = new Vector2[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    uv[i] = new Vector2((regions[i] + 0.5f) / PaletteSize, 0.5f);
                }
                mesh.uv = uv;
            }
            var triangles = new int[triangleCount * 3];
            for (int i = 0; i < triangles.Length; i++)
            {
                triangles[i] = reader.ReadUInt16();
            }
            mesh.triangles = triangles;
            mesh.boneWeights = weights;
            mesh.bindposes = BindPoses;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
