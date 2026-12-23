using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BetterBepInEx
{
    /// <summary>
    /// The Tarkov look's layout. Changed settings and Keybinds are tabs along the top, a setting is
    /// one line, and what used to be printed under every one (its description, default, conflicts)
    /// is in a panel on the right for the setting under the mouse. The lists, search, undo, value
    /// writing and key capture are the ones Classic uses.
    /// </summary>
    internal sealed partial class MenuWindow
    {
        private static readonly GUIContent TabMods = new GUIContent("Mods");
        private static readonly GUIContent TabChanged = new GUIContent("Changed");
        private static readonly GUIContent TabKeybinds = new GUIContent("Keybinds");
        private static readonly GUIContent TarkovCapture = new GUIContent("Press a key. Esc cancels");
        private static readonly GUIContent OffLabel = new GUIContent("Off");
        private static readonly GUIContent OnLabel = new GUIContent("On");
        private static readonly GUIContent TabModsHint = new GUIContent(string.Empty, "Back to the mod you had open");
        private static readonly GUIContent TabChangedHint = new GUIContent(string.Empty, "Every setting that is not at its default");
        private static readonly GUIContent TabKeybindsHint = new GUIContent(string.Empty, "Every key bound by a mod. The number is how many keys are shared.");
        private static readonly GUIContent AdvancedBare = new GUIContent(string.Empty, AdvancedLabel.tooltip);
        private static readonly GUIContent RemoveFavoriteLabel = new GUIContent("Remove from favorites", "Take this mod out of Favorites at the top of the mods list");

        private bool Tarkov => _skin.Tarkov;

        /// <summary>The panel is there. A narrow window drops it, and descriptions go back under the settings.</summary>
        private bool _panel;

        /// <summary>Descriptions are printed in the list, not in the panel.</summary>
        private bool DescriptionsInRows => _plugin.ShowDescriptions.Value && !(Tarkov && _panel);

        /// <summary>The last mod opened, for the Mods tab to go back to.</summary>
        private string _lastMod;

        private void DrawTarkovWindow()
        {
            float width = UMath.Round(UMath.Width(_rect));
            float height = UMath.Round(UMath.Height(_rect));
            float line = _skin.Line;
            float top = _skin.T(46);
            float foot = _skin.T(30);
            float left = UMath.Round(UMath.Clamp(_skin.T(236), U(170), width * 0.26f));
            if (Event.current.type == EventType.Layout)
            {
                _panel = width >= U(980);
            }
            float right = _panel ? UMath.Round(UMath.Clamp(_skin.T(300), U(250), width * 0.3f)) : 0f;
            float middle = height - top - foot;

            if (Event.current.type == EventType.Repaint)
            {
                _skin.Fill(new Rect(line, line, width - line * 2f, top - line), Skin.PanelBg);
                if (_panel)
                {
                    _skin.Fill(new Rect(width - right, top, right - line, middle), Skin.PanelBg);
                    _skin.Fill(new Rect(width - right, top, line, middle), Skin.CellLine);
                }
                _skin.Fill(new Rect(line, top - line, width - line * 2f, line), Skin.SectionLine);
                _skin.Fill(new Rect(left, top, line, middle), Skin.CellLine);
                _skin.Fill(new Rect(line, height - foot, width - line * 2f, line), Skin.CellLine);
            }

            Rect topGap = DrawTopBar(width, top - line);

            GUILayout.BeginArea(new Rect(0, top, left, middle), _skin.Sidebar);
            DrawSidebar();
            GUILayout.EndArea();

            float pad = U(26);
            Rect content = new Rect(left + line + pad, top + U(18), width - left - right - line - pad - U(8), middle - U(18));
            _rowWidth = UMath.Width(content) - U(18);
            _valueWidth = UMath.Round(UMath.Clamp(_rowWidth * 0.46f, U(190), U(340)));
            UpdateStockGeometry();
            GUILayout.BeginArea(content);
            DrawContent();
            GUILayout.EndArea();

            if (_panel)
            {
                // Beside the word "Mod", clear of the scrollbar.
                _panelRoom = right - U(40) - U(70);
                GUILayout.BeginArea(new Rect(width - right + U(20), top + U(20), right - U(40), middle - U(36)));
                DrawPanel();
                GUILayout.EndArea();
            }

            GUILayout.BeginArea(new Rect(0, height - foot + line, width, foot - line));
            DrawTarkovStatus();
            GUILayout.EndArea();
            DrawGrip();

            if (!_stock.DrawStockDropdown())
            {
                DrawTooltip();
            }

            // The top bar is mostly controls, so the page's title and the bottom bar move the window too.
            GUI.DragWindow(topGap);
            GUI.DragWindow(new Rect(UMath.X(content), top, _rowWidth, U(18) + _headerHeight));
            GUI.DragWindow(new Rect(0, height - foot, width - U(24), foot));
        }

        /// <summary>The height of the page's title and subtitle, for dragging the window by them.</summary>
        private float _headerHeight;

        // ------------------------------------------------------------------ top bar

        /// <summary>Tabs, search, and the buttons, each in a cell of its own. Returns the empty stretch between.</summary>
        private Rect DrawTopBar(float width, float height)
        {
            float line = _skin.Line;
            float x = line;
            float h = height - line;
            bool searching = !_query.IsEmpty;
            bool mods = !searching && _page != PageChanged && _page != PageKeybinds;

            if (TopTab(ref x, h, TabMods, TabModsHint, 0, mods, false))
            {
                Select(ModToReturnTo());
            }
            if (TopTab(ref x, h, TabChanged, TabChangedHint, _model.ChangedCount, !searching && _page == PageChanged, false))
            {
                Select(PageChanged);
            }
            if (TopTab(ref x, h, TabKeybinds, TabKeybindsHint, _model.ConflictGroups.Count, !searching && _page == PageKeybinds, true))
            {
                Select(PageKeybinds);
            }

            // From the right edge in: close, redo, undo, Show advanced.
            float cell = U(44);
            float right = UMath.Floor(width) - line - cell * 3f;
            float check = _skin.HeadSwitchW;
            float word = UMath.Ceil(_skin.TabText.CalcSize(AdvancedLabel).x);
            bool named = right - x - (U(16) * 2f + check + U(9) + word) > U(200);
            float advanced = U(16) * 2f + check + (named ? U(9) + word : 0f);
            Rect toggle = new Rect(right - advanced, line, advanced, h);

            float room = right - advanced - x;
            Rect search = new Rect(x, line, UMath.Min(room, U(420)), h);
            string typed = SearchBoxAt(search, SearchControl, _search, RefinedSearchHint, _skin.SearchField, out bool cleared);
            if (typed != _search)
            {
                SetSearch(typed);
            }
            if (cleared)
            {
                _focusSearch = true;
            }
            if (_focusSearch)
            {
                GUI.FocusControl(SearchControl);
                _focusSearch = false;
            }

            if (GUI.Button(toggle, AdvancedBare, _skin.Cell))
            {
                ToggleHidden();
            }
            GUI.enabled = _model.History.CanUndo;
            UndoBare.tooltip = UndoTip();
            if (TopCell(new Rect(right, line, cell, h), UndoBare, _skin.UndoIcon))
            {
                Undo();
            }
            GUI.enabled = _model.History.CanRedo;
            RedoBare.tooltip = RedoTip();
            if (TopCell(new Rect(right + cell, line, cell, h), RedoBare, _skin.RedoIcon))
            {
                Redo();
            }
            GUI.enabled = true;
            if (TopCell(new Rect(right + cell * 2f, line, cell, h), CloseBare, _skin.CloseIcon))
            {
                _stock.DisplayingWindow = false;
            }

            if (Event.current.type == EventType.Repaint)
            {
                bool over = UMath.Contains(toggle, Event.current.mousePosition);
                Rect box = new Rect(UMath.X(toggle) + U(16), UMath.Round(line + (h - check) / 2f), check, check);
                _skin.Fill(box, over ? Skin.TextColor : Skin.MutedColor);
                _skin.Fill(Inset(box, line), Skin.PanelBg);
                if (ShowHidden)
                {
                    _skin.Fill(Inset(box, UMath.Max(3f, U(3))), Skin.Bone);
                }
                if (named)
                {
                    _skin.TabText.Draw(new Rect(UMath.XMax(box) + U(9), line, word + U(4), h), AdvancedLabel, over, false, false, false);
                }
                CellEdge(UMath.X(toggle), h);
                CellEdge(right, h);
                CellEdge(right + cell, h);
                CellEdge(right + cell * 2f, h);
            }
            return new Rect(UMath.XMax(search), 0, UMath.Max(0f, room - UMath.Width(search)), height);
        }

        private static Rect Inset(Rect r, float by) => new Rect(UMath.X(r) + by, UMath.Y(r) + by, UMath.Width(r) - by * 2f, UMath.Height(r) - by * 2f);

        private void CellEdge(float x, float h) => _skin.Fill(new Rect(x, _skin.Line, _skin.Line, h), Skin.CellLine);

        private bool TopCell(Rect r, GUIContent tip, Texture2D icon)
        {
            bool clicked = GUI.Button(r, tip, _skin.Cell);
            if (Event.current.type == EventType.Repaint)
            {
                DrawIcon(icon, UMath.X(r) + (UMath.Width(r) - _skin.IconSize) / 2f, r, Skin.SoftText, Skin.TextColor);
            }
            return clicked;
        }

        private bool TopTab(ref float x, float h, GUIContent label, GUIContent hint, int count, bool on, bool danger)
        {
            GUIStyle text = on ? _skin.TabTextOn : _skin.TabText;
            GUIStyle number = on ? _skin.TabCountOn : danger ? _skin.TabCountDanger : _skin.TabCount;
            float pad = U(20);
            float word = text.CalcSize(label).x;
            GUIContent countLabel = count > 0 ? CountLabel(count) : null;
            float digits = countLabel == null ? 0f : number.CalcSize(countLabel).x + U(8);
            Rect r = new Rect(x, _skin.Line, UMath.Round(pad * 2f + word + digits), h);
            x = UMath.XMax(r);
            bool clicked = GUI.Button(r, hint, _skin.Cell);
            if (Event.current.type == EventType.Repaint)
            {
                if (on)
                {
                    _skin.Fill(r, Skin.Bone);
                }
                else
                {
                    CellEdge(x - _skin.Line, h);
                }
                text.Draw(new Rect(UMath.X(r) + pad, UMath.Y(r), word + U(2), h), label, !on && UMath.Contains(r, Event.current.mousePosition), false, false, false);
                if (countLabel != null)
                {
                    number.Draw(new Rect(UMath.X(r) + pad + word + U(8), UMath.Y(r), digits, h), countLabel, false, false, false, false);
                }
            }
            return clicked;
        }

        private string ModToReturnTo()
        {
            if (_page != PageChanged && _page != PageKeybinds)
            {
                return _page;
            }
            if (_lastMod != null && _model.PagesByGuid.ContainsKey(_lastMod))
            {
                return _lastMod;
            }
            foreach (string guid in _recent)
            {
                if (_model.PagesByGuid.ContainsKey(guid))
                {
                    return guid;
                }
            }
            return BetterBepInExPlugin.PluginGuid;
        }

        // ------------------------------------------------------------------ one setting

        /// <summary>The setting the panel describes: the last one the mouse rested on.</summary>
        private Row _inspected;
        private Row _inspectNext;
        private float _inspectSince;

        /// <summary>The list was built again, so the inspected setting may no longer be in it.</summary>
        private bool _inspectCheck = true;

        /// <summary>The mouse is over the list's view, as against a row scrolled out behind the header.</summary>
        private bool _overList;

        /// <summary>Long enough that crossing other rows on the way to the panel does not change what it shows.</summary>
        private const float InspectDelay = 0.09f;

        private void DrawTarkovRow(Row row, bool showPageName, bool offscreen, Rect known)
        {
            Event e = Event.current;
            bool repaint = e.type == EventType.Repaint && !offscreen;
            if (repaint && UMath.Width(known) > 0f)
            {
                if (_panel && row == _inspected)
                {
                    _skin.Fill(known, Skin.RowSelected);
                }
                else if (!ListMoving && _overList && _popup == null && UMath.Contains(known, e.mousePosition))
                {
                    _skin.Fill(known, Skin.HoverOverlay);
                }
            }

            // A fixed width, so a long name wraps and never pushes the control sideways.
            float names = UMath.Max(U(80), _rowWidth - _skin.TarkovRow.padding.left - _skin.TarkovRow.padding.right - U(26) - U(8) - _valueWidth);
            GUILayout.BeginHorizontal(_skin.TarkovRow, NoOptions);
            GUILayout.BeginVertical(W(names));
            GUILayout.BeginHorizontal(NoOptions);
            bool conflict = _model.Conflicts.ContainsKey(row);
            GUILayout.Label(_panel || DescriptionsInRows ? row.NamePlain : row.Name,
                conflict ? _skin.RowNameDanger : row.IsHidden ? _skin.RowNameHidden : _skin.RowName, Expand);
            if (showPageName)
            {
                float room = UMath.Round(names * 0.5f);
                float note = UMath.Min(room, UMath.Ceil(_skin.RowNote.CalcSize(row.Page.Title).x) + 1f);
                GUILayout.Label(Shortened(row.Page.Title, _skin.RowNote, room), _skin.RowNote, W(note));
            }
            else if (row.IsHidden || row.IsAdvanced || row.IsReadOnly)
            {
                GUILayout.Label(Cached(row.IsHidden ? "Hidden" : row.IsAdvanced ? "Advanced" : "Read only"), _skin.RowNote, NoExpand);
            }
            GUILayout.EndHorizontal();
            if (!_panel)
            {
                if (conflict)
                {
                    ConflictNote(row, _skin.DangerText);
                }
                if (DescriptionsInRows && row.DescriptionContent != null)
                {
                    GUILayout.Label(row.DescriptionContent, _skin.Description, NoOptions);
                }
            }
            GUILayout.EndVertical();

            // The reset button's place is always kept, and its control always called, so one appearing
            // never moves a control under the mouse or takes the focus from a field.
            float size = U(26);
            Rect slot = GUILayoutUtility.GetRect(size, _skin.ControlH, Opts(Opt.Size, size, _skin.ControlH));
            bool showReset = _slideRow == row ? _slideShowReset : row.IsChanged && row.CanReset;
            if (GUI.Button(showReset ? slot : UMath.RectZero, showReset ? ResetTip(row) : GUIContent.none, _skin.Cell) && showReset)
            {
                CommitEdit();
                _model.Write(row, row.Default);
            }
            if (showReset && repaint)
            {
                DrawIcon(_skin.ResetIcon, UMath.X(slot) + (size - _skin.IconSize) / 2f, slot, Skin.MutedColor, Skin.TextColor);
            }
            GUILayout.Space(U(8));

            GUILayout.BeginVertical(W(_valueWidth));
            DrawValueGuarded(row);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            if (!repaint)
            {
                return;
            }
            Rect r = GUILayoutUtility.GetLastRect();
            _skin.Fill(new Rect(UMath.X(r), UMath.YMax(r) - _skin.Line, UMath.Width(r), _skin.Line), Skin.Divider);
            if (row.IsChanged)
            {
                float mark = UMath.Max(4f, U(5));
                _skin.Fill(new Rect(UMath.X(r) + U(2), UMath.Round(UMath.Y(r) + _skin.TarkovRow.padding.top + (_skin.ControlH - mark) / 2f), mark, mark), Skin.Accent);
            }
            if (!ListMoving && _overList && _popup == null && UMath.Contains(r, e.mousePosition) && row != _inspectNext)
            {
                _inspectNext = row;
                _inspectSince = Time.realtimeSinceStartup;
            }
        }

        private static readonly GUIContent ResetBare = new GUIContent(string.Empty);

        private static GUIContent ResetTip(Row row)
        {
            if (row.ResetLabel == null)
            {
                row.ResetLabel = new GUIContent("Reset", "Back to " + DefaultText(row));
            }
            ResetBare.tooltip = row.ResetLabel.tooltip;
            return ResetBare;
        }

        /// <summary>Off and On side by side, the current one filled.</summary>
        private void DrawSegments(Rect r, bool value, bool hover)
        {
            float half = UMath.Round(UMath.Width(r) / 2f);
            Rect off = new Rect(UMath.X(r), UMath.Y(r), half, UMath.Height(r));
            Rect on = new Rect(UMath.X(r) + half, UMath.Y(r), UMath.Width(r) - half, UMath.Height(r));
            _skin.TrackOff.Draw(r, false, false, false, false);
            Color old = GUI.color;
            if (!GUI.enabled)
            {
                GUI.color = new Color { r = 1f, g = 1f, b = 1f, a = 0.45f * old.a };
            }
            _skin.TrackOn.Draw(value ? on : off, false, false, false, false);
            if (hover)
            {
                _skin.Fill(value ? off : on, Skin.HoverOverlay);
            }
            (value ? _skin.SegmentText : _skin.SegmentTextOn).Draw(off, OffLabel, false, false, false, false);
            (value ? _skin.SegmentTextOn : _skin.SegmentText).Draw(on, OnLabel, false, false, false, false);
            GUI.color = old;
        }

        /// <summary>The bind's keycaps against the right edge, with unbind just left of them.</summary>
        private void DrawTarkovKeybind(Row row)
        {
            object value = row.Setting.Get();
            bool capturing = _capturing == row;
            GUIContent[] caps = KeyCaps(row, value);
            Rect r = GUILayoutUtility.GetRect(_valueWidth, _skin.ControlH, Opts(Opt.Size, _valueWidth, _skin.ControlH));
            float gap = U(5);
            float capsWidth = 0f;
            foreach (GUIContent cap in caps)
            {
                capsWidth += _skin.Keycap.CalcSize(cap).x + gap;
            }
            capsWidth = UMath.Max(0f, capsWidth - gap);

            bool unbind = caps.Length > 0 && !capturing && !row.IsMenuHotkey;
            float size = U(26);
            Rect clear = new Rect(UMath.Max(UMath.X(r), UMath.XMax(r) - U(8) - capsWidth - U(6) - size), UMath.Y(r), size, UMath.Height(r));
            // Before the field it lies on, so the click reaches it first.
            if (GUI.Button(unbind ? clear : UMath.RectZero, unbind ? UnbindBare : GUIContent.none, GUIStyle.none) && unbind)
            {
                _model.Write(row, row.Kind == RowKind.Shortcut ? Core.Hotkeys.Empty(row.Setting.SettingType) : KeyCode.None);
            }
            if (GUI.Button(r, KeyTip, capturing ? _skin.KeyFieldActive : _skin.KeyField))
            {
                if (capturing)
                {
                    CancelCapture();
                }
                else
                {
                    StartCapture(row);
                }
            }
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Rect inner = new Rect(UMath.X(r) + U(8), UMath.Y(r), UMath.Width(r) - U(16), UMath.Height(r));
            if (capturing)
            {
                _skin.KeyHintActive.Draw(inner, TarkovCapture, false, false, false, false);
                return;
            }
            if (caps.Length == 0)
            {
                _skin.KeyHint.Draw(inner, NotBoundLabel, false, false, false, false);
                return;
            }
            if (unbind)
            {
                DrawIcon(_skin.CloseIcon, UMath.X(clear) + (size - _skin.IconSize) / 2f, clear, UMath.Lerp(Skin.WindowBg, Skin.MutedColor, 0.7f), Skin.TextColor);
            }
            float x = UMath.XMax(inner) - capsWidth;
            float h = _skin.Keycap.fixedHeight;
            float y = UMath.Round(UMath.Y(r) + (UMath.Height(r) - h) / 2f);
            foreach (GUIContent cap in caps)
            {
                float w = _skin.Keycap.CalcSize(cap).x;
                _skin.Keycap.Draw(new Rect(x, y, w, h), cap, false, false, false, false);
                x += w + gap;
            }
        }

        // ------------------------------------------------------------------ panel

        private static readonly GUIContent PanelNow = new GUIContent("Now");
        private static readonly GUIContent PanelDefault = new GUIContent("Default");
        private static readonly GUIContent PanelRange = new GUIContent("Range");
        private static readonly GUIContent PanelMod = new GUIContent("Mod");
        private static readonly GUIContent PanelNoDescription = new GUIContent("The mod's author gave no description.");
        private static readonly GUIContent PanelReadOnly = new GUIContent("Read only: the mod does not let this be changed here.");
        private static readonly GUIContent PanelAdvanced = new GUIContent("Marked as advanced by the mod's author.");
        private static readonly GUIContent PanelHidden = new GUIContent(HiddenTag.tooltip);

        private Vector2 _panelScroll;
        private float _panelRoom;
        private Row _panelFor;
        private object _panelValue;
        private readonly GUIContent _panelNow = new GUIContent();
        private readonly GUIContent _panelDefault = new GUIContent();
        private readonly GUIContent _panelRange = new GUIContent();
        private readonly GUIContent _panelReset = new GUIContent();
        private bool _panelShowReset;

        /// <summary>Settles, on Layout, which setting the panel shows for this event and the one after.</summary>
        private void ChooseInspected()
        {
            // What is being worked on wins over what the mouse happens to cross.
            Row busy = _capturing ?? _slideRow ?? _editingRow ?? _popup?.Row;
            if (busy != null)
            {
                _inspected = busy;
                _inspectNext = busy;
            }
            else if (_inspectNext != null && _inspectNext != _inspected && Time.realtimeSinceStartup - _inspectSince >= InspectDelay)
            {
                _inspected = _inspectNext;
            }
            if (!_inspectCheck)
            {
                return;
            }
            _inspectCheck = false;
            Row first = null;
            foreach (Block b in _blocks)
            {
                if (b.Row == null)
                {
                    continue;
                }
                if (b.Row == _inspected)
                {
                    return;
                }
                first = first ?? b.Row;
            }
            _inspected = first;
            _inspectNext = first;
        }

        private void PreparePanel(Row row)
        {
            object value = row.Setting.Get();
            _panelShowReset = row.IsChanged && row.CanReset;
            if (_panelFor == row && Equals(_panelValue, value))
            {
                return;
            }
            if (_panelFor != row)
            {
                _panelScroll = UMath.Vector2Zero;
                string def = row.CanReset ? row.Kind == RowKind.Color ? ValueInWords(row, row.Default) : DefaultText(row) : string.Empty;
                _panelDefault.text = Capital(def);
                _panelReset.text = "Reset to " + (def.Length > 24 ? "default" : def);
                _panelRange.text = row.Kind == RowKind.Range
                    ? Convert.ToString(row.Setting.AcceptableValueRange.Key, CultureInfo.InvariantCulture) + " to "
                      + Convert.ToString(row.Setting.AcceptableValueRange.Value, CultureInfo.InvariantCulture)
                    : string.Empty;
            }
            _panelFor = row;
            _panelValue = value;
            _panelNow.text = Capital(ValueInWords(row, value));
        }

        private static string Capital(string s) => s == "on" ? "On" : s == "off" ? "Off" : s == "empty" ? "Empty" : s;

        private static string ValueInWords(Row row, object value)
        {
            switch (row.Kind)
            {
                case RowKind.Bool:
                    return value is bool b && b ? "On" : "Off";
                case RowKind.Shortcut:
                case RowKind.KeyCode:
                    return ShortcutText(value);
                case RowKind.Enum:
                case RowKind.List:
                    return SettingsModel.OptionText(value);
                case RowKind.Color:
                    return value is Color c ? "#" + ColorUtility.ToHtmlStringRGBA(c) : FormatValue(row, value);
                default:
                    string s = FormatValue(row, value) ?? string.Empty;
                    return s.Length > 60 ? s.Substring(0, 60) + "..." : s.Length == 0 ? "Empty" : s;
            }
        }

        private void DrawPanel()
        {
            if (Event.current.type == EventType.Layout)
            {
                ChooseInspected();
                if (_inspected != null)
                {
                    PreparePanel(_inspected);
                }
            }

            _panelScroll = GUILayout.BeginScrollView(_panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, NoOptions);
            Row row = _inspected;
            if (row != null)
            {
                DrawPanelSetting(row);
            }
            GUILayout.EndScrollView();
            DrawPanelActions();
        }

        private void DrawPanelSetting(Row row)
        {
            GUILayout.Label(row.NamePlain, _skin.PanelTitle, NoOptions);
            GUILayout.Label(row.DescriptionContent ?? PanelNoDescription, _skin.PanelText, NoOptions);
            if (_model.Conflicts.ContainsKey(row))
            {
                ConflictNote(row, _skin.PanelDanger);
            }
            if (row.IsHidden)
            {
                GUILayout.Label(PanelHidden, _skin.PanelDanger, NoOptions);
            }
            else if (row.IsAdvanced)
            {
                GUILayout.Label(PanelAdvanced, _skin.PanelText, NoOptions);
            }
            if (row.IsReadOnly)
            {
                GUILayout.Label(PanelReadOnly, _skin.PanelText, NoOptions);
            }
            GUILayout.Space(U(12));
            if (_shownPage != row.Page.Guid)
            {
                PanelPair(PanelMod, Shortened(row.Page.Title, _skin.PanelValue, _panelRoom), _skin.PanelValue);
            }
            PanelPair(PanelNow, _panelNow, row.IsChanged ? _skin.PanelValueChanged : _skin.PanelValue);
            if (row.CanReset)
            {
                PanelPair(PanelDefault, _panelDefault, _skin.PanelValue);
            }
            if (row.Kind == RowKind.Range)
            {
                PanelPair(PanelRange, _panelRange, _skin.PanelValue);
            }
            if (_panelShowReset && PanelButton(_panelReset, _skin.ResetIcon, _skin.PanelButton, Skin.SoftText))
            {
                CommitEdit();
                _model.Write(row, row.Default);
            }
        }

        private void PanelPair(GUIContent name, GUIContent value, GUIStyle style)
        {
            GUILayout.BeginHorizontal(NoOptions);
            GUILayout.Label(name, _skin.PanelKey, NoExpand);
            GUILayout.Label(value, style, Expand);
            GUILayout.EndHorizontal();
            if (Event.current.type == EventType.Repaint)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                _skin.Fill(new Rect(UMath.X(r), UMath.YMax(r) - _skin.Line, UMath.Width(r), _skin.Line), Skin.CellLine);
            }
        }

        private bool PanelButton(GUIContent label, Texture2D icon, GUIStyle style, Color tint)
        {
            bool clicked = GUILayout.Button(label, style, Expand);
            LabelIcon(icon, U(13), tint);
            return clicked;
        }

        /// <summary>What can be done to the whole page: the mod's buttons, or Reset all on the Changed tab.</summary>
        private void DrawPanelActions()
        {
            GUILayout.Space(U(10));
            if (_shownPage == PageChanged)
            {
                GUI.enabled = _model.ChangedCount > 0;
                if (PanelConfirm(PageChanged, _model.ChangedCount, 71, " settings in every mod"))
                {
                    ResetRows(new List<Row>(_model.ChangedRows), "reset every mod");
                }
                GUI.enabled = true;
                return;
            }
            if (_shownPage == null || !_model.PagesByGuid.TryGetValue(_shownPage, out Page page))
            {
                return;
            }
            bool favorite = _favorites.Contains(page.Guid);
            if (PanelButton(favorite ? RemoveFavoriteLabel : AddFavoriteLabel, favorite ? _skin.StarOnIcon : _skin.StarIcon,
                    favorite ? _skin.PanelButtonOn : _skin.PanelButton, favorite ? Skin.Accent : Skin.MutedColor))
            {
                ToggleFavorite(page);
            }
            if (page.Website != null && PanelButton(WebsiteLabel, _skin.LinkIcon, _skin.PanelButton, Skin.MutedColor))
            {
                Application.OpenURL(page.Website);
            }
            GUI.enabled = CanSnapshot(page);
            if (PanelButton(ScreenshotLabel, _skin.CameraIcon, _skin.PanelButton, Skin.MutedColor))
            {
                StartSnapshot(page);
            }
            GUI.enabled = page.ChangedCount > 0;
            if (PanelConfirm(page, page.ChangedCount, 72, page.ChangedCount == 1 ? " changed setting" : " changed settings"))
            {
                ResetRows(page.Rows, "reset " + page.DisplayName);
            }
            GUI.enabled = true;
        }

        private static readonly GUIContent NothingToReset = new GUIContent("Nothing to reset");

        /// <summary><see cref="Confirm"/>'s two clicks, as a panel button that says how many settings it resets.</summary>
        private bool PanelConfirm(object key, int count, int slot, string what)
        {
            bool armed = count > 0 && Equals(_confirmKey, key) && Time.realtimeSinceStartup - _confirmTime < 4f;
            GUIContent label = count == 0 ? NothingToReset
                : armed ? CountedLabel("Click again to reset ", count, slot + 10)
                : CountedLabel("Reset ", count, slot, what);
            if (!PanelButton(label, _skin.ResetIcon, armed ? _skin.PanelButtonArmed : _skin.PanelButtonDanger, armed ? Skin.DangerInk : Skin.Danger))
            {
                return false;
            }
            _confirmKey = armed ? null : key;
            _confirmTime = Time.realtimeSinceStartup;
            return armed;
        }

        // ------------------------------------------------------------------ bottom bar

        private void DrawTarkovStatus()
        {
            GUILayout.BeginHorizontal(NoOptions);
            DrawRefinedStatus();
            GUILayout.FlexibleSpace();
            DrawStatusMessage();
            GUILayout.Space(U(24));
            GUILayout.EndHorizontal();
        }
    }
}
