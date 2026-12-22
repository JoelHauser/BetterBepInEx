using System;
using System.Collections.Generic;
using UnityEngine;

namespace BetterBepInEx
{
    /// <summary>How the menu is drawn. The descriptions are what the settings dropdown shows.</summary>
    public enum MenuStyle
    {
        [System.ComponentModel.Description("Classic")]
        Classic,

        [System.ComponentModel.Description("Refined (preview)")]
        Refined,

        [System.ComponentModel.Description("Tarkov (preview)")]
        Tarkov,
    }

    /// <summary>
    /// The Refined look. <see cref="Build"/> makes the Classic skin first and this restyles it, so
    /// Classic is untouched and every style Refined says nothing about still has a value. Works on
    /// top of whichever theme, accent, header colour, text size and font the player chose.
    /// </summary>
    internal sealed partial class Skin
    {
        public static Color SidebarBg, TitleTop, TitleBottom, Hairline;

        /// <summary>Either new look: Tarkov shares Refined's icons and painting, with styles and a layout of its own.</summary>
        public bool Refined => Options.Style != MenuStyle.Classic;

        /// <summary>The font of titles and headings; the body font unless Refined pairs the two.</summary>
        public Font HeadFont { get; private set; }

        // Sizes the drawing code asks the skin for, because the two looks differ in them.
        public float SwitchW, SwitchH, HeadSwitchW, HeadSwitchH, TrackH;

        public GUIStyle SidebarPanel, TitlePanel, Swatch, SearchKey;
        public GUIStyle HeadButton, HeadButtonOn, HeadButtonDanger, CloseButton;
        public Texture2D UndoIcon, RedoIcon, CloseIcon, StarIcon, StarOnIcon, LinkIcon, CameraIcon, ResetIcon, ChangedIcon, KeyIcon, ChevronIcon, CheckIcon;

        /// <summary>Hairlines stay one pixel at 1080p and 1440p and thicken with the text at 4K.</summary>
        public int Line => UMath.Max(1, UMath.RoundToInt(Scale * 0.8f));

        private void ClassicSizes()
        {
            SwitchW = U(46);
            SwitchH = U(26);
            HeadSwitchW = U(40);
            HeadSwitchH = U(24);
            TrackH = U(6);
        }

        private static Color Lift(Color c, float t) => UMath.Lerp(c, UMath.ColorWhite, t);

        private static Color Sink(Color c, float t) => UMath.Lerp(c, UMath.ColorBlack, t);

        /// <summary>After ApplyPalette: Dark gets a neutral graphite of its own; the other themes keep their colours.</summary>
        private static void RefinePalette(MenuTheme theme)
        {
            if (theme == MenuTheme.Dark)
            {
                Set(window: 0x1A1B1D, outline: 0x3A3C40, card: 0x212225, cardBorder: 0x2D2F33, divider: 0x2B2D30,
                    hover: 0x242528, selected: 0x2A2B2E, input: 0x131416, inputBorder: 0x34363A, inputHover: 0x4A4D52,
                    fieldHover: 0x17181A, search: 0x101113, button: 0x292A2E, buttonHover: 0x333539, buttonActive: 0x222326,
                    text: 0xEBE8E0, soft: 0xC3C2BD, muted: 0x969690, track: 0x34363A, keycap: 0x34363A, keycapEdge: 0x4A4D52,
                    keycapLip: 0x0D0E0F, tag: 0x2A2B2E, badge: 0x2A2B2E, scroll: 0x43454A, popup: 0x232427,
                    popupBorder: 0x43454A, tooltip: 0x0E0F10);
                AccentSoft = UMath.Lerp(CardBg, Accent, 0.16f);
            }
            SidebarBg = theme == MenuTheme.Black || theme == MenuTheme.HighContrast ? UMath.ColorBlack : Sink(WindowBg, 0.22f);
            TitleTop = theme == MenuTheme.HighContrast ? WindowBg : Lift(WindowBg, 0.045f);
            TitleBottom = WindowBg;
            Hairline = theme == MenuTheme.HighContrast ? CardBorder : UMath.Lerp(WindowBg, WindowOutline, 0.6f);
        }

