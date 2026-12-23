using System.Collections.Generic;
using UnityEngine;

namespace BetterBepInEx
{
    /// <summary>
    /// What the Refined look draws differently from Classic, beyond the styles in Skin.Refined.cs.
    /// The rule for everything here: call the same controls in the same order as Classic (IMGUI tells
    /// them apart by order) and only change what is painted, so every feature works the same in both.
    /// </summary>
    internal sealed partial class MenuWindow
    {
        private static readonly GUIContent CloseBare = new GUIContent(string.Empty, "Close (F12)");
        private static readonly GUIContent UndoBare = new GUIContent(string.Empty);
        private static readonly GUIContent RedoBare = new GUIContent(string.Empty);
        private static readonly GUIContent UnbindBare = new GUIContent(string.Empty, "Unbind");
        private static readonly GUIContent RefinedSearchHint = new GUIContent("Search every setting");
        private static readonly GUIContent SearchShortcut = new GUIContent("Ctrl F");

        private bool Refined => _skin.Refined;

        /// <summary>The title bar's and sidebar's surfaces and the hairlines between them. Repaint only.</summary>
        private void DrawChrome(float titleHeight, float sidebarWidth, float statusHeight)
        {
            float width = UMath.Width(_rect);
            float height = UMath.Height(_rect);
            float line = _skin.Line;
            _skin.TitlePanel.Draw(new Rect(line, line, width - line * 2f, titleHeight - line), false, false, false, false);
            _skin.SidebarPanel.Draw(new Rect(line, titleHeight, sidebarWidth - line, height - titleHeight - line), false, false, false, false);
            _skin.Fill(new Rect(line, titleHeight - line, width - line * 2f, line), Skin.Hairline);
            _skin.Fill(new Rect(sidebarWidth, titleHeight, line, height - titleHeight - line), Skin.Hairline);
            _skin.Fill(new Rect(sidebarWidth + line, height - statusHeight - line, width - sidebarWidth - line * 2f, line), Skin.Hairline);
        }

        /// <summary>A square button showing an icon. Classic shows <paramref name="label"/>'s text instead.</summary>
        private bool GlyphButton(GUIContent label, GUIContent bare, Texture2D icon, GUIStyle style)
        {
            if (!Refined)
            {
                return GUILayout.Button(label, _skin.IconButton, NoOptions);
            }
            bool clicked = GUILayout.Button(bare, style, NoOptions);
            if (Event.current.type == EventType.Repaint)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                float size = _skin.IconSize;
                DrawIcon(icon, UMath.X(r) + (UMath.Width(r) - size) / 2f, r, Skin.SoftText, Skin.TextColor);
            }
            return clicked;
        }

        /// <summary>One of a page's buttons: an icon and its label. Classic draws the label in <paramref name="classic"/>.</summary>
        private bool ActionButton(GUIContent label, Texture2D icon, GUIStyle classic, GUIStyle refined, Color tint)
        {
            bool clicked = GUILayout.Button(label, Refined ? refined : classic, NoExpand);
            LabelIcon(icon, U(10), tint);
            return clicked;
        }

