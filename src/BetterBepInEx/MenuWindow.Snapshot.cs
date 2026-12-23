using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BetterBepInEx.Core;
using UnityEngine;

namespace BetterBepInEx
{
    // The game's interop assemblies have global-namespace types with these names; an alias
    // inside the namespace takes precedence over them.
    using Paths = BepInEx.Paths;

    /// <summary>
    /// The Screenshot button on a mod's page: a picture of every setting the page shows, with the
    /// changed ones marked, for sending to whoever asked for your config. It only reads settings.
    ///
    /// The picture is drawn with the menu's own skin into a render texture, never on screen, a
    /// screenful at a time, each read back and stitched together, all within one Repaint. The menu
    /// then draws as usual in the same event. Drawn on screen in place of the menu instead, even
    /// for a frame, the screen visibly flashes.
    /// </summary>
    internal sealed partial class MenuWindow
    {
        private static readonly GUIContent ScreenshotLabel = new GUIContent(MenuLang.T("Screenshot"),
            MenuLang.T("Save a picture of this mod's settings and copy it, ready to paste into Discord"));

        private static readonly object SnapshotPillKey = new object();

        /// <summary>Above this height the picture is split into several images, cut between rows.</summary>
        private const int SnapshotMaxPart = 8000;

        private enum SnapItemKind
        {
            Text,
            Row,
        }

        private struct SnapItem
        {
            public SnapItemKind Kind;
            public GUIContent Content;
            public GUIStyle Style;
            public Row Row;
            public GUIContent Default;
            public bool First;
            public bool Last;
            public float Y;
            public float H;
            public float NameH;
            public float ValueH;
            public int Part;
        }

        private sealed class Snapshot
        {
            public Page Page;
            public readonly List<SnapItem> Items = new List<SnapItem>();
            public readonly List<Vector2> Parts = new List<Vector2>();
            public int Width;
            public float Pad;
            public float ValueWidth;
            public GUIStyle ValueStyle;
            public GUIStyle NumberStyle;

            // The screenful being drawn.
            public int Part;
            public int TileTop;
            public int TileHeight;
        }

        /// <summary>The page whose picture the next Repaint takes.</summary>
        private Page _snapshotPage;