        private void Refine()
        {
            bool compact = Options.Compact;
            SwitchW = U(40);
            SwitchH = U(22);
            HeadSwitchW = U(36);
            HeadSwitchH = U(20);
            TrackH = U(4);

            // ---------------------------------------------------------------- surfaces
            Window.normal.background = Shape(8, WindowBg, WindowBg, Lift(WindowOutline, 0.12f), WindowOutline);
            Border(Window, 8);
            TitlePanel = Panel(Shape(8, TitleTop, TitleBottom, UMath.ColorClear, UMath.ColorClear, Sides.None, true, false, 48), 8);
            SidebarPanel = Panel(LeftFoot(8, SidebarBg), 8);
            CardTop = RefinedCard(true, false);
            CardMid = RefinedCard(false, false);
            CardBottom = RefinedCard(false, true);
            CardSingle = RefinedCard(true, true);
            Set(RowHover, Rounded(HoverOverlay, 4, null), 4);
            Set(Card, Shape(6, CardBg, CardBg, CardBorder, CardBorder), 6);

            // ---------------------------------------------------------------- text
            Head(Title, 18, FontStyle.Bold);
            Head(PageTitle, 26, FontStyle.Bold);
            PageSubtitle.padding = Offset(U(2), U(2), U(1), 0);
            Head(SectionHeader, 12, FontStyle.Bold);
            SectionHeader.padding = Offset(U(2), U(12), compact ? U(14) : U(24), compact ? U(6) : U(10));
            Head(GroupHeader, 15, FontStyle.Bold);
            GroupHeader.padding = Offset(U(2), U(12), compact ? U(14) : U(24), compact ? U(6) : U(10));
            Head(GroupHeaderDanger, 15, FontStyle.Bold);
            GroupHeaderDanger.padding = GroupHeader.padding;
            Head(HiddenHeader, 12, FontStyle.Bold);
            HiddenHeader.padding = SectionHeader.padding;
            HiddenNote.padding = Offset(U(2), U(6), 0, U(10));
            // Segoe UI's lines are taller than Arial's: closer together, or fewer rows fit than in Classic.
            Label.padding = Offset(U(2), U(2), U(1), 0);
            Label.margin = Offset(U(2), U(2), U(2), 0);
            LabelHidden.padding = Label.padding;
            LabelHidden.margin = Label.margin;
            Description.padding = Offset(U(2), U(2), 0, U(1));
            Description.margin = Offset(U(2), U(2), U(1), U(1));

            // Counts read as quiet tinted labels; a solid pill on every line shouted.
            Badge.normal.background = Rounded(UMath.Lerp(SidebarBg, Accent, 0.2f), 5, null);
            Border(Badge, 5);
            Colour(Badge, Accent);
            BadgeDanger.normal.background = Rounded(DangerBg, 5, null);
            Border(BadgeDanger, 5);
            Colour(BadgeDanger, Danger);
            BadgeMuted.normal.background = null;
            BadgeMuted.fontStyle = FontStyle.Normal;
            BadgeMuted.padding = Offset(U(2), U(4), U(1), U(2));
            Colour(BadgeMuted, MutedColor);
            Set(Tag, Shape(3, TagBg, TagBg, CardBorder, CardBorder), 3);
            Set(TagHidden, Shape(3, DangerBg, DangerBg, UMath.Lerp(DangerBg, Danger, 0.35f), UMath.Lerp(DangerBg, Danger, 0.35f)), 3);

            // ---------------------------------------------------------------- sidebar
            Sidebar.padding = Offset(U(12), U(8), U(14), U(10));
            SidebarItem.hover.background = Rounded(UMath.Lerp(SidebarBg, Hover, 0.8f), 5, null);
            Border(SidebarItem, 5);
            Set(SidebarSelected, Rounded(UMath.Lerp(SidebarBg, Accent, 0.14f), 5, null), 5);
            SidebarText.padding = Offset(U(12), U(8), 0, 0);
            SidebarTextActive.padding = SidebarText.padding;
            SidebarTextHidden.padding = SidebarText.padding;
            SidebarTextOwn.padding = SidebarText.padding;
            Head(SidebarHeader, 11, FontStyle.Bold);
            SidebarHeader.padding = Offset(U(12), 0, U(18), U(6));
            Head(SidebarToggle, 11, FontStyle.Bold);
            SidebarToggle.padding = Offset(U(6), U(6), U(18), U(6));
            Head(SidebarHiddenToggle, 11, FontStyle.Bold);
            SidebarHiddenToggle.padding = Offset(U(12), U(6), U(2), U(8));

            // ---------------------------------------------------------------- buttons
            Texture2D raised = Raised(ButtonBg);
            Texture2D raisedHover = Raised(ButtonHover);
            Texture2D pressed = Shape(5, Sink(ButtonActive, 0.1f), ButtonActive, InputBorder, InputBorder);
            Buttons(Button, raised, raisedHover, pressed);
            Buttons(ButtonAccent, Raised(Accent), Raised(Lift(Accent, 0.12f)), Raised(Sink(Accent, 0.1f)));
            Buttons(ButtonDanger, Raised(Sink(Danger, 0.12f)), Raised(Danger), Raised(Sink(Danger, 0.2f)));
            Buttons(Ghost, null, Rounded(ButtonBg, 5, null), Rounded(ButtonActive, 5, null));
            Buttons(GhostOn, null, Rounded(ButtonBg, 5, null), Rounded(ButtonActive, 5, null));
            Buttons(GhostDanger, null, Rounded(DangerBg, 5, null), Rounded(DangerBg, 5, null));
            Buttons(IconButton, null, Rounded(ButtonBg, 5, null), Rounded(ButtonActive, 5, null));
            Buttons(HeaderToggle, null, Rounded(ButtonBg, 5, null), Rounded(ButtonActive, 5, null));
            HeaderToggle.padding = Offset(U(12), U(12) + HeadSwitchW + U(10), U(6), U(7));
            CloseButton = new GUIStyle(IconButton);
            CloseButton.hover.background = Rounded(Sink(Danger, 0.25f), 5, null);

            // The page's own actions: outlined, with an icon left of the label.
            HeadButton = new GUIStyle(Button) { fontSize = FontSize(12) };
            HeadButton.padding = Offset(U(31), U(12), U(6), U(7));
            HeadButton.margin = Offset(U(4), 0, U(5), U(2));
            Colour(HeadButton, SoftText);
            HeadButton.hover.textColor = TextColor;
            HeadButtonOn = new GUIStyle(HeadButton);
            Colour(HeadButtonOn, Accent);
            HeadButtonDanger = new GUIStyle(HeadButton);
            Colour(HeadButtonDanger, Danger);
            HeadButtonDanger.hover.background = Shape(5, DangerBg, DangerBg, Sink(Danger, 0.35f), Sink(Danger, 0.35f));
            ButtonDanger.fontSize = FontSize(12);
            ButtonDanger.margin = HeadButton.margin;

            LinkButton.fontSize = FontSize(11);
            LinkButton.padding = Offset(U(22), U(8), U(2), U(3));
            LinkButton.margin = Offset(U(6), 0, U(2), U(2));
            Set(LinkButton, Rounded(AccentSoft, 4, null), 4);
            LinkButton.hover.background = Rounded(UMath.Lerp(CardBg, Accent, 0.28f), 4, null);

            // ---------------------------------------------------------------- inputs: recessed, darker along the top edge
            Texture2D well = Shape(5, InputBg, InputBg, Sink(InputBorder, 0.25f), InputBorder);
            Texture2D wellHover = Shape(5, FieldHoverBg, FieldHoverBg, InputHoverBorder, InputHoverBorder);
            Texture2D wellFocus = Shape(5, InputBg, InputBg, Accent, Accent);
            Fields(TextField, well, wellHover, wellFocus);
            Fields(NumberField, well, wellHover, wellFocus);
            Fields(KeyField, well, wellHover, wellFocus);
            Fields(SearchField, well, wellHover, wellFocus);
            Fields(SidebarFilter, well, wellHover, wellFocus);
            Texture2D listening = Shape(5, UMath.Lerp(InputBg, Accent, 0.1f), UMath.Lerp(InputBg, Accent, 0.1f), Accent, Accent);
            Buttons(KeyFieldActive, listening, listening, listening);
            Buttons(Dropdown, raised, raisedHover, pressed);
            Dropdown.padding = Offset(U(12), U(30), U(6), U(7));
            Set(Keycap, Cap(), 4);
            Keycap.fontStyle = FontStyle.Normal;
            Keycap.padding = Offset(U(9), U(9), U(1), U(4));
            SearchKey = new GUIStyle(Keycap) { fontSize = FontSize(11), fixedHeight = T(20) };
            SearchKey.padding = Offset(U(7), U(7), 0, U(3));
            Colour(SearchKey, MutedColor);
            Swatch = Panel(Rounded(UMath.ColorWhite, 5, null), 5);

            // ---------------------------------------------------------------- toggles
            Set(Chip, Shape(5, ButtonBg, ButtonBg, InputBorder, InputBorder), 5);
            Chip.hover.background = Shape(5, ButtonHover, ButtonHover, InputHoverBorder, InputHoverBorder);
            Set(ChipOn, Shape(5, AccentSoft, AccentSoft, Accent, Accent), 5);
            ChipOn.hover.background = ChipOn.normal.background;
            // The filters are tabs: plain text, with the menu underlining the chosen one.
            foreach (GUIStyle tab in new[] { FilterChip, FilterChipOn })
            {
                tab.normal.background = null;
                tab.hover.background = null;
                tab.fontSize = FontSize(13);
                tab.padding = Offset(U(4), U(4), 0, 0);
                tab.margin = Offset(U(2), U(16), SidebarFilter.margin.top, SidebarFilter.margin.bottom);
                tab.fixedHeight = SidebarFilter.fixedHeight;
            }
            Colour(FilterChip, MutedColor);
            FilterChip.hover.textColor = TextColor;
            Colour(FilterChipOn, TextColor);
            Set(TrackOn, Rounded(Accent, 10, null), 10);
            Set(TrackOff, Rounded(InputBg, 10, InputHoverBorder), 10);

            // ---------------------------------------------------------------- popups, sliders
            Set(Popup, Shape(6, PopupBg, PopupBg, Lift(PopupBorder, 0.1f), PopupBorder), 6);
            PopupItem.hover.background = Rounded(UMath.Lerp(PopupBg, UMath.ColorWhite, 0.07f), 4, null);
            Border(PopupItem, 4);
            PopupItem.padding = Offset(U(10), U(30), U(6), U(7));
            PopupItemActive.hover.background = PopupItem.hover.background;
            Border(PopupItemActive, 4);
            PopupItemActive.padding = PopupItem.padding;
            Set(Tooltip, Shape(5, TooltipBg, TooltipBg, PopupBorder, PopupBorder), 5);
            SliderTrack.normal.background = Rounded(UMath.Lerp(TrackOffColor, ScrollThumb, 0.5f), 2, null);
            Border(SliderTrack, 2);
            SliderFill.normal.background = Rounded(Accent, 2, null);
            Border(SliderFill, 2);
            SliderThumb.normal.background = Thumb(Accent);
            SliderThumb.hover.background = Thumb(Lift(Accent, 0.25f));
            SliderThumb.active.background = Thumb(Lift(Accent, 0.45f));
            Status.fontSize = FontSize(11);
            Status.padding = Offset(U(24), 0, U(4), U(4));

            DrawIcons();
        }

