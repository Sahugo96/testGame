using System;
using System.Collections.Generic;
using Game.Shared.Content;
using Game.Shared.Content.Dto;
using Game.Shared.Content.Items;
using Game.Shared.Protocol;
using UnityEngine;

namespace Game.Client.World
{
    /// <summary>
    /// Dresses a character (04, 7.9.1 «Внешний вид»). The server sends only the ids of the items worn in the visible
    /// slots (<see cref="EntitySnapshot.Look"/>); here the body (<see cref="HumanBody"/>) is built bare, in underwear,
    /// and every item adds its look from the item's Look component. An item can do three things: paint regions of the
    /// body (tight clothes), put on parts of the body model (armour shells, a hood, a skirt) and hang rigid shapes on
    /// mounts (a weapon in the hand, the visor of a helmet).
    /// An item may cover other slots (a closed helmet — the face accessory, a costume — the armour); a covered item
    /// is not drawn and covers nothing itself. The shape is chosen by the key `Look.Model`; an unknown key uses the
    /// slot type's default. Temporary (DEFAULT, question 90): the shapes are placeholders until an artist makes them.
    /// </summary>
    public static class CharacterLooks
    {
        private delegate void DressStep(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim);

        private delegate void AttachStep(FigureBuilder b, HumanRig rig, Color main, Color trim);

        private struct Shape
        {
            public DressStep Dress;
            public AttachStep Attach;

            public Shape(DressStep dress, AttachStep attach)
            {
                Dress = dress;
                Attach = attach;
            }
        }

        private static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>(StringComparer.Ordinal)
        {
            { "Cap", new Shape(DressCap, CapTrim) },
            { "Helm", new Shape(DressHelm, HelmTrim) },
            { "Hood", new Shape(DressHood, null) },
            { "Hat", new Shape(null, Hat) },
            { "Mask", new Shape(null, Mask) },
            { "Plate", new Shape(DressPlate, Belt) },
            { "Robe", new Shape(DressRobe, Belt) },
            { "Tunic", new Shape(DressTunic, Belt) },
            { "Gloves", new Shape(DressGloves, null) },
            { "Gauntlets", new Shape(DressGauntlets, null) },
            { "Trousers", new Shape(DressTrousers, null) },
            { "Greaves", new Shape(DressGreaves, null) },
            { "Boots", new Shape(DressBoots, null) },
            { "PlateBoots", new Shape(DressPlateBoots, null) },
            { "Sword", new Shape(null, Sword) },
            { "Axe", new Shape(null, Axe) },
            { "Staff", new Shape(null, Staff) },
            { "Shield", new Shape(null, Shield) },
            { "Outfit", new Shape(DressOutfit, OutfitHat) },
        };

        /// <summary>The shape of an item whose `Look.Model` is not known here, by slot type.</summary>
        private static readonly Dictionary<string, string> DefaultModel = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Head", "Cap" },
            { "Face", "Mask" },
            { "Body", "Tunic" },
            { "Hands", "Gloves" },
            { "Legs", "Trousers" },
            { "Feet", "Boots" },
            { "Costume", "Outfit" },
            { "MainHand", "Sword" },
            { "OffHand", "Shield" },
        };

        /// <summary>
        /// The figure of a character wearing `look`: item ids of ContentDatabase.VisibleSlots in that order (null — an
        /// empty slot; a null or short array — nothing is worn there).
        /// </summary>
        public static Figure Build(ContentDatabase content, string[] look)
        {
            List<EquipmentSlotDto> slots = content.VisibleSlots;
            int count = look == null ? 0 : Math.Min(look.Length, slots.Count);
            var items = new LookComponent[count];
            for (int i = 0; i < count; i++)
            {
                items[i] = look[i] != null && content.Items.TryGetValue(look[i], out ItemDefinition item) ? item.Get<LookComponent>() : null;
            }
            HashSet<string> covered = Covered(slots, items, null);
            // An item that is itself covered covers nothing: under a costume the helmet no longer hides the mask.
            covered = Covered(slots, items, covered);

            var paint = new HumanPaint();
            var worn = new List<HumanBody.Worn>();
            var shapes = new Shape[count];
            for (int i = 0; i < count; i++)
            {
                if (items[i] == null || covered.Contains(slots[i].SlotType))
                {
                    items[i] = null;
                    continue;
                }
                shapes[i] = ShapeOf(items[i], slots[i].SlotType);
                shapes[i].Dress?.Invoke(paint, worn, ColorOf(items[i].Color, WorldPalette.Steel), ColorOf(items[i].Trim, WorldPalette.Gold));
            }
            var builder = new FigureBuilder("Character");
            HumanRig rig = HumanBody.Create(builder, paint, worn);
            for (int i = 0; rig != null && i < count; i++)
            {
                if (items[i] != null)
                {
                    shapes[i].Attach?.Invoke(builder, rig, ColorOf(items[i].Color, WorldPalette.Steel), ColorOf(items[i].Trim, WorldPalette.Gold));
                }
            }
            builder.ToModel();
            return builder.Figure;
        }

