using System;
using System.Collections.Generic;
using Game.Client.Localization;
using Game.Client.UI.Widgets;
using Game.Shared.Content;
using Game.Shared.Content.Dto;
using Game.Shared.Content.Items;
using Game.Shared.Protocol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Client.UI.Windows
{
    /// <summary>
    /// Backpack with sections as tabs (developer request v11): equipment, consumables, loot, resources, quest items —
    /// from bag_sections.json. Each section has its own capacity; the server puts items into the section of their category.
    /// Click equips equipment or uses a consumable; tooltip shows details. Dragging a stack onto another cell of the tab
    /// moves it (merges into the same item, swaps with another); with Shift held half the stack is split off, with Ctrl one
    /// (decision of the developer). The server checks the move.
    /// The look follows the developer's mock-up (v37): a framed window drawn with the skin, a row of tabs, a grid of
    /// seven columns that always shows whole rows (cells beyond the section's capacity are dimmed), and at the bottom
    /// a plate per currency and how full the section is.
    /// </summary>
    public sealed class BackpackWindow : HudWindow
    {
        private const float TabHeight = 34f;
        private const float FooterHeight = 36f;
        private const float RowSpacing = 8f;
        private const float CurrencyWidth = 190f;
        private const float CurrencyIconSize = 28f;
        private const float CapacityWidth = 110f;
        private const int MinTabFont = 9;

        private readonly List<SlotView> _slots = new List<SlotView>();
        private readonly List<Image> _tabs = new List<Image>();
        private readonly List<Text> _tabLabels = new List<Text>();
        private readonly List<Text> _currencyAmounts = new List<Text>();
        private readonly List<string> _currencyNames = new List<string>();
        private readonly RectTransform _footer;
        private readonly Text _capacity;
        private readonly bool _skinned;
        private int _section;
        private int _shownSection = -1;
        private int _dragFrom = -1;

        public BackpackWindow(HudWindowDto definition, RectTransform parent, Canvas canvas, ClientContext ctx, Tooltip tooltip,
            Action<HudWindow> focus, Action<HudWindow> close) : base(definition, parent, canvas, ctx, tooltip, focus, close, SizeFor(ctx))
        {
            _skinned = UseSkin();
            int sections = ctx.Content.BagSections.Count;
            for (int i = 0; i < sections; i++)
            {
                int index = i;
                Button tab = UiFactory.Button($"Tab_{ctx.Content.BagSections[i].Id}", Content, ctx.Font,
                    ctx.Text.Get(ctx.Content.BagSections[i].NameKey), () => SelectSection(index));
                var rect = (RectTransform)tab.transform;
                rect.anchorMin = new Vector2((float)i / sections, 1f);
                rect.anchorMax = new Vector2((float)(i + 1) / sections, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 0f : HudLayout.Gap * 0.5f, -TabHeight);
                rect.offsetMax = new Vector2(i == sections - 1 ? 0f : -HudLayout.Gap * 0.5f, 0f);
                Text label = tab.GetComponentInChildren<Text>();
                UiFactory.Stretch(label.rectTransform, HudLayout.Gap);
                label.fontSize = HudLayout.FontSmall;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = MinTabFont;
                label.resizeTextMaxSize = HudLayout.FontSmall;
                _tabs.Add((Image)tab.targetGraphic);
                _tabLabels.Add(label);
            }

            RectTransform gridRect = UiFactory.Rect("Grid", Content);
            gridRect.anchorMin = Vector2.zero;
            gridRect.anchorMax = Vector2.one;
            gridRect.offsetMin = new Vector2(0f, FooterHeight + RowSpacing);
            gridRect.offsetMax = new Vector2(0f, -TabHeight - RowSpacing);
            GridLayoutGroup grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(HudLayout.BagSlotSize, HudLayout.BagSlotSize);
            grid.spacing = new Vector2(HudLayout.Gap, HudLayout.Gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = HudLayout.BagColumns;
            int cells = Rows(ctx) * HudLayout.BagColumns;
            for (int i = 0; i < cells; i++)
            {
                var slot = new SlotView($"Bag{i}", gridRect, ctx.Font, HudLayout.BagSlotSize);
                slot.UseSkin(ctx.Skin);
                int local = i;
                slot.Bind(() => Enter(local), () => Exit(local), button => OnClick(local, button));
                slot.BindDrag(() => BeginDrag(local), EndDrag, () => Drop(local));
                _slots.Add(slot);
            }

            _footer = UiFactory.Rect("Footer", Content);
            _footer.anchorMin = Vector2.zero;
            _footer.anchorMax = new Vector2(1f, 0f);
            _footer.pivot = new Vector2(0.5f, 0f);
            _footer.sizeDelta = new Vector2(0f, FooterHeight);
            _capacity = UiFactory.Label("Capacity", _footer, ctx.Font, HudLayout.FontNormal, TextAnchor.MiddleRight, HudPalette.TextDim);
            UiFactory.Place(_capacity.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(CapacityWidth, FooterHeight));
        }

        /// <summary>Whole rows enough for the largest section.</summary>
        private static int Rows(ClientContext ctx)
        {
            int largest = 0;
            foreach (BagSection section in ctx.Content.BagSections)
            {
                largest = Math.Max(largest, section.Size);
            }
            return Math.Max(1, (largest + HudLayout.BagColumns - 1) / HudLayout.BagColumns);
        }

        /// <summary>The window is as large as its grid: the columns and rows of cells plus the header, the tabs and the footer.</summary>
        private static Vector2 SizeFor(ClientContext ctx)
        {
            int rows = Rows(ctx);
            float width = HudLayout.BagColumns * HudLayout.BagSlotSize + (HudLayout.BagColumns - 1) * HudLayout.Gap + HudLayout.SkinPadding * 2f;
            float height = HudLayout.SkinFrameInset * 2f + HudLayout.SkinHeaderHeight + TabHeight + RowSpacing
                + rows * HudLayout.BagSlotSize + (rows - 1) * HudLayout.Gap + RowSpacing + FooterHeight + HudLayout.SkinPadding;
            return new Vector2(width, height);
        }

        public override void Refresh(PlayerStateSnapshot state)
        {
            ShowCurrencies(state);
            BagSection section = Ctx.Content.BagSections[_section];
            _capacity.text = Ctx.Text.Format(UiKeys.ValueOfMax, Used(state, section), section.Size);
            if (_shownSection != _section)
            {
                _shownSection = _section;
                for (int t = 0; t < _tabs.Count; t++)
                {
                    bool selected = t == _section;
                    if (_skinned)
                    {
                        Ctx.Skin.Apply(_tabs[t], selected ? UiSkin.TabSelected : UiSkin.Tab);
                    }
                    _tabLabels[t].color = selected ? HudPalette.Cast : HudPalette.Text;
                }
            }
            for (int i = 0; i < _slots.Count; i++)
            {
                SlotView view = _slots[i];
                bool inSection = i < section.Size;
                view.SetLocked(!inSection);
                ItemSlots.Show(Ctx, view, inSection ? state.Bag[section.Start + i] : default);
            }
        }

        /// <summary>05, 7.14.2: the backpack shows every currency — a plate with the currency's sign and the amount.</summary>
        private void ShowCurrencies(PlayerStateSnapshot state)
        {
            CurrencySnapshot[] currencies = state.Currencies ?? new CurrencySnapshot[0];
            for (int i = 0; i < currencies.Length; i++)
            {
                if (i == _currencyAmounts.Count)
                {
                    AddCurrencyPlate(currencies[i].CurrencyId);
                }
                _currencyAmounts[i].text = StatFormat.Grouped(currencies[i].Amount);
            }
        }

        private void AddCurrencyPlate(string currencyId)
        {
            int index = _currencyAmounts.Count;
            Ctx.Content.Currencies.TryGetValue(currencyId, out CurrencyDto currency);
            Image plate = UiFactory.Panel($"Currency_{currencyId}", _footer, HudPalette.SlotBackground);
            Ctx.Skin.Apply(plate, UiSkin.Pill);
            UiFactory.Place(plate.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(index * (CurrencyWidth + HudLayout.Gap), 0f), new Vector2(CurrencyWidth, FooterHeight));
            Sprite sign = currency == null ? null : Ctx.Skin.Get(UiSkin.CurrencyPrefix + currency.Icon) ?? Ctx.Icons.Item(currency.Icon);
            if (sign != null)
            {
                Image icon = UiFactory.Panel("Sign", plate.transform, Color.white, false);
                icon.sprite = sign;
                UiFactory.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(HudLayout.Gap * 1.5f, 0f),
                    new Vector2(CurrencyIconSize, CurrencyIconSize));
            }
            Text amount = UiFactory.Label("Amount", plate.transform, Ctx.Font, HudLayout.FontNormal, TextAnchor.MiddleRight, HudPalette.Text);
            UiFactory.Stretch(amount.rectTransform);
            amount.rectTransform.offsetMin = new Vector2(CurrencyIconSize + HudLayout.Gap * 2f, 0f);
            amount.rectTransform.offsetMax = new Vector2(-HudLayout.Gap * 3f, 0f);
            amount.fontStyle = FontStyle.Bold;
            _currencyAmounts.Add(amount);
            _currencyNames.Add(currency == null ? currencyId : Ctx.Text.Get(currency.NameKey));
            HoverTrigger hover = plate.gameObject.AddComponent<HoverTrigger>();
            hover.Entered = () => Tooltip.Show(_currencyNames[index]);
            hover.Exited = Tooltip.Hide;
        }

        private void Enter(int local)
        {
            _slots[local].SetHighlight(true);
            ShowTooltip(local);
        }

        private void Exit(int local)
        {
            _slots[local].SetHighlight(false);
            Tooltip.Hide();
        }

        private void SelectSection(int index)
        {
            _section = index;
            Tooltip.Hide();
            if (Ctx.State.Player != null)
            {
                Refresh(Ctx.State.Player);
            }
        }

        private static int Used(PlayerStateSnapshot state, BagSection section)
        {
            int used = 0;
            for (int i = section.Start; i < section.Start + section.Size && i < state.Bag.Length; i++)
            {
                if (state.Bag[i].DefinitionId != null)
                {
                    used++;
                }
            }
            return used;
        }

        private bool TryGetSlot(int local, out ItemSlotSnapshot slot)
        {
            slot = default;
            PlayerStateSnapshot state = Ctx.State.Player;
            BagSection section = Ctx.Content.BagSections[_section];
            if (state == null || local >= section.Size)
            {
                return false;
            }
            slot = state.Bag[section.Start + local];
            return slot.DefinitionId != null;
        }

        private void BeginDrag(int local)
        {
            if (!TryGetSlot(local, out ItemSlotSnapshot slot))
            {
                return;
            }
            _dragFrom = slot.Index;
            Ctx.Drag.Begin(DragKind.Item, slot.DefinitionId, slot.Index);
            ItemDefinition item = Ctx.Content.Items[slot.DefinitionId];
            Tooltip.Show(Ctx.Text.Format(UiKeys.DragStack, TooltipText.ItemName(Ctx, item, slot.UpgradeLevel), slot.Count));
        }

        private void EndDrag()
        {
            _dragFrom = -1;
            Ctx.Drag.End();
            Tooltip.Hide();
        }

        /// <summary>Shift = half the stack, Ctrl = one, nothing = the whole stack (Count 0).</summary>
        private void Drop(int local)
        {
            PlayerStateSnapshot state = Ctx.State.Player;
            BagSection section = Ctx.Content.BagSections[_section];
            if (_dragFrom < 0 || state == null || local >= section.Size || Ctx.Commands == null)
            {
                return;
            }
            int to = section.Start + local;
            if (to == _dragFrom)
            {
                return;
            }
            int count = state.Bag[_dragFrom].Count;
            int part = Ctx.Modifiers.Current == SkillModifier.Shift ? count / 2 : Ctx.Modifiers.Current == SkillModifier.Ctrl ? 1 : 0;
            // A stack of one cannot be split: then the whole stack moves.
            Ctx.Commands.MoveBagItem(_dragFrom, to, part > 0 && part < count ? part : 0);
        }

        private void ShowTooltip(int local)
        {
            if (!TryGetSlot(local, out ItemSlotSnapshot slot))
            {
                return;
            }
            ItemDefinition item = Ctx.Content.Items[slot.DefinitionId];
            string hint = item.Has<EquipmentComponent>() ? UiKeys.ClickToEquip : item.Has<ConsumableComponent>() ? UiKeys.ClickToUse : null;
            Tooltip.Show(TooltipText.Item(Ctx, item, slot.Count, hint, slot.UpgradeLevel, slot.Sockets, slot.Affixes));
        }

        private void OnClick(int local, PointerEventData.InputButton button)
        {
            if (button != PointerEventData.InputButton.Left || !TryGetSlot(local, out ItemSlotSnapshot slot))
            {
                return;
            }
            ItemDefinition item = Ctx.Content.Items[slot.DefinitionId];
            if (item.Has<EquipmentComponent>())
            {
                Ctx.Commands?.Equip(slot.Index);
            }
            else if (item.Has<ConsumableComponent>())
            {
                Ctx.Commands?.UseConsumable(slot.Index);
            }
            Tooltip.Hide();
        }
    }
}