        // -------------------------------------------------------------------- style helpers

        private void Head(GUIStyle s, int size, FontStyle weight)
        {
            s.font = HeadFont;
            s.fontSize = FontSize(size);
            s.fontStyle = weight;
        }

        private static void Colour(GUIStyle s, Color c)
        {
            s.normal.textColor = c;
            s.hover.textColor = c;
            s.active.textColor = c;
            s.focused.textColor = c;
        }

        private void Border(GUIStyle s, int radius)
        {
            int b = R(radius) + 1;
            s.border = new RectOffset(b, b, b, b);
        }

        private void Set(GUIStyle s, Texture2D background, int radius)
        {
            s.normal.background = background;
            Border(s, radius);
        }

        private GUIStyle Panel(Texture2D background, int radius)
        {
            GUIStyle s = new GUIStyle();
            Set(s, background, radius);
            return s;
        }

        private void Buttons(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D active)
        {
            s.normal.background = normal;
            s.hover.background = hover;
            s.active.background = active;
            Border(s, 5);
        }

        private void Fields(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D focused)
        {
            s.normal.background = normal;
            s.hover.background = hover;
            s.focused.background = focused;
            Border(s, 5);
        }

        /// <summary>A button lit from above: a touch lighter at the top, with a bright top edge.</summary>
        private Texture2D Raised(Color c) => Shape(5, Lift(c, 0.035f), Sink(c, 0.08f), Lift(c, 0.16f), Lift(c, 0.07f), Sides.All, true, true, 28);