        private bool CanSnapshot(Page page)
        {
            if (_snapshotPage != null)
            {
                return false;
            }
            foreach (Row row in page.Rows)
            {
                if (SnapshotShows(row))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The rows the mod's page lists with no filter or search: hidden and advanced ones only with Show advanced.</summary>
        private bool SnapshotShows(Row row) => ShowHidden || !row.IsHidden && !row.IsAdvanced;

        private void StartSnapshot(Page page)
        {
            CommitEdit();
            ClosePopup();
            _snapshotPage = page;
        }

        /// <summary>
        /// At the top of OnGUI: on a Repaint, takes the picture asked for, if any. Drawing only
        /// happens on Repaint, and the click that asks for it is a mouse event of its own.
        /// </summary>
        private void TakePendingSnapshot()
        {
            if (_snapshotPage == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            Page page = _snapshotPage;
            _snapshotPage = null;
            List<string> files = new List<string>();
            bool copied = false;
            string failure;
            try
            {
                failure = TakeSnapshot(page, files, ref copied);
            }
            catch (Exception e)
            {
                BetterBepInExPlugin.Logger.LogError("Failed to take a screenshot of " + page.DisplayName + ": " + e);
                failure = "it could not be drawn (the BepInEx log has the error)";
            }

            if (failure != null || files.Count == 0)
            {
                SetStatus(MenuLang.F("No screenshot: {0}.", MenuLang.T(failure ?? "nothing was saved")), true);
                return;
            }
            string folder = SnapshotFolderShown;
            if (files.Count > 1)
            {
                SetStatus(MenuLang.F("Saved as {0} pictures in {1}, opened for you.", files.Count, folder));
                ShowInExplorer(files[0]);
            }
            else if (copied)
            {
                SetStatus(MenuLang.F("Screenshot copied: paste it with Ctrl+V. Also saved in {0}.", folder));
            }
            else
            {
                SetStatus(MenuLang.F("Screenshot saved in {0}.", folder));
                ShowInExplorer(files[0]);
            }
            BetterBepInExPlugin.Logger.LogInfo("Saved a screenshot of " + page.DisplayName + "'s settings: " + string.Join(", ", files.ToArray()));
        }

        /// <summary>Draws, reads back and saves the picture. Returns why it failed, or null.</summary>
        private string TakeSnapshot(Page page, List<string> files, ref bool copied)
        {
            Snapshot s = new Snapshot { Page = page };
            LayoutSnapshot(s);

            // As big as the screen, so the GUI's pixel coordinates and clipping hold as they are.
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            RenderTexture target = RenderTexture.GetTemporary(screenWidth, screenHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture previous = RenderTexture.active;
            Color oldColor = GUI.color;
            bool oldEnabled = GUI.enabled;
            Texture2D texture = null;
            RenderTexture.active = target;
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0, screenWidth, screenHeight, 0);
                GUI.color = UMath.ColorWhite;
                GUI.enabled = true;
                bool? flipped = DrawsFlipped(screenWidth, screenHeight);
                if (flipped == null)
                {
                    return "it could not be drawn offscreen";
                }

                for (int part = 0; part < s.Parts.Count; part++)
                {
                    int partTop = (int)s.Parts[part].x;
                    int partHeight = (int)(s.Parts[part].y - s.Parts[part].x);
                    if (texture == null || texture.height != partHeight)
                    {
                        if (texture != null)
                        {
                            UnityEngine.Object.Destroy(texture);
                        }
                        texture = new Texture2D(s.Width, partHeight, TextureFormat.RGB24, false);
                    }
                    s.Part = part;
                    for (int top = partTop; top < partTop + partHeight; top += screenHeight)
                    {
                        s.TileTop = top;
                        s.TileHeight = UMath.Min(screenHeight, partTop + partHeight - top);
                        DrawSnapshotTile(s);
                        // ReadPixels counts rows up from the bottom. Upright, the tile is the
                        // target's top rows and goes where it sits in the picture. Upside down, it
                        // is the bottom rows, the whole part comes out upside down, and is turned
                        // over once it is complete.
                        int fromTop = top - partTop;
                        if (flipped.Value)
                        {
                            texture.ReadPixels(new Rect(0, 0, s.Width, s.TileHeight), 0, fromTop);
                        }
                        else
                        {
                            texture.ReadPixels(new Rect(0, screenHeight - s.TileHeight, s.Width, s.TileHeight), 0, partHeight - fromTop - s.TileHeight);
                        }
                    }
                    if (flipped.Value)
                    {
                        FlipRows(texture);
                    }
                    string failure = SaveSnapshotPart(texture, SnapshotFile(page, part, s.Parts.Count), s.Parts.Count == 1, files, ref copied);
                    if (failure != null)
                    {
                        return failure;
                    }
                }
                return null;
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                GUI.color = oldColor;
                GUI.enabled = oldEnabled;
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }
        }

        /// <summary>
        /// Whether the GUI drawn into the render texture reads back upside down. Graphics APIs
        /// disagree on which way up a render texture is, and nothing documents what IMGUI does
        /// about it, so it is measured: a white square in the top-left corner of a black target,
        /// looked for at both ends. Null when it is at neither, or both: drawing offscreen failed.
        /// </summary>
        private bool? DrawsFlipped(int width, int height)
        {
            _skin.Fill(new Rect(0, 0, width, height), UMath.ColorBlack);
            _skin.Fill(new Rect(0, 0, 8, 8), UMath.ColorWhite);
            Texture2D probe = new Texture2D(8, 16, TextureFormat.RGB24, false);
            try
            {
                probe.ReadPixels(new Rect(0, height - 8, 8, 8), 0, 8);
                probe.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                bool atTop = probe.GetPixel(4, 12).r > 0.5f;
                bool atBottom = probe.GetPixel(4, 4).r > 0.5f;
                return atTop == atBottom ? (bool?)null : atBottom;
            }
            finally
            {
                UnityEngine.Object.Destroy(probe);
            }
        }

        private static void FlipRows(Texture2D texture)
        {
            int width = texture.width;
            int height = texture.height;
            Color32[] pixels = texture.GetPixels32();
            Color32[] row = new Color32[width];
            for (int y = 0; y < height / 2; y++)
            {
                int a = y * width;
                int b = (height - 1 - y) * width;
                Array.Copy(pixels, a, row, 0, width);
                Array.Copy(pixels, b, pixels, a, width);
                Array.Copy(row, 0, pixels, b, width);
            }
            texture.SetPixels32(pixels);
        }

        /// <summary>Writes one picture, and copies it when it is the only one. Returns why it failed, or null.</summary>
        private static string SaveSnapshotPart(Texture2D texture, string file, bool copy, List<string> files, ref bool copied)
        {
            try
            {
                byte[] png = texture.EncodeToPNG();
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, png);
                files.Add(file);
                if (copy)
                {
                    copied = ClipboardImage.Copy(texture, png);
                }
                return null;
            }
            catch (Exception e)
            {
                BetterBepInExPlugin.Logger.LogError("Could not save a screenshot to " + file + ": " + e);
                return "it could not be saved (the BepInEx log has the error)";
            }
        }

        private const string SnapshotFolderShown = @"BepInEx\BetterBepInEx\Screenshots";

        private static string SnapshotFile(Page page, int part, int parts)
        {
            string name = page.DisplayName;
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            string suffix = parts > 1 ? " (" + (part + 1) + " of " + parts + ")" : string.Empty;
            return Path.Combine(Path.Combine(Path.Combine(Paths.BepInExRootPath, "BetterBepInEx"), "Screenshots"),
                name + " settings " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + suffix + ".png");
        }

        private static void ShowInExplorer(string file)
        {
            try
            {
                Process.Start("explorer.exe", "/select,\"" + file + "\"");
            }
            catch (Exception e)
            {
                BetterBepInExPlugin.Logger.LogWarning("Could not open the screenshot's folder: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ drawing

        /// <summary>Draws one screenful of the picture at the top-left of the current target.</summary>
        private void DrawSnapshotTile(Snapshot s)
        {
            // Black first: the window colour may be see-through, and the last tile is still there.
            Rect tile = new Rect(0, 0, s.Width, s.TileHeight);
            _skin.Fill(tile, UMath.ColorBlack);
            _skin.Fill(tile, Skin.WindowBg);

            float top = s.TileTop;
            float bottom = s.TileTop + s.TileHeight;
            foreach (SnapItem item in s.Items)
            {
                if (item.Part != s.Part || item.Y + item.H <= top || item.Y >= bottom)
                {
                    continue;
                }
                float y = item.Y - top;
                if (item.Kind == SnapItemKind.Text)
                {
                    item.Style.Draw(new Rect(s.Pad, y, s.Width - s.Pad * 2f, item.H), item.Content, false, false, false, false);
                }
                else
                {
                    DrawSnapshotRow(s, item, y);
                }
            }
        }

        private void DrawSnapshotRow(Snapshot s, SnapItem item, float y)
        {
            Row row = item.Row;
            GUIStyle card = CardStyle(item.First, item.Last);
            Rect r = new Rect(s.Pad, y, s.Width - s.Pad * 2f, item.H);
            card.Draw(r, false, false, false, false);
            if (!item.First)
            {
                _skin.Fill(new Rect(UMath.X(r) + U(16), UMath.Y(r), UMath.Width(r) - U(32), 1), Skin.Divider);
            }
            if (row.IsChanged)
            {
                float h = UMath.Max(U(16), UMath.Height(r) - U(28));
                _skin.Fill(new Rect(UMath.X(r) + U(5), UMath.Y(r) + UMath.Round((UMath.Height(r) - h) / 2f), U(3), h), Skin.Accent);
            }

            float textWidth = SnapshotTextWidth(s, card);
            Rect name = new Rect(UMath.X(r) + card.padding.left, UMath.Y(r) + card.padding.top, textWidth, item.NameH);
            _skin.Label.Draw(name, row.NamePlain, false, false, false, false);
            if (item.Default != null)
            {
                _skin.Small.Draw(new Rect(UMath.X(name), UMath.YMax(name), textWidth, item.H - card.padding.vertical - item.NameH), item.Default, false, false, false, false);
            }

            Rect value = new Rect(UMath.XMax(r) - card.padding.right - s.ValueWidth, UMath.Y(r) + card.padding.top, s.ValueWidth, UMath.Height(r) - card.padding.vertical);
            float mid = UMath.Y(value) + UMath.Round((UMath.Height(value) - item.ValueH) / 2f);
            switch (row.Kind)
            {
                case RowKind.Bool:
                    _switchAnim.Remove(SnapshotPillKey);
                    DrawPill(new Rect(UMath.XMax(value) - U(46), mid, U(46), U(26)), row.Setting.Get() is bool b && b, SnapshotPillKey, false);
                    _switchAnim.Remove(SnapshotPillKey);
                    break;
                case RowKind.Color:
                    Color color = row.Setting.Get() is Color c ? c : UMath.ColorClear;
                    color.a = 1f;
                    float box = item.ValueH;
                    _skin.Fill(new Rect(UMath.X(value), mid, box, box), Skin.CardBorder);
                    _skin.Fill(new Rect(UMath.X(value) + 1, mid + 1, box - 2, box - 2), color);
                    s.ValueStyle.Draw(new Rect(UMath.X(value) + box + U(8), mid, UMath.Width(value) - box - U(8), item.ValueH), item.Content, false, false, false, false);
                    break;
                case RowKind.Range:
                case RowKind.Number:
                    float width = UMath.Min(U(140), UMath.Width(value));
                    s.NumberStyle.Draw(new Rect(UMath.XMax(value) - width, mid, width, item.ValueH), item.Content, false, false, false, false);
                    break;
                default:
                    s.ValueStyle.Draw(new Rect(UMath.X(value), mid, UMath.Width(value), item.ValueH), item.Content, false, false, false, false);
                    break;
            }
        }

        // ------------------------------------------------------------------ layout

        private float SnapshotTextWidth(Snapshot s, GUIStyle card) => s.Width - s.Pad * 2f - card.padding.horizontal - U(20) - s.ValueWidth;

        private void LayoutSnapshot(Snapshot s)
        {
            Page page = s.Page;
            s.Width = UMath.Min((int)U(820), Screen.width);
            s.Pad = U(28);
            float inner = s.Width - s.Pad * 2f;
            s.ValueWidth = UMath.Round(UMath.Clamp(inner * 0.4f, U(180), U(320)));
            s.ValueStyle = new GUIStyle(_skin.TextField) { wordWrap = true, fixedHeight = 0f };
            s.NumberStyle = new GUIStyle(_skin.NumberField) { wordWrap = false, fixedHeight = 0f };

            float y = s.Pad;
            AddSnapText(s, ref y, page.Title, _skin.PageTitle, inner);
            if (page.Subtitle != null && !string.IsNullOrEmpty(page.Subtitle.text))
            {
                AddSnapText(s, ref y, new GUIContent(page.Subtitle.text), _skin.PageSubtitle, inner);
            }

            int shown = 0;
            int changed = 0;
            int left = 0;
            foreach (Row row in page.Rows)
            {
                if (!SnapshotShows(row))
                {
                    left++;
                }
                else
                {
                    shown++;
                    changed += row.IsChanged ? 1 : 0;
                }
            }
            y += U(6);
            string summary = MenuLang.Count(shown, "{0} setting", "{0} settings") + ", "
                             + (changed == 0 ? MenuLang.T("all at their defaults.") : MenuLang.F("{0} changed from default (marked with a bar).", changed))
                             + (left > 0 ? "  " + MenuLang.F("{0} advanced not shown.", left) : string.Empty);
            AddSnapText(s, ref y, new GUIContent(summary), _skin.Muted, inner);

            bool sectionNames = page.Sections.Count > 1 || page.Sections.Count == 1 && page.Sections[0].Name.Length > 0;
            foreach (Section section in page.Sections)
            {
                List<Row> rows = section.Rows.FindAll(SnapshotShows);
                if (rows.Count == 0)
                {
                    continue;
                }
                if (sectionNames && section.Name.Length > 0)
                {
                    AddSnapText(s, ref y, section.Label, section.IsHiddenGroup ? _skin.HiddenHeader : _skin.SectionHeader, inner);
                }
                else
                {
                    y += U(14);
                }
                for (int i = 0; i < rows.Count; i++)
                {
                    AddSnapRow(s, ref y, rows[i], i == 0, i == rows.Count - 1);
                }
            }

            y += U(14);
            GUIStyle footer = new GUIStyle(_skin.Small) { alignment = TextAnchor.MiddleRight };
            AddSnapText(s, ref y, new GUIContent("BetterBepInEx  ·  " + DateTime.Now.ToString("yyyy-MM-dd")), footer, inner);
            y += s.Pad;

            SplitSnapshot(s, y);
        }

        private void AddSnapText(Snapshot s, ref float y, GUIContent content, GUIStyle style, float width)
        {
            float h = UMath.Ceil(style.CalcHeight(content, width));
            s.Items.Add(new SnapItem { Kind = SnapItemKind.Text, Content = content, Style = style, Y = y, H = h });
            y += h;
        }

        private void AddSnapRow(Snapshot s, ref float y, Row row, bool first, bool last)
        {
            GUIStyle card = CardStyle(first, last);
            float textWidth = SnapshotTextWidth(s, card);
            float nameH = UMath.Ceil(_skin.Label.CalcHeight(row.NamePlain, textWidth));
            GUIContent def = null;
            float defH = 0f;
            if (row.IsChanged)
            {
                def = new GUIContent(MenuLang.F("Default: {0}", DefaultText(row)));
                defH = UMath.Ceil(_skin.Small.CalcHeight(def, textWidth));
            }

            GUIContent value = new GUIContent(SnapshotValueText(row));
            float valueH;
            switch (row.Kind)
            {
                case RowKind.Bool:
                    valueH = U(26);
                    break;
                case RowKind.Range:
                case RowKind.Number:
                    valueH = UMath.Ceil(s.NumberStyle.CalcHeight(value, UMath.Min(U(140), s.ValueWidth)));
                    break;
                default:
                    valueH = UMath.Ceil(s.ValueStyle.CalcHeight(value, s.ValueWidth));
                    break;
            }

            float h = card.padding.vertical + UMath.Max(nameH + defH, valueH);
            s.Items.Add(new SnapItem
            {
                Kind = SnapItemKind.Row, Row = row, Content = value, Default = def,
                First = first, Last = last, Y = y, H = h, NameH = nameH, ValueH = valueH,
            });
            y += h;
        }

        private static string SnapshotValueText(Row row)
        {
            object value = row.Setting.Get();
            switch (row.Kind)
            {
                case RowKind.Shortcut:
                case RowKind.KeyCode:
                    return ShortcutText(value);
                case RowKind.Enum:
                case RowKind.List:
                    return SettingsModel.OptionText(value);
                case RowKind.Color:
                    return value is Color c ? "#" + ColorUtility.ToHtmlStringRGBA(c) : FormatValue(row, value);
                default:
                    string text = FormatValue(row, value);
                    return text.Length == 0 ? MenuLang.T("(empty)") : text;
            }
        }

        /// <summary>
        /// Cuts a picture taller than <see cref="SnapshotMaxPart"/> into parts between rows. A cut
        /// row's card is closed above the cut and opened below it, and every part keeps a margin.
        /// </summary>
        private void SplitSnapshot(Snapshot s, float height)
        {
            int max = UMath.Min(SnapshotMaxPart, SystemInfo.maxTextureSize);
            float partTop = 0f;
            int part = 0;
            for (int i = 0; i < s.Items.Count; i++)
            {
                SnapItem item = s.Items[i];
                if (i > 0 && item.Y + item.H + s.Pad - partTop > max)
                {
                    // Each part draws only its own items, so its bottom margin is empty.
                    s.Parts.Add(new Vector2 { x = partTop, y = item.Y + s.Pad });
                    part++;
                    partTop = item.Y - s.Pad;
                    SnapItem before = s.Items[i - 1];
                    if (before.Kind == SnapItemKind.Row && item.Kind == SnapItemKind.Row)
                    {
                        before.Last = true;
                        s.Items[i - 1] = before;
                        item.First = true;
                    }
                }
                item.Part = part;
                s.Items[i] = item;
            }
            s.Parts.Add(new Vector2 { x = partTop, y = UMath.Ceil(height) });
        }
    }
}
