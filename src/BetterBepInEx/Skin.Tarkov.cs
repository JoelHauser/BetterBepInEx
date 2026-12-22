using UnityEngine;

namespace BetterBepInEx
{
    /// <summary>
    /// The Tarkov look, made to sit beside EFT's own menus: charcoal, bone text, hairlines, and
    /// whatever is selected turned bone with dark lettering. Laid over the Refined styles, so
    /// anything not named here still has one. Its layout is MenuWindow.Tarkov.cs.
    /// </summary>
    internal sealed partial class Skin
    {
        /// <summary>EFT's bone. Left at this, the highlight is the theme's own light grey.</summary>
        public static readonly Color DefaultHighlight = new Color { r = 0.788f, g = 0.776f, b = 0.706f, a = 1f };

        public static Color Bone, BoneText, DangerInk, RowSelected, PanelBg, CellLine, SectionLine;

        public bool Tarkov => Options.Style == MenuStyle.Tarkov;

        /// <summary>The height every control in a row takes, so names and controls share a centre line.</summary>
        public float ControlH;

        /// <summary>How far the sidebar's names sit from its edge.</summary>
        public float NavInset;

        /// <summary>The mods filter box; the mod page's own search box is <see cref="SidebarFilter"/>.</summary>
        public GUIStyle NavFilter;

        public GUIStyle TabText, TabTextOn, TabCount, TabCountOn, TabCountDanger, TarkovRow, RowName, RowNameHidden, RowNameDanger, RowNote;
        public GUIStyle SegmentText, SegmentTextOn, Cell;
        public GUIStyle PanelTitle, PanelText, PanelDanger, PanelKey, PanelValue, PanelValueChanged, PanelButton, PanelButtonOn, PanelButtonDanger, PanelButtonArmed;

        private static void TarkovPalette(MenuTheme theme, Color header, Color highlight)
        {
            if (theme == MenuTheme.Dark)
            {
                Set(window: 0x0F100F, outline: 0x4A4B43, card: 0x0F100F, cardBorder: 0x2C2D28, divider: 0x23241F,
                    hover: 0x1C1D1A, selected: 0x3B3C34, input: 0x0F100F, inputBorder: 0x3D3E37, inputHover: 0x77766B,
                    fieldHover: 0x1C1D1A, search: 0x171816, button: 0x1C1D1A, buttonHover: 0x2A2B26, buttonActive: 0x3B3C34,
                    text: 0xF1EEDC, soft: 0xC9C6B4, muted: 0x8F8D80, track: 0x3D3E37, keycap: 0x171816, keycapEdge: 0x66655A,
                    keycapLip: 0x66655A, tag: 0x23241F, badge: 0x23241F, scroll: 0x45463E, popup: 0x171816,
                    popupBorder: 0x55564C, tooltip: 0x171816);
                Danger = Hex(0xDB6A58);
                DangerBg = Hex(0x33201B);
            }
            bool contrast = theme == MenuTheme.HighContrast;
            DangerInk = Hex(0x140B09);
            Bone = SoftText;
            BoneText = Sink(WindowBg, 0.2f);
            if (!Near(highlight, DefaultHighlight))
            {
                Bone = new Color { r = highlight.r, g = highlight.g, b = highlight.b, a = 1f };
                float luminance = 0.299f * Bone.r + 0.587f * Bone.g + 0.114f * Bone.b;
                BoneText = luminance > 0.5f ? Hex(0x11120F) : UMath.ColorWhite;
                Selected = UMath.Lerp(WindowBg, Bone, 0.3f);
            }
            SidebarBg = WindowBg;
            PanelBg = contrast ? WindowBg : Lift(WindowBg, 0.028f);
            RowSelected = contrast ? Hex(0x2C2C2C) : Lift(WindowBg, 0.085f);
            CellLine = contrast ? CardBorder : UMath.Lerp(WindowBg, WindowOutline, 0.55f);
            SectionLine = WindowOutline;
            Hairline = CellLine;
            AccentSoft = UMath.Lerp(WindowBg, Accent, 0.18f);
            // The default header colour is a lavender picked for Classic. Here headings are plain
            // unless the player chose a colour of their own.
            if (Near(header, new Color { r = 0.663f, g = 0.706f, b = 0.91f, a = 1f }))
            {
                HeaderColor = MutedColor;
            }
        }