        private GUIStyle RefinedCard(bool top, bool bottom)
        {
            Sides sides = Sides.Left | Sides.Right | (top ? Sides.Top : Sides.None) | (bottom ? Sides.Bottom : Sides.None);
            GUIStyle s = Panel(Shape(6, CardBg, CardBg, top ? Lift(CardBorder, 0.06f) : CardBorder, CardBorder, sides, top, bottom), 6);
            s.padding = Options.Compact ? Offset(U(18), U(16), U(6), U(6)) : Offset(U(20), U(18), U(10), U(10));
            return s;
        }

        // -------------------------------------------------------------------- textures

        [Flags]
        private enum Sides
        {
            None = 0,
            Left = 1,
            Right = 2,
            Top = 4,
            Bottom = 8,
            All = 15,
        }

        /// <summary>
        /// A rounded rectangle with a top-to-bottom gradient in its fill and its outline, outlined on
        /// the sides asked for, its top and bottom corners rounded or square. Nine-sliced with a
        /// border of radius + 1. <paramref name="height"/> (unscaled) makes a taller texture, so a
        /// gradient covers the whole control rather than only its corners.
        /// </summary>
        private Texture2D Shape(int radius, Color top, Color bottom, Color lineTop, Color lineBottom,
            Sides sides = Sides.All, bool roundTop = true, bool roundBottom = true, int height = 0)
        {
            int r = R(radius);
            int w = r * 2 + 4;
            int h = UMath.Max(w, height > 0 ? R(height) : 0);
            float line = Line;
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                // Texture rows run bottom-up.
                float up = y + 0.5f;
                float down = h - up;
                float t = down / h;
                Color fill = UMath.Lerp(top, bottom, t);
                Color edge = UMath.Lerp(lineTop, lineBottom, t);
                for (int x = 0; x < w; x++)
                {
                    float left = x + 0.5f;
                    float right = w - left;
                    float side = UMath.Min(left, right);
                    float end = UMath.Min(up, down);
                    bool rounded = down < up ? roundTop : roundBottom;
                    float coverage = 1f;
                    float depth = 10000f;
                    if (rounded && side < r && end < r)
                    {
                        float dx = r - side;
                        float dy = r - end;
                        float d = r - UMath.Sqrt(dx * dx + dy * dy);
                        coverage = UMath.Clamp01(d + 0.5f);
                        depth = sides == Sides.None ? depth : d;
                    }
                    else
                    {
                        if ((sides & Sides.Left) != 0) depth = UMath.Min(depth, left);
                        if ((sides & Sides.Right) != 0) depth = UMath.Min(depth, right);
                        if ((sides & Sides.Top) != 0) depth = UMath.Min(depth, down);
                        if ((sides & Sides.Bottom) != 0) depth = UMath.Min(depth, up);
                    }
                    Color c = UMath.Lerp(edge, fill, UMath.Clamp01(depth - line + 0.5f));
                    c.a *= coverage;
                    pixels[y * w + x] = c;
                }
            }
            return Paint(w, h, pixels);
        }