        /// <summary>The look of one's own character from the private state (the character window's portrait).</summary>
        public static string[] FromEquipment(ContentDatabase content, EquipmentSlotSnapshot[] equipment)
        {
            List<EquipmentSlotDto> slots = content.VisibleSlots;
            var look = new string[slots.Count];
            foreach (EquipmentSlotSnapshot worn in equipment ?? new EquipmentSlotSnapshot[0])
            {
                int index = slots.FindIndex(s => s.Id == worn.SlotId);
                if (index >= 0)
                {
                    look[index] = worn.DefinitionId;
                }
            }
            return look;
        }

        public static bool Same(string[] a, string[] b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Slot types covered by the worn items; items in slots listed in `ignore` do not count.</summary>
        private static HashSet<string> Covered(List<EquipmentSlotDto> slots, LookComponent[] worn, HashSet<string> ignore)
        {
            var covered = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < worn.Length; i++)
            {
                if (worn[i] != null && (ignore == null || !ignore.Contains(slots[i].SlotType)))
                {
                    covered.UnionWith(worn[i].Hides);
                }
            }
            return covered;
        }

        private static Shape ShapeOf(LookComponent look, string slotType)
        {
            if (look.Model != null && Shapes.TryGetValue(look.Model, out Shape shape))
            {
                return shape;
            }
            return DefaultModel.TryGetValue(slotType, out string model) ? Shapes[model] : default;
        }

        private static Color ColorOf(string html, Color fallback) =>
            !string.IsNullOrEmpty(html) && ColorUtility.TryParseHtmlString(html, out Color color) ? color : fallback;

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>A mount at the centre of the head, in the model's axes: headgear is laid out around it.</summary>
        private static Transform OnHead(FigureBuilder b, HumanRig rig)
        {
            HumanModel model = rig.Model;
            Transform mount = rig.Mount("Headgear", HumanBone.Head, 0f, model.HeadCentre - model.Joints[(int)HumanBone.Head], Vector3.zero);
            b.In(mount);
            return mount;
        }

        // ---------- head and face ----------

        /// <summary>An open helmet: a dome with a rim and a nose guard.</summary>
        private static void DressCap(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Hair = false;
            worn.Add(new HumanBody.Worn("dome", main));
        }

        private static void CapTrim(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            OnHead(b, rig);
            Vector3 r = rig.Model.HeadRadii;
            b.Tube(V(0f, 0.055f, -0.004f), V(r.x * 2.46f, 0.016f, r.z * 2.34f), trim);
            b.Box(V(0f, 0.015f, r.z * 1.13f), V(0.022f, 0.085f, 0.012f), trim);
        }

        /// <summary>A closed helmet: the shell, an eye slit, a cross of trim on the face and a crest.</summary>
        private static void DressHelm(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Hair = false;
            worn.Add(new HumanBody.Worn("helm", main));
        }

        private static void HelmTrim(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            OnHead(b, rig);
            Vector3 r = rig.Model.HeadRadii;
            float front = r.z * 1.2f;
            b.Box(V(0f, 0.012f, front - 0.004f), V(0.12f, 0.016f, 0.02f), WorldPalette.Eye);
            b.Box(V(0f, -0.03f, front + 0.002f), V(0.02f, 0.13f, 0.012f), trim);
            b.Box(V(0f, 0.036f, front - 0.002f), V(0.13f, 0.014f, 0.014f), trim);
            b.Box(V(0f, r.y * 1.14f + 0.03f, -0.01f), V(0.018f, 0.05f, 0.17f), trim);
        }