        /// <summary>The same colour, as far as a value saved as hex can tell.</summary>
        private static bool Near(Color a, Color b) => UMath.Abs(a.r - b.r) < 0.01f && UMath.Abs(a.g - b.g) < 0.01f && UMath.Abs(a.b - b.b) < 0.01f;

        private void Tarkovise()
        {
            bool compact = Options.Compact;
            SwitchW = T(80);
            SwitchH = T(22);
            HeadSwitchW = U(15);
            HeadSwitchH = U(15);
            TrackH = UMath.Max(2f, U(2));
            NavInset = U(14);
            ControlH = compact ? T(24) : T(28);

            Texture2D hover = Block(ButtonHover);
            Texture2D pressed = Block(ButtonActive);

            // ---------------------------------------------------------------- surfaces
            Flat(Window, WindowBg, WindowOutline);
            foreach (GUIStyle card in new[] { CardTop, CardMid, CardBottom, CardSingle, Card })
            {
                Flat(card, WindowBg);
                card.padding = Offset(U(14), U(10), U(8), U(8));
            }
            Flat(Tooltip, TooltipBg, PopupBorder);

            // ---------------------------------------------------------------- top bar
            TabText = Plain(14, MutedColor);
            TabText.alignment = TextAnchor.MiddleLeft;
            TabText.hover.textColor = TextColor;
            TabTextOn = Plain(14, BoneText);
            TabTextOn.alignment = TextAnchor.MiddleLeft;
            TabCount = Plain(12, UMath.Lerp(MutedColor, WindowBg, 0.15f));
            TabCountOn = Plain(12, UMath.Lerp(BoneText, Bone, 0.25f));
            TabCountDanger = Plain(12, Danger);
            Cell = new GUIStyle();
            Squares(Cell, null, Block(ButtonHover), pressed);
            SearchField.normal.background = null;
            SearchField.hover.background = null;
            SearchField.focused.background = null;
            SearchField.fixedHeight = 0f;
            SearchField.padding = Offset(U(40), U(36), 0, 0);
            Flat(SearchKey, KeycapBg, InputBorder);
            SearchKey.padding = Offset(U(7), U(7), 0, U(1));

            // ---------------------------------------------------------------- mods list
            Sidebar.padding = Offset(Line, 0, 0, U(2));
            NavFilter = new GUIStyle(SearchField) { fixedHeight = T(38), fontSize = FontSize(13), margin = Offset(0) };
            NavFilter.padding = Offset(NavInset + U(24), U(32), 0, 0);
            SidebarItem.fixedHeight = compact ? T(26) : T(31);
            SidebarItem.margin = Offset(0);
            SidebarItem.hover.background = Block(Hover);
            Border1(SidebarItem);
            SidebarSelected.normal.background = Fade(Selected, UMath.Lerp(WindowBg, Selected, 0.35f));
            SidebarSelected.border = new RectOffset(0, 0, 0, 0);
            foreach (GUIStyle s in new[] { SidebarText, SidebarTextActive, SidebarTextHidden, SidebarTextOwn })
            {
                s.padding = Offset(NavInset, U(8), 0, 0);
                s.fontSize = FontSize(14);
                s.fontStyle = FontStyle.Normal;
            }
            SidebarText.normal.textColor = UMath.Lerp(MutedColor, SoftText, 0.5f);
            // This menu's own entry is not singled out: the selected line has to be the one that stands out.
            SidebarTextOwn.normal.textColor = UMath.Lerp(MutedColor, SoftText, 0.5f);
            SidebarTextOwn.hover.textColor = TextColor;
            foreach (GUIStyle s in new[] { SidebarHeader, SidebarToggle, SidebarHiddenToggle })
            {
                s.fontSize = FontSize(11);
                s.fontStyle = FontStyle.Normal;
            }
            Colour(SidebarHeader, MutedColor);
            SidebarHeader.padding = Offset(NavInset - U(2), 0, U(14), U(6));
            Colour(SidebarToggle, SoftText);
            SidebarToggle.padding = Offset(U(6), U(8), U(14), U(6));
            Colour(SidebarHiddenToggle, SoftText);
            SidebarHiddenToggle.padding = Offset(NavInset - U(2), U(6), U(2), U(8));
            BadgeMuted.fontSize = FontSize(12);

            // ---------------------------------------------------------------- page
            PageTitle.fontSize = FontSize(27);
            PageTitle.fontStyle = FontStyle.Normal;
            foreach (GUIStyle tab in new[] { FilterChip, FilterChipOn })
            {
                tab.fontSize = FontSize(14);
                tab.padding = Offset(0);
                tab.margin = Offset(U(2), U(18), U(2), U(2));
            }
            foreach (GUIStyle s in new[] { SectionHeader, HiddenHeader })
            {
                s.fontSize = FontSize(12);
                s.fontStyle = FontStyle.Normal;
                s.padding = Offset(U(2), 0, compact ? U(12) : U(20), U(8));
            }
            foreach (GUIStyle s in new[] { GroupHeader, GroupHeaderDanger })
            {
                s.fontSize = FontSize(16);
                s.fontStyle = FontStyle.Normal;
                s.padding = Offset(U(2), 0, compact ? U(12) : U(20), U(8));
            }
            GroupHeader.normal.textColor = SoftText;
            GroupHeader.hover.textColor = TextColor;
            HiddenNote.padding = Offset(U(2), U(6), U(8), U(8));

            // ---------------------------------------------------------------- rows
            TarkovRow = new GUIStyle { padding = Offset(U(14), U(10), compact ? U(3) : U(6), compact ? U(3) : U(6)) };
            RowName = Plain(14, SoftText);
            RowName.wordWrap = true;
            RowName.alignment = TextAnchor.MiddleLeft;
            // Padding that makes one line of it exactly as tall as the controls beside it.
            float room = UMath.Max(0f, ControlH - RowName.CalcHeight(SampleText, 1000f));
            RowName.padding = Offset(0, U(8), UMath.Floor(room / 2f), UMath.Ceil(room / 2f));
            RowNameHidden = new GUIStyle(RowName);
            RowNameHidden.normal.textColor = MutedColor;
            RowNameDanger = new GUIStyle(RowName);
            RowNameDanger.normal.textColor = Danger;
            RowNote = Plain(12, MutedColor);
            RowNote.fixedHeight = ControlH;
            RowNote.padding = Offset(U(4), U(8), 0, 0);
            RowNote.alignment = TextAnchor.MiddleRight;
            Description.margin = Offset(0);
            Description.padding = Offset(0, U(8), 0, U(4));
            DangerText.margin = Offset(0);
            DangerText.padding = Offset(0, U(8), 0, U(4));

            // Off and On side by side, the current one filled.
            SegmentText = Plain(12, MutedColor);
            SegmentText.alignment = TextAnchor.MiddleCenter;
            SegmentTextOn = Plain(12, BoneText);
            SegmentTextOn.alignment = TextAnchor.MiddleCenter;
            Flat(TrackOff, WindowBg, InputBorder);
            Flat(TrackOn, Bone);
            Slider.fixedHeight = ControlH;
            Slider.margin = Offset(0, U(6), 0, 0);
            float inset = UMath.Floor((ControlH - U(16)) / 2f);
            Slider.padding = Offset(0, 0, inset, inset);
            Flat(SliderTrack, TrackOffColor);
            Flat(SliderFill, Bone);
            SliderThumb.fixedWidth = U(6);
            SliderThumb.normal.background = Block(TextColor);
            SliderThumb.hover.background = Block(UMath.ColorWhite);
            SliderThumb.active.background = Block(Accent);
            Border1(SliderThumb);

            // Fields are plain text over a faint line until pointed at, then a box.
            Texture2D line = Underline(InputBorder);
            Texture2D box = Block(FieldHoverBg, InputHoverBorder);
            Texture2D focus = Block(FieldHoverBg, Bone);
            foreach (GUIStyle s in new[] { TextField, NumberField, SidebarFilter })
            {
                s.normal.background = line;
                s.hover.background = box;
                s.focused.background = focus;
                s.fontSize = FontSize(14);
                s.fixedHeight = ControlH;
                s.margin = Offset(0);
                s.padding = Offset(U(8), U(8), 0, 0);
                s.alignment = TextAnchor.MiddleRight;
                Border1(s);
            }
            SidebarFilter.alignment = TextAnchor.MiddleLeft;
            SidebarFilter.fixedHeight = T(30);
            SidebarFilter.margin = Offset(0, 0, U(2), U(2));
            SidebarFilter.padding = Offset(U(28), U(30), 0, 0);
            SidebarFilter.fontSize = FontSize(13);
            Squares(Dropdown, null, Block(ButtonHover), pressed);
            Colour(Dropdown, SoftText);
            Dropdown.hover.textColor = TextColor;
            Dropdown.fontSize = FontSize(14);
            Dropdown.fixedHeight = ControlH;
            Dropdown.margin = Offset(0);
            Dropdown.padding = Offset(U(8), U(26), 0, 0);
            Dropdown.alignment = TextAnchor.MiddleRight;
            Squares(KeyField, null, Block(ButtonHover), pressed);
            KeyField.fixedHeight = ControlH;
            KeyField.margin = Offset(0);
            Texture2D listening = Block(AccentSoft, Accent);
            Squares(KeyFieldActive, listening, listening, listening);
            KeyFieldActive.fixedHeight = ControlH;
            KeyFieldActive.margin = Offset(0);
            KeyHint.fontSize = FontSize(14);
            KeyHint.alignment = TextAnchor.MiddleRight;
            KeyHintActive.fontStyle = FontStyle.Normal;
            KeyHintActive.alignment = TextAnchor.MiddleRight;
            Flat(Keycap, KeycapBg, KeycapEdge);
            Keycap.fontSize = FontSize(13);
            Keycap.fixedHeight = T(22);
            Keycap.padding = Offset(U(8), U(8), 0, 0);
            Flat(Swatch, UMath.ColorWhite);
            Squares(Chip, Block(WindowBg, InputBorder), Block(FieldHoverBg, InputHoverBorder), pressed);
            Colour(Chip, MutedColor);
            Squares(ChipOn, Block(Bone), Block(Lift(Bone, 0.15f)), Block(Bone));
            Colour(ChipOn, BoneText);

            // ---------------------------------------------------------------- popups, buttons (the stock drawer uses these too)
            Flat(Popup, PopupBg, PopupBorder);
            Squares(PopupItem, null, hover, pressed);
            PopupItem.fontSize = FontSize(14);
            PopupItem.padding = Offset(U(10), U(10), U(6), U(6));
            Squares(PopupItemActive, Block(Bone), Block(Bone), Block(Bone));
            Colour(PopupItemActive, BoneText);
            PopupItemActive.fontStyle = FontStyle.Normal;
            PopupItemActive.fontSize = FontSize(14);
            PopupItemActive.padding = PopupItem.padding;
            Squares(Button, Block(WindowBg, InputBorder), Block(ButtonHover, InputHoverBorder), pressed);
            Squares(IconButton, null, hover, pressed);

            // ---------------------------------------------------------------- the panel
            PanelTitle = Plain(20, TextColor);
            PanelTitle.wordWrap = true;
            PanelText = Plain(14, UMath.Lerp(MutedColor, SoftText, 0.65f));
            PanelText.wordWrap = true;
            PanelText.margin = Offset(0, 0, U(10), 0);
            PanelDanger = Plain(13, Danger);
            PanelDanger.wordWrap = true;
            PanelDanger.margin = Offset(0, 0, U(10), 0);
            PanelDanger.hover.textColor = Lift(Danger, 0.35f);
            PanelKey = Plain(13, MutedColor);
            PanelKey.padding = Offset(0, U(12), U(8), U(8));
            PanelValue = Plain(13, SoftText);
            PanelValue.wordWrap = true;
            PanelValue.alignment = TextAnchor.MiddleRight;
            PanelValue.padding = Offset(0, 0, U(8), U(8));
            PanelValueChanged = new GUIStyle(PanelValue);
            Colour(PanelValueChanged, Accent);
            PanelButton = Plain(13, SoftText);
            Squares(PanelButton, Block(PanelBg, InputBorder), Block(ButtonHover, InputHoverBorder), pressed);
            PanelButton.hover.textColor = TextColor;
            PanelButton.clipping = TextClipping.Clip;
            PanelButton.fixedHeight = T(34);
            PanelButton.margin = Offset(0, 0, U(8), 0);
            PanelButton.padding = Offset(U(38), U(8), 0, 0);
            PanelButtonOn = new GUIStyle(PanelButton);
            Colour(PanelButtonOn, Accent);
            PanelButtonDanger = new GUIStyle(PanelButton);
            Colour(PanelButtonDanger, Danger);
            PanelButtonDanger.hover.background = Block(DangerBg, Danger);
            PanelButtonArmed = new GUIStyle(PanelButton);
            Squares(PanelButtonArmed, Block(Danger), Block(Lift(Danger, 0.12f)), Block(Danger));
            Colour(PanelButtonArmed, DangerInk);

            // The page's own buttons, back over the list when the window is too narrow for the panel.
            foreach (GUIStyle s in new[] { HeadButton, HeadButtonOn, HeadButtonDanger })
            {
                Squares(s, Block(WindowBg, InputBorder), Block(ButtonHover, InputHoverBorder), pressed);
            }
            Squares(ButtonDanger, Block(Danger), Block(Lift(Danger, 0.12f)), Block(Danger));
            Colour(ButtonDanger, DangerInk);
            ButtonDanger.fontStyle = FontStyle.Normal;
            Status.fontSize = FontSize(12);
            Status.padding = Offset(U(16), U(6), 0, 0);
            Status.alignment = TextAnchor.MiddleLeft;
            Status.fixedHeight = T(30) - Line;
            Status.margin = Offset(0);
        }

