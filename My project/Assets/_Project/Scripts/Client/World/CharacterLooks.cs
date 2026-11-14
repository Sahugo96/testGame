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
    /// slots (<see cref="EntitySnapshot.Look"/>); here the bare body in underwear is built and every item adds its look
    /// from the item's Look component: it repaints the body segments it covers and hangs shapes on the joints.
    /// An item may cover other slots (a closed helmet — the face accessory, a costume — the armour); a covered item
    /// is not drawn and covers nothing itself. The shapes are placeholders from primitives, chosen by the key
    /// `Look.Model`; an unknown key uses the slot type's default shape. Temporary (DEFAULT, question 90).
    /// </summary>
    public static class CharacterLooks
    {
        private delegate void PaintStep(HumanPaint paint, Color main, Color trim);

        private delegate void AttachStep(FigureBuilder b, HumanRig rig, Color main, Color trim);

        private struct Shape
        {
            public PaintStep Paint;
            public AttachStep Attach;

            public Shape(PaintStep paint, AttachStep attach)
            {
                Paint = paint;
                Attach = attach;
            }
        }

        private static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>(StringComparer.Ordinal)
        {
            { "Cap", new Shape(CoverHair, Cap) },
            { "Helm", new Shape(CoverHair, Helm) },
            { "Hood", new Shape(CoverHair, Hood) },
            { "Hat", new Shape(CoverHair, Hat) },
            { "Mask", new Shape(null, Mask) },
            { "Plate", new Shape(PaintPlate, Plate) },
            { "Robe", new Shape(PaintSleeved, Robe) },
            { "Tunic", new Shape(PaintTunic, Belt) },
            { "Gloves", new Shape(PaintHands, GloveCuffs) },
            { "Gauntlets", new Shape(PaintForearms, Gauntlets) },
            { "Trousers", new Shape(PaintLegs, null) },
            { "Greaves", new Shape(PaintLegs, KneePlates) },
            { "Boots", new Shape(PaintFeet, BootTops) },
            { "PlateBoots", new Shape(PaintFeet, PlateBoots) },
            { "Sword", new Shape(null, Sword) },
            { "Axe", new Shape(null, Axe) },
            { "Staff", new Shape(null, Staff) },
            { "Shield", new Shape(null, Shield) },
            { "Outfit", new Shape(PaintOutfit, Outfit) },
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
            var worn = new LookComponent[count];
            for (int i = 0; i < count; i++)
            {
                worn[i] = look[i] != null && content.Items.TryGetValue(look[i], out ItemDefinition item) ? item.Get<LookComponent>() : null;
            }
            HashSet<string> covered = Covered(slots, worn, null);
            // An item that is itself covered covers nothing: under a costume the helmet no longer hides the mask.
            covered = Covered(slots, worn, covered);

            var paint = new HumanPaint();
            var shapes = new Shape[count];
            for (int i = 0; i < count; i++)
            {
                if (worn[i] == null || covered.Contains(slots[i].SlotType))
                {
                    worn[i] = null;
                    continue;
                }
                shapes[i] = ShapeOf(worn[i], slots[i].SlotType);
                shapes[i].Paint?.Invoke(paint, ColorOf(worn[i].Color, WorldPalette.Steel), ColorOf(worn[i].Trim, WorldPalette.Gold));
            }
            var builder = new FigureBuilder("Character");
            HumanRig rig = WorldFigures.HumanBody(builder, paint);
            for (int i = 0; i < count; i++)
            {
                if (worn[i] != null)
                {
                    shapes[i].Attach?.Invoke(builder, rig, ColorOf(worn[i].Color, WorldPalette.Steel), ColorOf(worn[i].Trim, WorldPalette.Gold));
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

        private static Transform Bone(HumanRig rig, HumanBone bone) => rig.Bones[(int)bone];

        // ---------- head and face ----------

        private static void CoverHair(HumanPaint paint, Color main, Color trim) => paint.Hair = false;

        /// <summary>An open helmet: a cap with a rim and a nose guard.</summary>
        private static void Cap(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Head));
            b.Ball(V(0f, 0.25f, -0.01f), V(0.5f, 0.38f, 0.5f), main);
            b.Tube(V(0f, 0.2f, 0f), V(0.51f, 0.05f, 0.51f), trim);
            b.Box(V(0f, 0.17f, 0.225f), V(0.05f, 0.16f, 0.03f), trim);
        }

        /// <summary>A closed helmet: a dome, a face plate with an eye slit and a cross of trim, a crest.</summary>
        private static void Helm(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Head));
            b.Ball(V(0f, 0.2f, 0f), V(0.52f, 0.52f, 0.52f), main);
            b.Box(V(0f, 0.12f, 0.2f), V(0.3f, 0.28f, 0.1f), main);
            b.Box(V(0f, 0.19f, 0.252f), V(0.26f, 0.045f, 0.02f), WorldPalette.Eye);
            b.Box(V(0f, 0.15f, 0.258f), V(0.05f, 0.3f, 0.02f), trim);
            b.Box(V(0f, 0.235f, 0.258f), V(0.3f, 0.035f, 0.02f), trim);
            b.Box(V(0f, 0.47f, -0.02f), V(0.06f, 0.1f, 0.34f), trim);
        }

        private static void Hood(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Head));
            b.Ball(V(0f, 0.19f, -0.05f), V(0.52f, 0.54f, 0.5f), main);
            b.In(Bone(rig, HumanBone.Chest));
            b.Box(V(0f, 0.335f, -0.02f), V(0.5f, 0.07f, 0.4f), main);
            b.Ball(V(0f, 0.33f, 0.19f), V(0.08f, 0.08f, 0.05f), trim);
        }

        /// <summary>A pointed hat with a band.</summary>
        private static void Hat(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Head));
            b.Tube(V(0f, 0.36f, 0f), V(0.78f, 0.05f, 0.78f), main);
            b.Tube(V(0f, 0.48f, 0f), V(0.42f, 0.22f, 0.42f), main);
            b.Tube(V(0f, 0.67f, -0.02f), V(0.28f, 0.2f, 0.28f), V(-8f, 0f, 0f), main);
            b.Tube(V(0f, 0.84f, -0.06f), V(0.14f, 0.18f, 0.14f), V(-16f, 0f, 0f), main);
            b.Tube(V(0f, 0.4f, 0f), V(0.44f, 0.05f, 0.44f), trim);
        }

        /// <summary>A half mask over the eyes with a feather.</summary>
        private static void Mask(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Head));
            b.Box(V(0f, 0.19f, 0.2f), V(0.36f, 0.12f, 0.07f), main);
            b.Box(V(-0.09f, 0.19f, 0.238f), V(0.07f, 0.05f, 0.01f), WorldPalette.Eye);
            b.Box(V(0.09f, 0.19f, 0.238f), V(0.07f, 0.05f, 0.01f), WorldPalette.Eye);
            b.Box(V(0.2f, 0.31f, 0.17f), V(0.04f, 0.18f, 0.02f), V(0f, 0f, -25f), trim);
        }

        // ---------- body ----------

        private static void PaintTunic(HumanPaint paint, Color main, Color trim)
        {
            paint.Waist = main;
            paint.Chest = main;
            paint.UpperArm = main;
        }

        private static void PaintSleeved(HumanPaint paint, Color main, Color trim)
        {
            PaintTunic(paint, main, trim);
            paint.Forearm = main;
        }

        private static void PaintPlate(HumanPaint paint, Color main, Color trim)
        {
            paint.Waist = WorldPalette.Tone(main, 0.8f);
            paint.Chest = main;
            paint.UpperArm = WorldPalette.Tone(main, 0.8f);
        }

        private static void Belt(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Waist));
            b.Box(V(0f, 0.02f, 0f), V(0.62f, 0.07f, 0.36f), trim);
        }

        /// <summary>A breastplate with shoulder plates.</summary>
        private static void Plate(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            Color bright = WorldPalette.Tone(main, 1.2f);
            b.In(Bone(rig, HumanBone.Chest));
            b.Box(V(0f, 0.15f, 0.19f), V(0.5f, 0.3f, 0.04f), bright);
            b.Box(V(0f, 0.15f, 0.215f), V(0.06f, 0.3f, 0.01f), trim);
            b.Ball(V(-0.42f, 0.26f, 0f), V(0.32f, 0.26f, 0.34f), bright);
            b.Ball(V(0.42f, 0.26f, 0f), V(0.32f, 0.26f, 0.34f), bright);
        }

        /// <summary>A robe: a skirt down to the shins, a sash and a collar.</summary>
        private static void Robe(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.Hips));
            b.Box(V(0f, -0.3f, 0f), V(0.62f, 0.62f, 0.42f), main);
            b.In(Bone(rig, HumanBone.Waist));
            b.Box(V(0f, 0.02f, 0f), V(0.63f, 0.07f, 0.43f), trim);
            b.In(Bone(rig, HumanBone.Chest));
            b.Box(V(0f, 0.31f, 0.13f), V(0.3f, 0.06f, 0.12f), trim);
        }

        // ---------- hands, legs, feet ----------

        private static void PaintHands(HumanPaint paint, Color main, Color trim) => paint.Hand = main;

        private static void PaintForearms(HumanPaint paint, Color main, Color trim)
        {
            paint.Hand = main;
            paint.Forearm = WorldPalette.Tone(main, 0.8f);
        }

        private static void PaintLegs(HumanPaint paint, Color main, Color trim)
        {
            paint.Hips = WorldPalette.Tone(main, 0.85f);
            paint.Thigh = main;
            paint.Shin = main;
        }

        private static void PaintFeet(HumanPaint paint, Color main, Color trim) => paint.Foot = main;

        private static void GloveCuffs(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            OnBoth(b, rig, HumanBone.ForearmL, HumanBone.ForearmR, () => b.Box(V(0f, -0.25f, 0f), V(0.2f, 0.08f, 0.22f), trim));
        }

        private static void Gauntlets(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            Color bright = WorldPalette.Tone(main, 1.15f);
            OnBoth(b, rig, HumanBone.ForearmL, HumanBone.ForearmR, () =>
            {
                b.Box(V(0f, -0.14f, 0f), V(0.22f, 0.2f, 0.24f), bright);
                b.Box(V(0f, -0.03f, 0f), V(0.23f, 0.04f, 0.25f), trim);
            });
        }

        private static void KneePlates(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            Color bright = WorldPalette.Tone(main, 1.2f);
            OnBoth(b, rig, HumanBone.LowerLegL, HumanBone.LowerLegR, () =>
            {
                b.Ball(V(0f, 0f, 0.08f), V(0.2f, 0.18f, 0.16f), bright);
                b.Box(V(0f, -0.2f, 0.125f), V(0.16f, 0.3f, 0.02f), trim);
            });
        }

        private static void BootTops(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            OnBoth(b, rig, HumanBone.LowerLegL, HumanBone.LowerLegR, () =>
            {
                b.Box(V(0f, -0.33f, 0f), V(0.25f, 0.16f, 0.27f), main);
                b.Box(V(0f, -0.26f, 0f), V(0.26f, 0.03f, 0.28f), trim);
            });
        }

        private static void PlateBoots(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            BootTops(b, rig, main, trim);
            OnBoth(b, rig, HumanBone.FootL, HumanBone.FootR, () => b.Box(V(0f, 0.03f, 0.2f), V(0.27f, 0.1f, 0.1f), trim));
        }

        // ---------- weapons ----------

        /// <summary>A sword in the right hand: the blade points forward.</summary>
        private static void Sword(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.HandR));
            b.Box(V(0f, -0.02f, 0.5f), V(0.05f, 0.1f, 0.8f), main);
            b.Box(V(0f, -0.02f, 0.1f), V(0.24f, 0.06f, 0.05f), trim);
            b.Ball(V(0f, -0.02f, -0.07f), V(0.08f, 0.08f, 0.08f), trim);
        }

        /// <summary>A two-handed axe held in the right hand.</summary>
        private static void Axe(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.HandR));
            b.Tube(V(0f, -0.02f, 0.4f), V(0.06f, 1.3f, 0.06f), V(90f, 0f, 0f), WorldPalette.Wood);
            b.Box(V(0f, -0.02f, 0.9f), V(0.04f, 0.56f, 0.28f), main);
            b.Box(V(0f, -0.02f, 0.9f), V(0.09f, 0.14f, 0.12f), trim);
        }

        /// <summary>A staff in the right hand with an orb of the trim colour.</summary>
        private static void Staff(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.HandR));
            b.Tube(V(0f, 0.35f, 0.06f), V(0.07f, 1.9f, 0.07f), main);
            b.Tube(V(0f, 1.3f, 0.06f), V(0.16f, 0.08f, 0.16f), WorldPalette.Gold);
            Transform orb = b.GlowBall(V(0f, 1.45f, 0.06f), V(0.22f, 0.22f, 0.22f), trim);
            b.Bob(orb, 0.03f, 0.6f);
        }

        /// <summary>A round shield on the left forearm, facing outwards.</summary>
        private static void Shield(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            b.In(Bone(rig, HumanBone.ForearmL));
            b.Tube(V(-0.15f, -0.06f, 0.02f), V(0.62f, 0.07f, 0.62f), V(0f, 0f, 90f), main);
            b.Tube(V(-0.14f, -0.06f, 0.02f), V(0.68f, 0.04f, 0.68f), V(0f, 0f, 90f), trim);
            b.Ball(V(-0.19f, -0.06f, 0.02f), V(0.1f, 0.2f, 0.2f), trim);
        }

        // ---------- costume ----------

        private static void PaintOutfit(HumanPaint paint, Color main, Color trim)
        {
            Color dark = WorldPalette.Tone(main, 0.45f);
            paint.Hair = false;
            paint.Waist = main;
            paint.Chest = main;
            paint.UpperArm = main;
            paint.Forearm = main;
            paint.Hand = WorldPalette.Cream;
            paint.Hips = dark;
            paint.Thigh = dark;
            paint.Shin = dark;
            paint.Foot = WorldPalette.Boots;
        }

        /// <summary>A full costume: a jacket with lapels and buttons, a top hat with a feather.</summary>
        private static void Outfit(FigureBuilder b, HumanRig rig, Color main, Color trim)
        {
            Color dark = WorldPalette.Tone(main, 0.45f);
            b.In(Bone(rig, HumanBone.Chest));
            b.Box(V(-0.12f, 0.17f, 0.185f), V(0.12f, 0.3f, 0.02f), V(0f, 0f, 12f), trim);
            b.Box(V(0.12f, 0.17f, 0.185f), V(0.12f, 0.3f, 0.02f), V(0f, 0f, -12f), trim);
            b.Box(V(0f, 0.32f, 0.16f), V(0.16f, 0.06f, 0.06f), WorldPalette.Cream);
            b.In(Bone(rig, HumanBone.Waist));
            b.Ball(V(0f, 0.22f, 0.175f), V(0.05f, 0.05f, 0.03f), trim);
            b.Ball(V(0f, 0.1f, 0.175f), V(0.05f, 0.05f, 0.03f), trim);
            b.Box(V(0f, 0.01f, 0f), V(0.62f, 0.06f, 0.36f), trim);
            b.In(Bone(rig, HumanBone.Head));
            b.Tube(V(0f, 0.36f, 0f), V(0.62f, 0.04f, 0.62f), dark);
            b.Tube(V(0f, 0.51f, 0f), V(0.38f, 0.28f, 0.38f), dark);
            b.Tube(V(0f, 0.41f, 0f), V(0.4f, 0.06f, 0.4f), trim);
            b.Box(V(0.2f, 0.56f, 0f), V(0.03f, 0.26f, 0.08f), V(0f, 0f, -18f), WorldPalette.Cream);
        }

        private static void OnBoth(FigureBuilder b, HumanRig rig, HumanBone left, HumanBone right, Action add)
        {
            b.In(Bone(rig, left));
            add();
            b.In(Bone(rig, right));
            add();
        }
    }
}
