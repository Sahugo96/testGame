using System.Collections.Generic;

namespace Game.Shared.Content.Items
{
    /// <summary>
    /// How a worn item looks on the character (04, 7.9.1 «Внешний вид»). The server never reads it: it only tells the
    /// clients which items a player wears, and every client dresses the figure itself from this data.
    /// Requires Equipment and EquipSlot.
    /// </summary>
    public sealed class LookComponent : ItemComponent
    {
        public override string Type => ItemComponentTypes.Look;

        /// <summary>Key of the shape on the client (a helmet, a robe, a sword…); an unknown key falls back to the slot's default shape.</summary>
        public string Model;

        /// <summary>Main and trim colours, "#RRGGBB".</summary>
        public string Color;
        public string Trim;

        /// <summary>Slot types whose look this item covers while worn: a closed helmet hides the face accessory, a costume hides the armour.</summary>
        public readonly List<string> Hides = new List<string>();
    }
}