        private static void DressHood(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Hair = false;
            worn.Add(new HumanBody.Worn("hood", main));
        }

        /// <summary>A pointed hat with a band.</summary>
        private static void Hat(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            OnHead(b, rig);
            b.Tube(V(0f, 0.085f, 0f), V(0.38f, 0.018f, 0.38f), main);
            b.Tube(V(0f, 0.135f, 0f), V(0.22f, 0.09f, 0.22f), main);
            b.Tube(V(0f, 0.215f, -0.01f), V(0.14f, 0.09f, 0.14f), V(-8f, 0f, 0f), main);
            b.Tube(V(0f, 0.29f, -0.03f), V(0.07f, 0.08f, 0.07f), V(-16f, 0f, 0f), main);
            b.Tube(V(0f, 0.105f, 0f), V(0.23f, 0.025f, 0.23f), trim);
        }

        /// <summary>A half mask over the eyes with a feather.</summary>
        private static void Mask(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            OnHead(b, rig);
            HumanModel model = rig.Model;
            float eyeHeight = model.Eyes.y - model.HeadCentre.y;
            float face = model.Eyes.z - model.HeadCentre.z;
            b.Box(V(0f, eyeHeight, face + 0.008f), V(0.15f, 0.045f, 0.03f), main);
            b.Box(V(-0.032f, eyeHeight, face + 0.024f), V(0.03f, 0.018f, 0.004f), WorldPalette.Eye);
            b.Box(V(0.032f, eyeHeight, face + 0.024f), V(0.03f, 0.018f, 0.004f), WorldPalette.Eye);
            b.Box(V(0.085f, eyeHeight + 0.06f, face - 0.02f), V(0.015f, 0.1f, 0.01f), V(0f, 0f, -25f), trim);
        }

        // ---------- body ----------

        private static void DressTunic(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(main, HumanRegion.Chest, HumanRegion.Belly, HumanRegion.Shoulder);
        }

        /// <summary>A robe: long sleeves and a skirt down to the shins.</summary>
        private static void DressRobe(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(main, HumanRegion.Chest, HumanRegion.Belly, HumanRegion.Shoulder, HumanRegion.UpperArm, HumanRegion.Forearm);
            worn.Add(new HumanBody.Worn("skirt", main));
        }

        /// <summary>A breastplate with shoulder plates over a padded shirt.</summary>
        private static void DressPlate(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(WorldPalette.Tone(main, 0.55f), HumanRegion.Chest, HumanRegion.Belly, HumanRegion.Shoulder);
            worn.Add(new HumanBody.Worn("cuirass", main));
            worn.Add(new HumanBody.Worn("pauldrons", WorldPalette.Tone(main, 1.2f)));
        }

        private static void Belt(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(rig.Mount("Belt", HumanBone.Hips, 0f, V(0f, 0.06f, 0.005f), Vector3.zero));
            b.Tube(Vector3.zero, V(0.345f, 0.035f, 0.25f), trim);
        }

        // ---------- hands, legs, feet ----------

        private static void DressGloves(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim) => paint.Set(main, HumanRegion.Hand);

        private static void DressGauntlets(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(WorldPalette.Tone(main, 0.7f), HumanRegion.Hand);
            worn.Add(new HumanBody.Worn("bracers", main));
        }

        private static void DressTrousers(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(main, HumanRegion.Hips, HumanRegion.Thigh, HumanRegion.Shin, HumanRegion.Calf);
        }

        private static void DressGreaves(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(WorldPalette.Tone(main, 0.55f), HumanRegion.Hips, HumanRegion.Thigh, HumanRegion.Shin, HumanRegion.Calf);
            worn.Add(new HumanBody.Worn("greaves", main));
        }

        private static void DressBoots(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(main, HumanRegion.Calf, HumanRegion.Foot);
            worn.Add(new HumanBody.Worn("boots", main));
        }

        private static void DressPlateBoots(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            paint.Set(main, HumanRegion.Calf, HumanRegion.Foot);
            worn.Add(new HumanBody.Worn("boots", WorldPalette.Tone(main, 1.15f)));
        }