        /// <summary>Unpadded text in the body font.</summary>
        private GUIStyle Plain(int size, Color color)
        {
            GUIStyle s = TextStyle(size, color);
            s.padding = Offset(0);
            s.margin = Offset(0);
            return s;
        }

        private void Border1(GUIStyle s)
        {
            int b = Line + 1;
            s.border = new RectOffset(b, b, b, b);
        }

        private void Flat(GUIStyle s, Color fill) => Flat(s, fill, fill);

        private void Flat(GUIStyle s, Color fill, Color line)
        {
            s.normal.background = Block(fill, line);
            Border1(s);
        }

        private void Squares(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D active)
        {
            s.normal.background = normal;
            s.hover.background = hover;
            s.active.background = active;
            Border1(s);
        }

        private Texture2D Block(Color fill) => Block(fill, fill);

        /// <summary>A square-cornered box with a hairline outline.</summary>
        private Texture2D Block(Color fill, Color line)
        {
            int size = (Line + 1) * 2 + 2;
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % size;
                int y = i / size;
                pixels[i] = x < Line || y < Line || x >= size - Line || y >= size - Line ? line : fill;
            }
            return Paint(size, size, pixels);
        }

        /// <summary>Nothing but a hairline along the bottom.</summary>
        private Texture2D Underline(Color line)
        {
            int size = (Line + 1) * 2 + 2;
            Color none = line;
            none.a = 0f;
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = i / size < Line ? line : none;
            }
            return Paint(size, size, pixels);
        }

        /// <summary>One colour running into another, left to right.</summary>
        private Texture2D Fade(Color left, Color right)
        {
            Color[] pixels = new Color[64];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = UMath.Lerp(left, right, i / 63f);
            }
            return Paint(64, 1, pixels);
        }
    }
}