        /// <summary>The sidebar's surface: only its bottom-left corner is round, to sit in the window's.</summary>
        private Texture2D LeftFoot(int radius, Color fill)
        {
            int r = R(radius);
            int size = r * 2 + 4;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = fill;
                    float dx = r - (x + 0.5f);
                    float dy = r - (y + 0.5f);
                    if (dx > 0f && dy > 0f)
                    {
                        c.a *= UMath.Clamp01(r - UMath.Sqrt(dx * dx + dy * dy) + 0.5f);
                    }
                    pixels[y * size + x] = c;
                }
            }
            return Paint(size, size, pixels);
        }

        /// <summary>A keycap: a lit face over a darker skirt.</summary>
        private Texture2D Cap()
        {
            int r = R(4);
            int w = r * 2 + 4;
            int h = UMath.Max(w, R(24));
            int skirt = UMath.Max(2, R(2));
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                Color face = UMath.Lerp(Lift(KeycapBg, 0.06f), KeycapBg, 1f - (y + 0.5f) / h);
                for (int x = 0; x < w; x++)
                {
                    float outer = r - CornerDistance(x + 0.5f, y + 0.5f, w, h, r, 0);
                    float inner = r - CornerDistance(x + 0.5f, y + 0.5f, w, h, r, skirt);
                    Color c = UMath.Lerp(KeycapEdge, face, UMath.Clamp01(inner - Line + 0.5f));
                    c = UMath.Lerp(KeycapLip, c, UMath.Clamp01(inner + 0.5f));
                    c.a = UMath.Clamp01(outer + 0.5f);
                    pixels[y * w + x] = c;
                }
            }
            return Paint(w, h, pixels);
        }

        private static float CornerDistance(float x, float y, int w, int h, int radius, int foot)
        {
            float dx = x - UMath.Clamp(x, radius, w - radius);
            float dy = y - UMath.Clamp(y, radius + foot, h - radius);
            return UMath.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>A slider's thumb: a disc with a ring of the card's colour round it, so it stands clear of the track.</summary>
        private Texture2D Thumb(Color fill)
        {
            int size = R(16);
            float mid = size / 2f;
            float ring = 2f * Scale;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - mid;
                    float dy = y + 0.5f - mid;
                    float d = mid - UMath.Sqrt(dx * dx + dy * dy);
                    Color c = UMath.Lerp(CardBg, fill, UMath.Clamp01(d - ring + 0.5f));
                    c.a = UMath.Clamp01(d + 0.5f);
                    pixels[y * size + x] = c;
                }
            }
            return Paint(size, size, pixels);
        }

        private Texture2D Paint(int w, int h, Color[] pixels)
        {
            Texture2D t = NewTexture(w, h);
            t.SetPixels(pixels);
            t.Apply();
            return t;
        }

        // -------------------------------------------------------------------- icons

        /// <summary>The size icons are drawn at; their textures are made at exactly this many pixels.</summary>
        public float IconSize => R(16);

        // Lines on a 24 by 24 grid, y down, as flat x, y lists.
        private void DrawIcons()
        {
            float[] undoBend = Path(new float[] { 5, 9 }, Arc(14, 14, 5, -90, 90), new float[] { 9, 19 });
            float[] redoBend = Path(new float[] { 19, 9 }, Arc(10, 14, 5, 270, 90), new float[] { 15, 19 });
            UndoIcon = Icon(null, undoBend, new float[] { 9, 5, 5, 9, 9, 13 });
            RedoIcon = Icon(null, redoBend, new float[] { 15, 5, 19, 9, 15, 13 });
            CloseIcon = Icon(null, new float[] { 6, 6, 18, 18 }, new float[] { 18, 6, 6, 18 });
            float[] star = new float[22];
            for (int i = 0; i <= 10; i++)
            {
                float a = (i * 36f - 90f) * 3.14159274f / 180f;
                float d = i % 2 == 0 ? 9f : 4f;
                star[i * 2] = 12f + UMath.Cos(a) * d;
                star[i * 2 + 1] = 12.6f + UMath.Sin(a) * d;
            }
            StarIcon = Icon(null, star);
            StarOnIcon = Icon(star, star);
            LinkIcon = Icon(null, new float[] { 11, 5, 5, 5, 5, 19, 19, 19, 19, 13 }, new float[] { 14, 4, 20, 4, 20, 10 }, new float[] { 20, 4, 11, 13 });
            CameraIcon = Icon(null, new float[] { 3, 8, 7.5f, 8, 9, 5, 15, 5, 16.5f, 8, 21, 8, 21, 19, 3, 19, 3, 8 }, Arc(12, 13, 3.4f, 0, 360));
            ResetIcon = Icon(null, Arc(12, 12.5f, 7, -140, 150), new float[] { 5.5f, 3.5f, 6.3f, 8.3f, 11.2f, 7.6f });
            ChangedIcon = Icon(null, new float[] { 4, 8, 12, 8 }, Arc(15, 8, 2.6f, 0, 360), new float[] { 18, 8, 20, 8 },
                new float[] { 4, 16, 6, 16 }, Arc(9, 16, 2.6f, 0, 360), new float[] { 12, 16, 20, 16 });
            KeyIcon = Icon(null, new float[] { 3, 6.5f, 21, 6.5f, 21, 17.5f, 3, 17.5f, 3, 6.5f }, new float[] { 7, 10.3f, 7.1f, 10.3f },
                new float[] { 12, 10.3f, 12.1f, 10.3f }, new float[] { 17, 10.3f, 17.1f, 10.3f }, new float[] { 8.5f, 14, 15.5f, 14 });
            ChevronIcon = Icon(null, new float[] { 7, 10, 12, 15, 17, 10 });
            CheckIcon = Icon(null, new float[] { 5, 12.5f, 10, 17.5f, 19, 7 });
        }

        private static float[] Arc(float cx, float cy, float r, float from, float to)
        {
            const int steps = 20;
            float[] p = new float[(steps + 1) * 2];
            for (int i = 0; i <= steps; i++)
            {
                float a = (from + (to - from) * i / steps) * 3.14159274f / 180f;
                p[i * 2] = cx + UMath.Cos(a) * r;
                p[i * 2 + 1] = cy + UMath.Sin(a) * r;
            }
            return p;
        }

        private static float[] Path(params float[][] parts)
        {
            List<float> all = new List<float>();
            foreach (float[] part in parts)
            {
                all.AddRange(part);
            }
            return all.ToArray();
        }

        /// <summary>Strokes the lines (and fills the outline given first, if any) in white, tinted when drawn.</summary>
        private Texture2D Icon(float[] filled, params float[][] lines)
        {
            int size = R(16);
            float grid = 24f / size;
            // Half the stroke, in pixels: never thinner than a crisp hairline.
            float half = UMath.Max(0.62f, 0.72f * Scale);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) * grid;
                    float py = 24f - (y + 0.5f) * grid;
                    float nearest = 1000f;
                    foreach (float[] line in lines)
                    {
                        for (int i = 0; i + 3 < line.Length; i += 2)
                        {
                            nearest = UMath.Min(nearest, SegmentDistance(px, py, line[i], line[i + 1], line[i + 2], line[i + 3]));
                        }
                    }
                    float a = UMath.Clamp01(half - nearest / grid + 0.5f);
                    if (filled != null && Inside(filled, px, py))
                    {
                        a = 1f;
                    }
                    pixels[y * size + x] = new Color { r = 1f, g = 1f, b = 1f, a = a };
                }
            }
            return Paint(size, size, pixels);
        }

        private static float SegmentDistance(float x, float y, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax;
            float aby = by - ay;
            float length = abx * abx + aby * aby;
            float k = length <= 0f ? 0f : UMath.Clamp01(((x - ax) * abx + (y - ay) * aby) / length);
            float dx = x - ax - abx * k;
            float dy = y - ay - aby * k;
            return UMath.Sqrt(dx * dx + dy * dy);
        }

        private static bool Inside(float[] p, float x, float y)
        {
            bool inside = false;
            int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float yi = p[i * 2 + 1];
                float yj = p[j * 2 + 1];
                if (yi > y != yj > y && x < (p[j * 2] - p[i * 2]) * (y - yi) / (yj - yi) + p[i * 2])
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>Draws a style's background tinted: rounded colour swatches.</summary>
        public void Tint(GUIStyle s, Rect r, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color { r = color.r, g = color.g, b = color.b, a = color.a * old.a };
            s.Draw(r, false, false, false, false);
            GUI.color = old;
        }
    }
}
