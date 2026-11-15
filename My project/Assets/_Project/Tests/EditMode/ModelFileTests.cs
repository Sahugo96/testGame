using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The body model file (Resources/Models/human.bytes, made by tools/BodyGen) is present and is the one the client
    /// expects: the format version, the number of joints and paint regions, and every part the looks put on.
    /// The numbers repeat HumanModel.FormatVersion, HumanRig.BoneCount and HumanPaint.RegionCount: the client code is
    /// not visible from these tests, so a change there must be repeated here.
    /// </summary>
    public sealed class ModelFileTests
    {
        private const int FormatVersion = 1;
        private const int Joints = 16;
        private const int Regions = 14;
        private const int BytesPerJoint = 1 + 3 * 4;
        private const int AnchorBytes = 4 * 3 * 4;
        private static readonly string[] Parts = { "body", "hair", "hood", "cuirass", "pauldrons", "bracers", "greaves", "boots", "dome", "helm", "skirt" };

        [Test]
        public void HumanModel_IsTheOneTheClientReads()
        {
            string path = Path.Combine(TestContentLoader.ModelsRoot, "human.bytes");
            Assert.That(File.Exists(path), Is.True, path + " is missing: run tools/BodyGen/build.py");
            var names = new List<string>();
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                Assert.That(Encoding.ASCII.GetString(reader.ReadBytes(4)), Is.EqualTo("HMDL"));
                Assert.That(reader.ReadUInt16(), Is.EqualTo(FormatVersion));
                Assert.That(reader.ReadByte(), Is.EqualTo(Joints));
                Assert.That(reader.ReadByte(), Is.EqualTo(Regions));
                int palette = reader.ReadByte();
                Assert.That(palette, Is.GreaterThanOrEqualTo(Regions), "every region needs its own palette texel");
                reader.ReadBytes(Joints * BytesPerJoint + AnchorBytes);
                int meshes = reader.ReadByte();
                for (int i = 0; i < meshes; i++)
                {
                    names.Add(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadByte())));
                    int vertices = (int)reader.ReadUInt32();
                    int triangles = (int)reader.ReadUInt32();
                    bool painted = reader.ReadByte() != 0;
                    Assert.That(vertices, Is.InRange(1, ushort.MaxValue), names[i]);
                    // positions, normals, four joint indices, four weights, a region per vertex of the body, triangles
                    long size = vertices * (12L + 12 + 4 + 16 + (painted ? 1 : 0)) + triangles * 6L;
                    reader.BaseStream.Seek(size, SeekOrigin.Current);
                }
                Assert.That(reader.BaseStream.Position, Is.EqualTo(reader.BaseStream.Length), "the file ends exactly after the last mesh");
            }
            foreach (string part in Parts)
            {
                Assert.That(names, Has.Member(part));
            }
        }
    }
}
