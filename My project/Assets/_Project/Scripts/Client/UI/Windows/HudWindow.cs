using Game.Client.Localization;
using Game.Shared.Content.Dto;
using Game.Shared.Protocol;
using UnityEngine;
using UnityEngine.UI;
using EntityId = Game.Shared.Core.EntityId;

namespace Game.Client.UI.Windows
{
    /// <summary>
    /// Base of a mechanic window (02, 7.13): header with title, close button and drag handle; content area.
    /// Windows show model data and send commands; they hold no game logic.
    /// </summary>
    public abstract class HudWindow
    {
        protected readonly ClientContext Ctx;
        protected readonly Tooltip Tooltip;
        protected readonly RectTransform Content;
        private readonly RectTransform _root;
        private readonly System.Action<HudWindow> _close;
        private readonly Image _panel;
        private readonly Image _header;
        private readonly Text _title;
        private readonly Button _closeButton;

        protected HudWindow(HudWindowDto definition, RectTransform parent, Canvas canvas, ClientContext ctx, Tooltip tooltip, System.Action<HudWindow> focus, System.Action<HudWindow> close)
            : this(definition, parent, canvas, ctx, tooltip, focus, close, HudLayout.WindowSize)
        {
        }

        protected HudWindow(HudWindowDto definition, RectTransform parent, Canvas canvas, ClientContext ctx, Tooltip tooltip, System.Action<HudWindow> focus, System.Action<HudWindow> close, Vector2 size)
        {
            Definition = definition;
            _close = close;
            Ctx = ctx;
            Tooltip = tooltip;
            Image panel = UiFactory.Panel($"Window_{definition.Id}", parent, HudPalette.PanelBackground);
            _panel = panel;
            _root = UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);

            Image header = UiFactory.Panel("Header", _root, HudPalette.WindowHeader);
            _header = header;
            RectTransform headerRect = header.rectTransform;
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = Vector2.one;
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.sizeDelta = new Vector2(0f, HudLayout.WindowHeaderHeight);
            WindowDragHandle drag = header.gameObject.AddComponent<WindowDragHandle>();
            drag.Init(_root, canvas);
            drag.Focused = () => focus(this);

            Text title = UiFactory.Label("Title", headerRect, ctx.Font, HudLayout.FontNormal, TextAnchor.MiddleLeft, HudPalette.Text);
            UiFactory.Stretch(title.rectTransform, HudLayout.Gap * 2f);
            title.text = ctx.Text.Get(definition.NameKey);
            _title = title;

            Button closeButton = UiFactory.Button("Close", headerRect, ctx.Font, ctx.Text.Get(UiKeys.Close), () => close(this));
            _closeButton = closeButton;
            UiFactory.Place((RectTransform)closeButton.transform, Vector2.one, Vector2.one, Vector2.zero,
                new Vector2(HudLayout.WindowHeaderHeight, HudLayout.WindowHeaderHeight));

            Content = UiFactory.Rect("Content", _root);
            Content.anchorMin = Vector2.zero;
            Content.anchorMax = Vector2.one;
            Content.offsetMin = new Vector2(HudLayout.Margin, HudLayout.Margin);
            Content.offsetMax = new Vector2(-HudLayout.Margin, -HudLayout.WindowHeaderHeight - HudLayout.Gap);
            _root.gameObject.SetActive(false);
        }

        /// <summary>
        /// Draws the window with the skin (UiSkin): a framed panel, a title plate with the name in capitals and a drawn
        /// close button; the content area moves inside the frame. Call from the constructor of a window, before laying
        /// out its content. Without the skin's pictures the window stays as it was. True if the skin was applied.
        /// </summary>
        protected bool UseSkin()
        {
            UiSkin skin = Ctx.Skin;
            if (!skin.Apply(_panel, UiSkin.Window))
            {
                return false;
            }
            skin.Apply(_header, UiSkin.Header);
            RectTransform header = _header.rectTransform;
            header.offsetMin = new Vector2(HudLayout.SkinFrameInset, -HudLayout.SkinFrameInset - HudLayout.SkinHeaderHeight);
            header.offsetMax = new Vector2(-HudLayout.SkinFrameInset, -HudLayout.SkinFrameInset);

            _title.text = _title.text.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
            _title.fontSize = HudLayout.FontLarge;
            _title.fontStyle = FontStyle.Bold;
            _title.color = HudPalette.WindowTitle;
            _title.rectTransform.offsetMin = new Vector2(HudLayout.SkinTitleIndent, 0f);

            var closeImage = (Image)_closeButton.targetGraphic;
            if (skin.Apply(closeImage, UiSkin.Close))
            {
                _closeButton.GetComponentInChildren<Text>().text = string.Empty;
                float inset = (HudLayout.SkinHeaderHeight - HudLayout.SkinCloseSize) * 0.5f;
                UiFactory.Place((RectTransform)_closeButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-inset, 0f),
                    new Vector2(HudLayout.SkinCloseSize, HudLayout.SkinCloseSize));
            }
            Content.offsetMin = new Vector2(HudLayout.SkinPadding, HudLayout.SkinPadding);
            Content.offsetMax = new Vector2(-HudLayout.SkinPadding, -HudLayout.SkinFrameInset * 2f - HudLayout.SkinHeaderHeight);
            return true;
        }

        public HudWindowDto Definition { get; }

        public bool IsOpen => _root.gameObject.activeSelf;

        public void SetOpen(bool open)
        {
            _root.gameObject.SetActive(open);
            if (open)
            {
                _root.SetAsLastSibling();
                if (Ctx.State.Player != null)
                {
                    Refresh(Ctx.State.Player);
                }
            }
            else
            {
                Tooltip.Hide();
            }
            OnVisibilityChanged(open);
        }

        /// <summary>Lets windows start or stop expensive work (preview cameras) only while visible.</summary>
        protected virtual void OnVisibilityChanged(bool open)
        {
        }

        public void BringToFront() => _root.SetAsLastSibling();

        /// <summary>Lets a window close itself (e.g. NPC windows when the player walks away, 02 7.13).</summary>
        protected void RequestClose() => _close(this);

        /// <summary>Called on open and on every player snapshot while open (data subscription only while open, 02 7.13).</summary>
        public abstract void Refresh(PlayerStateSnapshot state);

        /// <summary>Station windows (whetstone, anvil) close when the player walks away from the clicked station (02, 7.13).</summary>
        protected bool IsNearActiveStation(PlayerStateSnapshot state)
        {
            if (!Ctx.State.TryGetEntity(Ctx.ActiveStation, out EntitySnapshot station)
                || !Ctx.State.TryGetEntity(state.EntityId, out EntitySnapshot player))
            {
                return false;
            }
            return Game.Shared.Core.Vec3.DistanceXZ(station.Position, player.Position) <= Ctx.Content.Config.InteractRange;
        }

        protected Text Row(string name, Transform parent, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text text = UiFactory.Label(name, parent, Ctx.Font, HudLayout.FontNormal, alignment, HudPalette.Text);
            text.rectTransform.sizeDelta = new Vector2(0f, HudLayout.RowHeight);
            LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = HudLayout.RowHeight;
            layout.preferredHeight = HudLayout.RowHeight;
            return text;
        }

        protected RectTransform VerticalList(string name, Transform parent)
        {
            RectTransform list = UiFactory.Rect(name, parent);
            UiFactory.Stretch(list);
            VerticalLayoutGroup layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = HudLayout.Gap;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            return list;
        }
    }
}
