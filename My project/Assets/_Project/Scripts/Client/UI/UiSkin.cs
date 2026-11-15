using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Client.UI
{
    /// <summary>
    /// The drawn look of windows: sprites from `Resources/UI/&lt;name&gt;.png` (made by `tools/UiGen`). Most of them are
    /// stretched as "sliced" images — the corners keep their size, the middle stretches — so one small picture frames a
    /// window of any size; the margins that do not stretch are listed here (and in tools/UiGen/skin.py: keep in step).
    /// A missing sprite is not an error: the element keeps its flat colour.
    /// </summary>
    public sealed class UiSkin
    {
        public const string Window = "window";
        public const string Header = "header";
        public const string Close = "close";
        public const string Tab = "tab";
        public const string TabSelected = "tab_selected";
        public const string Slot = "slot";
        public const string SlotFrame = "slot_frame";
        public const string Pill = "pill";
        /// <summary>Prefix of a currency's sign: `currency_&lt;Icon of the currency&gt;`.</summary>
        public const string CurrencyPrefix = "currency_";

        private const string Root = "UI/";
        /// <summary>The sprites are drawn at twice the size they have on the reference screen.</summary>
        private const float TexturePixelsPerReferencePixel = 2f;
        private const float ReferencePixelsPerUnit = 100f;

        /// <summary>Margins that do not stretch, in reference pixels: left, bottom, right, top.</summary>
        private static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { Window, new Vector4(22f, 22f, 22f, 22f) },
            { Header, new Vector4(20f, 10f, 20f, 10f) },
            { Tab, new Vector4(12f, 12f, 12f, 12f) },
            { TabSelected, new Vector4(12f, 12f, 12f, 12f) },
            { Slot, new Vector4(14f, 14f, 14f, 14f) },
            { SlotFrame, new Vector4(12f, 12f, 12f, 12f) },
            { Pill, new Vector4(14f, 14f, 14f, 14f) },
        };

        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

        /// <summary>The sprite, or null if there is no such picture.</summary>
        public Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            if (!_sprites.TryGetValue(name, out Sprite sprite))
            {
                Texture2D texture = Resources.Load<Texture2D>(Root + name);
                if (texture != null)
                {
                    Borders.TryGetValue(name, out Vector4 border);
                    sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                        ReferencePixelsPerUnit * TexturePixelsPerReferencePixel, 0, SpriteMeshType.FullRect, border * TexturePixelsPerReferencePixel);
                }
                _sprites[name] = sprite;   // a missing picture is remembered too
            }
            return sprite;
        }

        /// <summary>Draws an image with a sprite of the skin (in its own colours). False — no such sprite, the image is left as it was.</summary>
        public bool Apply(Image image, string name)
        {
            Sprite sprite = Get(name);
            if (sprite == null)
            {
                return false;
            }
            image.sprite = sprite;
            image.type = Borders.ContainsKey(name) ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
            return true;
        }
    }
}