        // ---------- weapons ----------

        private const float PalmFromWrist = 0.085f;

        /// <summary>A sword in the right hand, its point lowered forward.</summary>
        private static void Sword(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(rig.Mount("Sword", HumanBone.HandR, PalmFromWrist, Vector3.zero, V(38f, 0f, 0f)));
            b.Box(V(0f, 0f, 0.42f), V(0.035f, 0.06f, 0.72f), main);
            b.Box(V(0f, 0f, 0.05f), V(0.18f, 0.04f, 0.03f), trim);
            b.Ball(V(0f, 0f, -0.09f), V(0.05f, 0.05f, 0.05f), trim);
        }

        /// <summary>A two-handed axe carried in the right hand, its head up.</summary>
        private static void Axe(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(rig.Mount("Axe", HumanBone.HandR, PalmFromWrist, Vector3.zero, V(-65f, 0f, 0f)));
            b.Tube(V(0f, 0f, 0.3f), V(0.035f, 1.1f, 0.035f), V(90f, 0f, 0f), WorldPalette.Wood);
            b.Box(V(0f, 0f, 0.74f), V(0.025f, 0.34f, 0.2f), main);
            b.Box(V(0f, 0f, 0.74f), V(0.05f, 0.09f, 0.08f), trim);
        }

        /// <summary>A staff held upright in the right hand, with an orb of the trim colour.</summary>
        private static void Staff(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(rig.Mount("Staff", HumanBone.HandR, PalmFromWrist, Vector3.zero, Vector3.zero));
            b.Tube(V(0f, 0.2f, 0f), V(0.035f, 1.5f, 0.035f), main);
            b.Tube(V(0f, 0.96f, 0f), V(0.08f, 0.04f, 0.08f), WorldPalette.Gold);
            Transform orb = b.GlowBall(V(0f, 1.05f, 0f), V(0.13f, 0.13f, 0.13f), trim);
            b.Bob(orb, 0.015f, 0.6f);
        }

        /// <summary>A round shield on the left forearm, facing outwards.</summary>
        private static void Shield(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(rig.Mount("Shield", HumanBone.ForearmL, 0.13f, V(-0.07f, 0f, 0f), Vector3.zero));
            b.Tube(Vector3.zero, V(0.5f, 0.04f, 0.5f), V(0f, 0f, 90f), main);
            b.Tube(V(0.006f, 0f, 0f), V(0.55f, 0.022f, 0.55f), V(0f, 0f, 90f), trim);
            b.Ball(V(-0.025f, 0f, 0f), V(0.06f, 0.13f, 0.13f), trim);
        }

        // ---------- costume ----------

        /// <summary>A full costume: a jacket, dark trousers, boots, light gloves and a top hat with a feather.</summary>
        private static void DressOutfit(HumanPaint paint, List<HumanBody.Worn> worn, Color main, Color trim)
        {
            Color dark = WorldPalette.Tone(main, 0.45f);
            paint.Set(main, HumanRegion.Chest, HumanRegion.Belly, HumanRegion.Shoulder, HumanRegion.UpperArm, HumanRegion.Forearm);
            paint.Set(dark, HumanRegion.Hips, HumanRegion.Thigh, HumanRegion.Shin, HumanRegion.Calf, HumanRegion.Foot);
            paint.Set(WorldPalette.Cream, HumanRegion.Hand, HumanRegion.Neck);
            worn.Add(new HumanBody.Worn("boots", WorldPalette.Boots));
        }

        private static void OutfitHat(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            Color dark = WorldPalette.Tone(main, 0.45f);
            Belt(b, rig, main, trim);
            OnHead(b, rig);
            b.Tube(V(0f, 0.095f, 0f), V(0.31f, 0.016f, 0.31f), dark);
            b.Tube(V(0f, 0.18f, 0f), V(0.2f, 0.16f, 0.2f), dark);
            b.Tube(V(0f, 0.12f, 0f), V(0.21f, 0.03f, 0.21f), trim);
            b.Box(V(0.1f, 0.2f, 0f), V(0.012f, 0.14f, 0.04f), V(0f, 0f, -18f), WorldPalette.Cream);
        }
    }
}