        /// <summary>Paints an icon inside the button just laid out, left of its label.</summary>
        private void LabelIcon(Texture2D icon, float inset, Color tint)
        {
            if (Refined && Event.current.type == EventType.Repaint)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                DrawIcon(icon, UMath.X(r) + inset, r, tint, UMath.Lerp(tint, UMath.ColorWhite, 0.35f));
            }
        }

        private void DrawIcon(Texture2D icon, float x, Rect control, Color color, Color hover)
        {
            float size = _skin.IconSize;
            Color c = GUI.enabled && UMath.Contains(control, Event.current.mousePosition) ? hover : color;
            if (!GUI.enabled)
            {
                c.a *= 0.4f;
            }
            // On whole pixels, or the texture is resampled and the strokes go soft.
            _skin.Fill(new Rect(UMath.Round(x), UMath.Round(UMath.Y(control) + (UMath.Height(control) - size) / 2f), size, size), c, icon);
        }

        /// <summary>The Ctrl F keycap at the right end of the empty main search box.</summary>
        private void DrawSearchShortcut(Rect field)
        {
            float w = _skin.SearchKey.CalcSize(SearchShortcut).x;
            float h = _skin.SearchKey.fixedHeight;
            _skin.SearchKey.Draw(new Rect(UMath.Round(UMath.XMax(field) - w - U(8)), UMath.Round(UMath.Y(field) + (UMath.Height(field) - h) / 2f), w, h),
                SearchShortcut, false, false, false, false);
        }

        // ------------------------------------------------------------------ sidebar

        /// <summary>Paints one line of the sidebar on Repaint; the control itself is the caller's.</summary>
        private void PaintSidebarLine(Rect r, GUIContent label, bool selected, int count, GUIStyle badgeStyle, bool dimmed, bool own, bool hover)
        {
            if (selected)
            {
                _skin.SidebarSelected.Draw(r, false, false, false, false);
                if (!Tarkov)
                {
                    float bar = UMath.Round(UMath.Height(r) * 0.5f);
                    _skin.Fill(new Rect(UMath.X(r), UMath.Round(UMath.Y(r) + (UMath.Height(r) - bar) / 2f), U(3), bar), Skin.Accent);
                }
            }
            else if (hover)
            {
                _skin.SidebarItem.Draw(r, true, false, false, false);
            }

            float left = 0f;
            Texture2D icon = badgeStyle == _skin.Badge ? _skin.ChangedIcon : badgeStyle == _skin.BadgeDanger ? _skin.KeyIcon : null;
            if (icon != null)
            {
                DrawIcon(icon, UMath.X(r) + _skin.NavInset, r, selected ? Skin.Accent : Skin.MutedColor, selected ? Skin.Accent : Skin.SoftText);
                left = _skin.IconSize + U(8);
            }

            float right = 0f;
            if (count > 0 && badgeStyle != null)
            {
                GUIContent badge = CountLabel(count);
                Vector2 size = badgeStyle.CalcSize(badge);
                right = size.x + U(8);
                badgeStyle.Draw(new Rect(UMath.XMax(r) - right, UMath.Round(UMath.Y(r) + (UMath.Height(r) - size.y) / 2f), size.x, size.y), badge, false, false, false, false);
            }

            GUIStyle text = own && !(Tarkov && selected) ? _skin.SidebarTextOwn : selected ? _skin.SidebarTextActive : dimmed ? _skin.SidebarTextHidden : _skin.SidebarText;
            float room = UMath.Width(r) - left - right;
            text.Draw(new Rect(UMath.X(r) + left, UMath.Y(r), room, UMath.Height(r)), Shortened(label, text, room), hover, false, false, false);
        }

        // By reference: GUIContent is an IL2CPP object here, and hashing one is a native call.
        private readonly Dictionary<object, GUIContent> _shortened = new Dictionary<object, GUIContent>(ReferenceEqualityComparer.Instance);
        private float _shortenedRoom;

        /// <summary>
        /// A name too long for its line, cut with "..." instead of through a letter. Kept until the
        /// skin or the sidebar's width changes; the badge's width is left out of the key, so a name
        /// is measured again when the room it has got smaller.
        /// </summary>
        private GUIContent Shortened(GUIContent label, GUIStyle style, float room)
        {
            float line = UMath.Width(_rect);
            if (line != _shortenedRoom)
            {
                _shortenedRoom = line;
                _shortened.Clear();
            }
            if (_shortened.TryGetValue(label, out GUIContent known) && style.CalcSize(known).x <= room)
            {
                return known;
            }
            GUIContent fitted = label;
            string text = label.text;
            for (int n = text.Length - 1; n > 3 && style.CalcSize(fitted).x > room; n--)
            {
                fitted = new GUIContent(text.Substring(0, n).TrimEnd() + "...");
            }
            _shortened[label] = fitted;
            return fitted;
        }

        // ------------------------------------------------------------------ page

        /// <summary>Ends a line above the list where the rows end, clear of the scrollbar, so their right edges line up.</summary>
        private void EndAtRows()
        {
            if (Refined)
            {
                // What DrawWindow leaves between the rows and the edge of the page.
                GUILayout.Space(U(16) + U(12) - U(10));
            }
        }

        /// <summary>The line under the tabs, and the accent under the chosen one. Drawn just below the row of tabs.</summary>
        private void DrawTabLine(Rect bar)
        {
            _skin.Fill(new Rect(UMath.X(bar), UMath.YMax(bar) + U(5), _rowWidth, _skin.Line), Skin.Hairline);
        }

        private void DrawTabMark(Rect tab)
        {
            float h = UMath.Max(2f, U(2));
            _skin.Fill(new Rect(UMath.X(tab), UMath.YMax(tab) + _skin.FilterChip.margin.bottom + U(5) + _skin.Line - h, UMath.Width(tab), h), Skin.Accent);
        }

        /// <summary>A rule from the end of a heading to the end of the rows.</summary>
        private void DrawHeadingRule(Block b, Rect r)
        {
            if (b.Style == _skin.HiddenNote)
            {
                return;
            }
            if (Tarkov)
            {
                _skin.Fill(new Rect(UMath.X(r), UMath.YMax(r) - _skin.Line, _rowWidth, _skin.Line), Skin.SectionLine);
                return;
            }
            RectOffset pad = b.Style.padding;
            float x = UMath.X(r) + b.Style.CalcSize(b.Header).x;
            float y = UMath.Round(UMath.Y(r) + pad.top + (UMath.Height(r) - pad.top - pad.bottom) / 2f);
            if (x < UMath.X(r) + _rowWidth)
            {
                _skin.Fill(new Rect(x, y, UMath.X(r) + _rowWidth - x, _skin.Line), Skin.Hairline);
            }
        }

        private void DrawRefinedStatus()
        {
            GUILayout.Label(CountedLabel(string.Empty, _model.Pages.Count, 60, " mods"), _skin.Status, NoExpand);
            GUILayout.Label(CountedLabel(string.Empty, _model.AllRows.Count, 61, " settings"), _skin.Status, NoExpand);
            GUILayout.Label(CountedLabel(string.Empty, _model.ChangedCount, 62, " changed"), _skin.Status, NoExpand);
            // Clear of the resize grip.
            GUILayout.Space(U(8));
        }
    }
}
