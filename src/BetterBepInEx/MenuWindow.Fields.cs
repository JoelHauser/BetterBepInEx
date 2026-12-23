using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BetterBepInEx.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BetterBepInEx
{
    internal sealed partial class MenuWindow
    {
        private sealed class PopupState
        {
            public Row Row;
            public Rect Rect;
            public GUIContent[] Labels;
            public int Selected;
            public Action<int> OnPick;
            public Vector2 Scroll;
            public bool Focused;
        }

        private static readonly GUIContent ArrowLabel = new GUIContent("▼");
        private static readonly GUIContent CaptureLabel = new GUIContent("Press a key or combination...   Esc cancels");
        private static readonly GUIContent NotBoundLabel = new GUIContent("Not bound");
        private static readonly GUIContent PlusLabel = new GUIContent("+");
        private static readonly GUIContent UnbindLabel = new GUIContent("×", "Unbind");
        private static readonly GUIContent KeyTip = new GUIContent(string.Empty, "Click, then press the key or combination to bind");

        private static readonly KeyCode[] ModifierKeys =
        {
            KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl,
            KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftCommand, KeyCode.RightCommand, KeyCode.AltGr,
        };

        private PopupState _popup;

        private Row _editingRow;
        private string _editBuffer;

        private bool _escWasDown;
        private Row _capturing;
        private float _captureStarted;
        private bool _hotkeyOverrideBefore;
        private readonly List<KeyCode> _capturePressed = new List<KeyCode>();
        private KeyCode[] _keysToCheck;
        private readonly bool[] _mouseWasDown = new bool[NativeMouse.Buttons.Length];

        private readonly HashSet<Row> _expandedColors = new HashSet<Row>();
        private readonly Dictionary<object, float> _switchAnim = new Dictionary<object, float>();
        private Row _colorEditRow;
        private string _colorEditBuffer;

        private bool IsCapturing => _capturing != null;

        private void DrawValue(Row row)
        {
            switch (row.Kind)
            {
                case RowKind.Bool:
                    DrawSwitch(row);
                    break;
                case RowKind.Range:
                    DrawRange(row);
                    break;
                case RowKind.Number:
                    GUILayout.BeginHorizontal(NoOptions);
                    GUILayout.FlexibleSpace();
                    DrawEditField(row, _skin.NumberField, W(UMath.Min(U(140), _valueWidth)));
                    GUILayout.EndHorizontal();
                    break;
                case RowKind.Text:
                case RowKind.Converted:
                    // Pinned to the column, not Expand: GUILayout takes a text field's minimum width
                    // from its whole content, so a long value (a comma-separated list) pushed the
                    // row wider than the page, squeezed the name to a letter a line, and shoved
                    // everything right of it out of reach. The field clips and scrolls to the cursor.
                    DrawEditField(row, _skin.TextField, W(_valueWidth));
                    break;
                case RowKind.Enum:
                case RowKind.List:
                    DrawDropdown(row);
                    break;
                case RowKind.Flags:
                    DrawFlags(row);
                    break;
                case RowKind.Shortcut:
                case RowKind.KeyCode:
                    DrawKeybind(row);
                    break;
                case RowKind.Color:
                    DrawColor(row);
                    break;
                default:
                    GUILayout.BeginHorizontal(NoOptions);
                    _stock.DrawValue(row.Setting);
                    GUILayout.EndHorizontal();
                    if (row.Entry == null)
                    {
                        _model.Touch(row);
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ switch

        /// <summary>A pill switch, right-aligned, whose knob slides over about a tenth of a second.</summary>
        private void DrawSwitch(Row row)
        {
            bool value = row.Setting.Get() is bool b && b;
            GUILayout.BeginHorizontal(NoOptions);
            GUILayout.FlexibleSpace();
            float slotH = Tarkov ? _skin.ControlH : _skin.SwitchH;
            Rect r = GUILayoutUtility.GetRect(_skin.SwitchW, slotH, Opts(Opt.Size, _skin.SwitchW, slotH));
            if (Tarkov)
            {
                // Drawn smaller than the line it is centred on.
                r = new Rect(UMath.X(r), UMath.Y(r) + UMath.Round((slotH - _skin.SwitchH) / 2f), _skin.SwitchW, _skin.SwitchH);
            }
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                _model.Write(row, !value);
            }
            GUILayout.EndHorizontal();

            if (Event.current.type == EventType.Repaint)
            {
                DrawPill(r, value, row, UMath.Contains(r, Event.current.mousePosition) && GUI.enabled);
            }
        }

        /// <summary>The pill switch's look, on Repaint: track, accent fill fading in, and the sliding knob.</summary>
        private void DrawPill(Rect r, bool value, object key, bool hover)
        {
            if (Tarkov)
            {
                DrawSegments(r, value, hover);
                return;
            }
            float target = value ? 1f : 0f;
            if (!_switchAnim.TryGetValue(key, out float t))
            {
                t = target;
            }
            t = UMath.MoveTowards(t, target, Time.unscaledDeltaTime * 9f);
            _switchAnim[key] = t;

            _skin.TrackOff.Draw(r, false, false, false, false);
            if (t > 0f)
            {
                Color old = GUI.color;
                GUI.color = new Color { r = 1f, g = 1f, b = 1f, a = t * (GUI.enabled ? 1f : 0.4f) * old.a };
                _skin.TrackOn.Draw(r, false, false, false, false);
                GUI.color = old;
            }
            float inset = UMath.Max(2f, UMath.Round(UMath.Height(r) * (Refined ? 0.18f : 0.12f)));
            float knob = UMath.Height(r) - inset * 2f;
            float x = UMath.X(r) + inset + t * (UMath.Width(r) - knob - inset * 2f);
            Color knobColor = UMath.Lerp(new Color { r = 0.8f, g = 0.82f, b = 0.85f, a = 1f }, UMath.ColorWhite, t);
            if (Refined)
            {
                // Dark on the lit track, light on the unlit one: it reads on any accent colour.
                knobColor = UMath.Lerp(hover ? Skin.TextColor : Skin.MutedColor, Skin.AccentText, t);
            }
            else if (hover)
            {
                knobColor = UMath.ColorWhite;
            }
            _skin.Fill(new Rect(x, UMath.Y(r) + inset, knob, knob), knobColor, _skin.KnobTex);
        }

        // ------------------------------------------------------------------ numbers

        /// <summary>
        /// A slider with the part left of the thumb filled in the accent, and the value in a box
        /// beside it. The track and fill are drawn here; GUI.HorizontalSlider only moves the thumb.
        /// </summary>
        private void DrawRange(Row row)
        {
            Type type = row.Setting.SettingType;
            object value = row.Setting.Get();
            float min = ToFloat(row.Setting.AcceptableValueRange.Key);
            float max = ToFloat(row.Setting.AcceptableValueRange.Value);
            float current = ToFloat(value);

            GUILayout.BeginHorizontal(NoOptions);
            Rect r = GUILayoutUtility.GetRect(U(80), _skin.Slider.fixedHeight, _skin.Slider, Expand);
            float thumb = _skin.SliderThumb.fixedWidth;
            float left = UMath.X(r) + thumb / 2f;
            float width = UMath.Max(1f, UMath.Width(r) - thumb);
            bool sliding = _slideRow == row;

            // Handled here rather than by GUI.HorizontalSlider: a press anywhere on the track takes
            // the thumb there and keeps hold of it, and the thumb follows the mouse exactly while
            // the setting gets the rounded value. The drag is held by row as well as by control id,
            // so nothing appearing above it mid-drag (the Reset link) can make it let go.
            int id = GUIUtility.GetControlID(SliderHint, FocusType.Passive, r);
            Event e = Event.current;
            // Not in the offscreen measuring pass: the track is 100000 px to the left there, and the
            // held thumb would jump to wherever that puts the mouse.
            switch (_drawingOffscreen ? EventType.Ignore : sliding ? e.type : e.GetTypeForControl(id))
            {
                case EventType.MouseDown when e.button == 0 && GUI.enabled && max > min && UMath.Contains(r, e.mousePosition):
                    BeginSlide(row);
                    GrabSlider(id);
                    sliding = true;
                    SlideTo(row, UMath.Lerp(min, max, UMath.Clamp01((e.mousePosition.x - left) / width)), min, max, type, value);
                    e.Use();
                    break;
                case EventType.MouseDrag when sliding:
                    GrabSlider(id);
                    SlideTo(row, UMath.Lerp(min, max, UMath.Clamp01((e.mousePosition.x - left) / width)), min, max, type, value);
                    e.Use();
                    break;
                case EventType.MouseUp when sliding && e.button == 0:
                    EndSlide();
                    sliding = false;
                    e.Use();
                    break;
            }

            if (e.type == EventType.Repaint)
            {
                float shown = sliding ? _slideValue : current;
                float frac = max > min ? UMath.Clamp01((shown - min) / (max - min)) : 0f;
                float trackHeight = _skin.TrackH;
                Rect track = new Rect(left, UMath.Y(r) + (UMath.Height(r) - trackHeight) / 2f, width, trackHeight);
                Color old = GUI.color;
                if (!GUI.enabled)
                {
                    GUI.color = new Color { r = 1f, g = 1f, b = 1f, a = 0.4f * old.a };
                }
                _skin.SliderTrack.Draw(track, false, false, false, false);
                if (frac > 0f)
                {
                    _skin.SliderFill.Draw(new Rect(UMath.X(track), UMath.Y(track), UMath.Max(trackHeight, width * frac), trackHeight), false, false, false, false);
                }
                float knob = UMath.Height(r) - _skin.Slider.padding.vertical;
                Rect thumbRect = new Rect(UMath.Round(left + width * frac - thumb / 2f), UMath.Y(r) + _skin.Slider.padding.top, thumb, knob);
                bool hover = GUI.enabled && !ListMoving && UMath.Contains(r, e.mousePosition);
                _skin.SliderThumb.Draw(thumbRect, hover || sliding, sliding, false, false);
                GUI.color = old;
            }
            // A percent slider's number is a field too: click it and type 40 or 40% instead of
            // dragging to it.
            DrawEditField(row, _skin.NumberField, W(U(IsPercent(row) ? 64 : 76)));
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Rounds a slider position to a sensible step: whole numbers for integer types, and about
        /// a hundredth of the range otherwise, so dragging 0..1 gives 0.37 rather than 0.3714286.
        /// </summary>
        internal static float Step(float value, float min, float max, Type type)
        {
            if (SettingsModel.IsWholeNumber(type))
            {
                return UMath.Round(value);
            }
            float range = UMath.Abs(max - min);
            if (range <= 0f)
            {
                return value;
            }
            float step = UMath.Pow(10f, UMath.Floor(UMath.Log10(range)) - 2f);
            float rounded = UMath.Round(value / step) * step;
            return UMath.Clamp((float)Math.Round(rounded, 6), UMath.Min(min, max), UMath.Max(min, max));
        }

        private static readonly int SliderHint = "BetterBepInEx.Slider".GetHashCode();

        /// <summary>The row whose slider is held, and where its thumb is: the mouse's value, not yet rounded.</summary>
        private Row _slideRow;
        private float _slideValue;
        private object _slideWritten;

        /// <summary>The rounded value the thumb is on, not yet given to the setting; and when the thumb last moved.</summary>
        private object _slidePending;
        private string _slidePendingText;
        private float _slideMovedAt;

        /// <summary>The control id holding the mouse for the drag, as last given to hotControl; 0 when none.</summary>
        private int _slideControl;

        /// <summary>The row being drawn is in the offscreen measuring pass, not the list.</summary>
        private bool _drawingOffscreen;

        private void GrabSlider(int id)
        {
            GUIUtility.hotControl = id;
            _slideControl = id;
        }

        /// <summary>How long the thumb has to rest before the setting follows it mid-drag.</summary>
        private const float SlideApplyAfter = 0.15f;
        private bool _slideShowReset;
        private ConfigFile _slideFile;
        private bool _slideFileSaved;

        private void BeginSlide(Row row)
        {
            EndSlide();
            CommitEdit();
            ClosePopup();
            _slideRow = row;
            _slideWritten = null;
            _slidePending = null;
            _slideShowReset = row.IsChanged && row.CanReset;
            // The mod's .cfg is written once, on release, not on every step of the drag: BepInEx
            // saves the whole file on each change, which stutters a drag.
            _slideFile = row.Entry?.ConfigFile;
            if (_slideFile != null)
            {
                _slideFileSaved = _slideFile.SaveOnConfigSet;
                _slideFile.SaveOnConfigSet = false;
            }
            // The whole drag is one undo step.
            _model.History.BeginGroup(row.Name.text);
        }

        /// <summary>
        /// Moves the thumb to <paramref name="raw"/>. The setting is not changed on every step: a
        /// change runs the mod's own handlers, and some rebuild things on each one, which made the
        /// game hitch on every step and the thumb lag the mouse. It follows when the thumb rests
        /// for a moment (<see cref="ApplyRestingSlide"/>, from Update) and on release.
        /// </summary>
        private void SlideTo(Row row, float raw, float min, float max, Type type, object value)
        {
            _slideValue = raw;
            _slideMovedAt = Time.realtimeSinceStartup;
            object converted = FromFloat(Step(raw, min, max, type), type);
            if (converted == null)
            {
                return;
            }
            if (_editingRow == row)
            {
                _editingRow = null;
            }
            object pending = Equals(converted, _slideWritten ?? value) ? null : converted;
            if (pending != null && !Equals(pending, _slidePending))
            {
                // Formatted once per new value, not on every event that draws it.
                _slidePendingText = FormatValue(row, pending);
            }
            _slidePending = pending;
        }

        /// <summary>Gives the setting the thumb's value once the thumb has rested, so a pause in a drag previews it.</summary>
        private void ApplyRestingSlide()
        {
            if (_slideRow != null && _slidePending != null && Time.realtimeSinceStartup - _slideMovedAt >= SlideApplyAfter)
            {
                ApplySlide();
            }
        }

        private void ApplySlide()
        {
            object value = _slidePending;
            _slidePending = null;
            if (value == null || Equals(value, _slideWritten))
            {
                return;
            }
            // Recorded into the drag's undo group, also when called from Update.
            _model.RecordDepth++;
            try
            {
                _model.Write(_slideRow, value);
            }
            finally
            {
                _model.RecordDepth--;
            }
            _slideWritten = value;
        }

        /// <summary>The number shown beside a slider: where the thumb is while it is held.</summary>
        private string SlideText(Row row)
        {
            return _slidePending != null ? _slidePendingText : ShownValue(row);
        }

        private void EndSlide()
        {
            if (_slideRow == null)
            {
                return;
            }
            ApplySlide();
            _slideRow = null;
            // However the drag ends (release, undo, closing, a rebuild), the mouse is let go too:
            // left on the slider's id, every other IMGUI control would ignore the mouse.
            if (_slideControl != 0 && GUIUtility.hotControl == _slideControl)
            {
                GUIUtility.hotControl = 0;
            }
            _slideControl = 0;
            _model.History.EndGroup();
            ConfigFile file = _slideFile;
            _slideFile = null;
            if (file == null)
            {
                return;
            }
            file.SaveOnConfigSet = _slideFileSaved;
            if (_slideWritten != null && _slideFileSaved)
            {
                try
                {
                    file.Save();
                }
                catch (Exception e)
                {
                    BetterBepInExPlugin.Logger.LogWarning("Could not save " + file.ConfigFilePath + ": " + e.Message);
                }
            }
        }

        private static float ToFloat(object value)
        {
            try
            {
                return Convert.ToSingle(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        private static object FromFloat(float value, Type type)
        {
            try
            {
                return Convert.ChangeType(SettingsModel.IsWholeNumber(type) ? Math.Round(value) : (double)value, type, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ edit fields

        /// <summary>
        /// A text field that edits a buffer and writes the setting when you press Enter or click
        /// away. The stock menu writes on every keystroke, which saves the mod's .cfg on every
        /// keystroke and fights you when typing "0." into a float.
        /// </summary>
        private void DrawEditField(Row row, GUIStyle style, Il2CppReferenceArray<GUILayoutOption> options)
        {
            bool focused = _focusedName == row.ControlName;
            string shown = _editingRow == row ? _editBuffer : IsPercent(row) ? PercentText(row) : _slideRow == row ? SlideText(row) : ShownValue(row);
            GUI.SetNextControlName(row.ControlName);
            string typed = GUILayout.TextField(shown ?? string.Empty, style, options);
            if (typed != shown)
            {
                if (_editingRow != null && _editingRow != row)
                {
                    CommitEdit();
                }
                _editingRow = row;
                _editBuffer = typed;
            }
            else if (_editingRow == row && !focused && Event.current.type == EventType.Layout)
            {
                // On Layout, so the Repaint that follows lays out the same controls the commit
                // produced (a Reset link appearing, say).
                CommitEdit();
            }
        }

        /// <summary>A slider the mod asked to show as a percent of its range.</summary>
        private static bool IsPercent(Row row) => row.Kind == RowKind.Range && row.Setting.ShowRangeAsPercent == true;

        /// <summary>"40%": where the value (or the held thumb) sits in the range, as a whole percent.</summary>
        private string PercentText(Row row)
        {
            double min = Convert.ToDouble(row.Setting.AcceptableValueRange.Key, CultureInfo.InvariantCulture);
            double max = Convert.ToDouble(row.Setting.AcceptableValueRange.Value, CultureInfo.InvariantCulture);
            double value = _slideRow == row ? _slideValue : ToFloat(row.Setting.Get());
            double percent = max > min ? 100.0 * (value - min) / (max - min) : 0.0;
            return CountedLabel(string.Empty, (int)Math.Round(percent), 40, "%").text;
        }

        /// <summary>The value's text for the row's field, formatted again only when the value changes.</summary>
        private static string ShownValue(Row row)
        {
            object value = row.Setting.Get();
            if (!(value is ValueType) && !(value is string))
            {
                // A mod's own type may change inside without becoming a different object.
                return FormatValue(row, value);
            }
            if (row.ValueText == null || !Equals(value, row.ValueTextOf))
            {
                row.ValueText = FormatValue(row, value);
                row.ValueTextOf = value;
            }
            return row.ValueText;
        }

        private static string FormatValue(Row row) => FormatValue(row, row.Setting.Get());

        private static string FormatValue(Row row, object value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            if (row.Kind == RowKind.Converted && row.Setting.ObjToStr != null)
            {
                try
                {
                    return row.Setting.ObjToStr(value);
                }
                catch (Exception)
                {
                    return value.ToString();
                }
            }
            if (value is float f)
            {
                return f.ToString("0.#######", CultureInfo.InvariantCulture);
            }
            if (value is double d)
            {
                return d.ToString("0.##########", CultureInfo.InvariantCulture);
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        /// <summary>Writes the pending text edit, if there is one. Safe to call at any time.</summary>
        private void CommitEdit()
        {
            Row row = _editingRow;
            string text = _editBuffer;
            _editingRow = null;
            _editBuffer = null;
            bool percent = row != null && IsPercent(row);
            if (row == null || text == null || text == (percent ? PercentText(row) : FormatValue(row)))
            {
                return;
            }

            object parsed;
            Type type = row.Setting.SettingType;
            try
            {
                if (row.Kind == RowKind.Text)
                {
                    parsed = text;
                }
                else if (row.Kind == RowKind.Converted)
                {
                    parsed = row.Setting.StrToObj(text);
                }
                else
                {
                    string trimmed = text.Trim();
                    if (percent)
                    {
                        trimmed = trimmed.TrimEnd('%').TrimEnd();
                    }
                    double number = double.Parse(trimmed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
                    if (row.Kind == RowKind.Range)
                    {
                        double min = Convert.ToDouble(row.Setting.AcceptableValueRange.Key, CultureInfo.InvariantCulture);
                        double max = Convert.ToDouble(row.Setting.AcceptableValueRange.Value, CultureInfo.InvariantCulture);
                        if (percent)
                        {
                            // Typed as a percent of the range: 40 on a 0..2 slider is 0.8.
                            number = Math.Round(min + number / 100.0 * (max - min), 6);
                        }
                        number = Math.Max(Math.Min(min, max), Math.Min(Math.Max(min, max), number));
                    }
                    if (SettingsModel.IsWholeNumber(type))
                    {
                        number = Math.Round(number);
                    }
                    parsed = Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception)
            {
                SetStatus("\"" + text + "\" is not a valid value for " + row.Name.text + ".", true);
                return;
            }

            _model.RecordDepth++;
            try
            {
                _model.Write(row, parsed);
            }
            finally
            {
                _model.RecordDepth--;
            }
        }

        // ------------------------------------------------------------------ dropdown

        private void DrawDropdown(Row row)
        {
            object value = row.Setting.Get();
            int index = IndexOf(row.Options, value);
            GUIContent label = index >= 0 ? row.OptionLabels[index] : Cached(SettingsModel.OptionText(value));

            // Fixed width for the same reason as the text field: sizing by the label lets one long
            // option push the row off the page.
            Rect r = GUILayoutUtility.GetRect(label, _skin.Dropdown, W(_valueWidth));
            bool open = _popup != null && _popup.Row == row;
            if (GUI.Button(r, label, _skin.Dropdown))
            {
                if (open)
                {
                    ClosePopup();
                }
                else
                {
                    object[] options = row.Options;
                    OpenPopup(row, r, row.OptionLabels, index, i => _model.Write(row, options[i]));
                }
            }
            if (Event.current.type == EventType.Repaint)
            {
                if (Refined)
                {
                    DrawIcon(_skin.ChevronIcon, UMath.XMax(r) - U(10) - _skin.IconSize, r, open ? Skin.Accent : Skin.MutedColor, Skin.TextColor);
                }
                else
                {
                    _skin.KeyPlus.Draw(new Rect(UMath.XMax(r) - U(26), UMath.Y(r), U(18), UMath.Height(r)), ArrowLabel, false, false, false, false);
                }
            }
        }

        private static int IndexOf(object[] options, object value)
        {
            if (options == null)
            {
                return -1;
            }
            for (int i = 0; i < options.Length; i++)
            {
                if (Equals(options[i], value))
                {
                    return i;
                }
            }
            return -1;
        }

        private void OpenPopup(Row row, Rect anchor, GUIContent[] labels, int selected, Action<int> onPick)
        {
            CommitEdit();
            // SPT 5: GUIUtility.GUIToScreenPoint is an icall the loader can't resolve. The same mouse event seen here (inside the
            // window and scroll view) and at the top of OnGUI differs by exactly that offset.
            Vector2 local = Event.current.mousePosition;
            Vector2 topLeft = new Vector2 { x = UMath.X(anchor) + _screenMouse.x - local.x, y = UMath.Y(anchor) + _screenMouse.y - local.y };
            float itemHeight = _skin.PopupItem.CalcHeight(labels.Length > 0 ? labels[0] : GUIContent.none, UMath.Width(anchor));
            float height = UMath.Min(labels.Length * itemHeight + U(8), U(380));
            float width = UMath.Width(anchor);
            foreach (GUIContent l in labels)
            {
                width = UMath.Max(width, _skin.PopupItem.CalcSize(l).x + U(24));
            }
            width = UMath.Min(width, U(520));

            float y = topLeft.y + UMath.Height(anchor) + U(4);
            if (y + height > Screen.height)
            {
                y = UMath.Max(0f, topLeft.y - height - U(4));
            }
            float x = UMath.Min(topLeft.x, Screen.width - width);

            _popup = new PopupState
            {
                Row = row,
                Rect = new Rect(x, y, width, height),
                Labels = labels,
                Selected = selected,
                OnPick = onPick,
            };
            if (selected > 0)
            {
                _popup.Scroll = new Vector2 { x = 0f, y = UMath.Max(0f, selected * itemHeight - height / 2f) };
            }
        }

        private void ClosePopup()
        {
            if (_popup != null)
            {
                // The popup had the window focus; without this no window has it once it is gone.
                _focusWindow = true;
            }
            _popup = null;
        }

        private void HandlePopupOutsideClick(Event e)
        {
            if (_popup != null && e.type == EventType.MouseDown && !UMath.Contains(_popup.Rect, e.mousePosition))
            {
                ClosePopup();
                e.Use();
            }
        }

        private void DrawPopup(int id)
        {
            SwallowCaptureClick();
            PopupState popup = _popup;
            if (popup == null)
            {
                return;
            }
            if (!popup.Focused)
            {
                GUI.FocusWindow(PopupId);
                popup.Focused = true;
            }
            _model.RecordDepth++;
            try
            {
                GUILayout.BeginArea(new Rect(U(4), U(4), UMath.Width(popup.Rect) - U(8), UMath.Height(popup.Rect) - U(8)));
                popup.Scroll = GUILayout.BeginScrollView(popup.Scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, NoOptions);
                for (int i = 0; i < popup.Labels.Length; i++)
                {
                    bool picked = GUILayout.Button(popup.Labels[i], i == popup.Selected ? _skin.PopupItemActive : _skin.PopupItem, Expand);
                    if (Refined && !Tarkov && i == popup.Selected && Event.current.type == EventType.Repaint)
                    {
                        Rect item = GUILayoutUtility.GetLastRect();
                        DrawIcon(_skin.CheckIcon, UMath.XMax(item) - U(8) - _skin.IconSize, item, Skin.Accent, Skin.Accent);
                    }
                    if (picked)
                    {
                        ClosePopup();
                        popup.OnPick(i);
                        break;
                    }
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            catch (Exception exitGui) when (Il2CppErrors.IsExitGui(exitGui))
            {
                throw;
            }
            catch (Exception argument) when (Il2CppErrors.IsArgument(argument))
            {
            }
            finally
            {
                _model.RecordDepth--;
            }
        }

        // ------------------------------------------------------------------ flags

        private void DrawFlags(Row row)
        {
            Type type = row.Setting.SettingType;
            long current = Convert.ToInt64(row.Setting.Get(), CultureInfo.InvariantCulture);
            if (row.Options == null)
            {
                row.Options = Enum.GetValues(type).Cast<object>().Where(v => Convert.ToInt64(v, CultureInfo.InvariantCulture) != 0).ToArray();
                row.OptionLabels = row.Options.Select(o => new GUIContent(SettingsModel.OptionText(o))).ToArray();
            }

            float used = 0f;
            GUILayout.BeginVertical(NoOptions);
            GUILayout.BeginHorizontal(NoOptions);
            for (int i = 0; i < row.Options.Length; i++)
            {
                long bit = Convert.ToInt64(row.Options[i], CultureInfo.InvariantCulture);
                bool on = (current & bit) == bit;
                GUIStyle style = on ? _skin.ChipOn : _skin.Chip;
                float w = style.CalcSize(row.OptionLabels[i]).x + U(4);
                if (used > 0f && used + w > _valueWidth)
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal(NoOptions);
                    used = 0f;
                }
                used += w;
                if (GUILayout.Button(row.OptionLabels[i], style, NoExpand))
                {
                    long next = on ? current & ~bit : current | bit;
                    _model.Write(row, Enum.ToObject(type, next));
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        // ------------------------------------------------------------------ keybinds

        /// <summary>
        /// A field showing the bind as keycaps, Ctrl + H, with an unbind button beside it. The
        /// button's slot is kept even when there is nothing to unbind, so the fields line up.
        /// </summary>
        private void DrawKeybind(Row row)
        {
            if (Tarkov)
            {
                DrawTarkovKeybind(row);
                return;
            }
            object value = row.Setting.Get();
            bool capturing = _capturing == row;
            GUIContent[] caps = KeyCaps(row, value);

            GUILayout.BeginHorizontal(NoOptions);
            GUIStyle field = capturing ? _skin.KeyFieldActive : _skin.KeyField;
            Rect r = GUILayoutUtility.GetRect(U(120), field.fixedHeight, field, Expand);
            if (GUI.Button(r, KeyTip, field))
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
            if (caps.Length > 0 && !capturing && !row.IsMenuHotkey)
            {
                if (GlyphButton(UnbindLabel, UnbindBare, _skin.CloseIcon, _skin.IconButton))
                {
                    _model.Write(row, row.Kind == RowKind.Shortcut ? Hotkeys.Empty(row.Setting.SettingType) : KeyCode.None);
                }
            }
            else
            {
                GUILayout.Space(_skin.IconButton.fixedWidth + _skin.IconButton.margin.horizontal);
            }
            GUILayout.EndHorizontal();

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Rect inner = new Rect(UMath.X(r) + U(8), UMath.Y(r), UMath.Width(r) - U(16), UMath.Height(r));
            if (capturing)
            {
                _skin.KeyHintActive.Draw(inner, CaptureLabel, false, false, false, false);
                return;
            }
            if (caps.Length == 0)
            {
                _skin.KeyHint.Draw(inner, NotBoundLabel, false, false, false, false);
                return;
            }
            float x = UMath.X(inner);
            float h = _skin.Keycap.fixedHeight;
            float y = UMath.Y(r) + (UMath.Height(r) - h) / 2f;
            for (int i = 0; i < caps.Length; i++)
            {
                float w = _skin.Keycap.CalcSize(caps[i]).x;
                if (x + w > UMath.XMax(inner))
                {
                    break;
                }
                _skin.Keycap.Draw(new Rect(x, y, w, h), caps[i], false, false, false, false);
                x += w + U(4);
                if (i < caps.Length - 1)
                {
                    _skin.KeyPlus.Draw(new Rect(x, y, U(12), h), PlusLabel, false, false, false, false);
                    x += U(16);
                }
            }
        }

        /// <summary>The keycaps for a value, rebuilt only when the value changes.</summary>
        private static GUIContent[] KeyCaps(Row row, object value)
        {
            if (row.KeyCaps != null && Equals(row.KeyCapsValue, value))
            {
                return row.KeyCaps;
            }
            List<GUIContent> caps = new List<GUIContent>();
            if (Hotkeys.TryRead(value, out KeyCode shortcutMain, out KeyCode[] shortcutModifiers) && shortcutMain != KeyCode.None)
            {
                foreach (KeyCode modifier in shortcutModifiers)
                {
                    caps.Add(new GUIContent(KeyName(modifier)));
                }
                caps.Add(new GUIContent(KeyName(shortcutMain)));
            }
            else if (value is KeyCode key && key != KeyCode.None)
            {
                caps.Add(new GUIContent(KeyName(key)));
            }
            row.KeyCaps = caps.ToArray();
            row.KeyCapsValue = value;
            return row.KeyCaps;
        }

        private void StartCapture(Row row)
        {
            // Clicking a second keybind while one is listening: end the first properly, or the
            // hotkey override it saved would be saved again as "true" and F12 would stay ignored.
            CancelCapture();
            CommitEdit();
            ClosePopup();
            _capturing = row;
            _captureStarted = Time.realtimeSinceStartup;
            _capturePressed.Clear();
            // A button already held when listening starts is not a press.
            for (int i = 0; i < NativeMouse.Buttons.Length; i++)
            {
                _mouseWasDown[i] = NativeMouse.IsDown(NativeMouse.Buttons[i]);
            }
            // So pressing F12 to bind it does not also close the menu. Put back as found: a mod
            // may hold the override on for its own reasons.
            _hotkeyOverrideBefore = _stock.OverrideHotkey;
            _stock.OverrideHotkey = true;
            GUIUtility.keyboardControl = 0;
        }

        /// <summary>
        /// Esc closes an open dropdown first, then the menu, as the X button does (a pending text
        /// edit is kept), wherever the mouse is and whatever has focus. The press is tracked even
        /// while a key is being bound, where Esc cancels the capture instead, so letting go of it
        /// there does not also close the menu. Faded too: the game has the other keys then, but
        /// not Esc (see InputBlocker.SwallowEscape).
        /// </summary>
        private void HandleEscape()
        {
            bool down = Application.isFocused && EscapeKey.IsDown();
            bool pressed = down && !_escWasDown;
            _escWasDown = down;
            if (!pressed || IsCapturing || _stock.StockCapturingKey)
            {
                return;
            }
            if (_popup != null)
            {
                ClosePopup();
                return;
            }
            InputBlocker.SwallowEscape(0.5f);
            _stock.DisplayingWindow = false;
        }

        private void CancelCapture()
        {
            if (_capturing == null)
            {
                return;
            }
            _capturing = null;
            _capturePressed.Clear();
            _stock.OverrideHotkey = _hotkeyOverrideBefore;
        }

        /// <summary>
        /// Key capture runs from Update, where Unity's key state is reliable once per frame. Every
        /// key pressed while capturing is collected; the bind is made when the first of them is
        /// released. The main key is the last non-modifier pressed, the rest are modifiers. So
        /// Ctrl+H binds Ctrl+H whichever of the two you let go of first, which the stock capture
        /// gets wrong (letting go of Ctrl first binds Ctrl with H as the modifier).
        /// </summary>
        public void Update()
        {
            HandleEscape();
            if (_slideRow != null && !Application.isFocused)
            {
                // Alt-tabbed mid-drag: the release happens outside the game and no MouseUp ever
                // comes, so the drag ends here and the .cfg is saved.
                EndSlide();
            }
            ApplyRestingSlide();
            if (_capturing == null)
            {
                return;
            }
            if (Time.realtimeSinceStartup - _captureStarted < 0.1f)
            {
                return;
            }

            var input = UnityInput.Current;
            if (_keysToCheck == null)
            {
                _keysToCheck = input.SupportedKeyCodes.Where(k => k != KeyCode.None && k != KeyCode.Mouse0).ToArray();
            }

            bool ignoreF13 = _plugin.IgnoreF13.Value;
            foreach (KeyCode key in _keysToCheck)
            {
                // Overlays (NVIDIA FrameView, Steam, Discord) send phantom F13 presses, which
                // would be bound in place of the key the player pressed.
                if (ignoreF13 && key == KeyCode.F13)
                {
                    continue;
                }
                if (input.GetKeyDown(key) && !_capturePressed.Contains(key))
                {
                    _capturePressed.Add(key);
                }
            }
            // Mouse buttons from Windows too: Unity's Input did not see them for some players.
            for (int i = 0; i < NativeMouse.Buttons.Length; i++)
            {
                KeyCode button = NativeMouse.Buttons[i];
                bool down = NativeMouse.IsDown(button);
                if (down && !_mouseWasDown[i] && !_capturePressed.Contains(button))
                {
                    _capturePressed.Add(button);
                }
                _mouseWasDown[i] = down;
            }

            KeyCode released = KeyCode.None;
            foreach (KeyCode key in _capturePressed)
            {
                // Windows has the last word on the mouse buttons it reports.
                bool up = Array.IndexOf(NativeMouse.Buttons, key) >= 0
                    ? !NativeMouse.IsDown(key)
                    : input.GetKeyUp(key) || !input.GetKey(key);
                if (up)
                {
                    released = key;
                    break;
                }
            }
            if (released == KeyCode.None)
            {
                return;
            }

            Row row = _capturing;
            List<KeyCode> pressed = new List<KeyCode>(_capturePressed);
            CancelCapture();

            if (pressed.Count == 1 && pressed[0] == KeyCode.Escape)
            {
                SetStatus("Kept " + ShortcutText(row.Setting.Get()) + ".");
                return;
            }

            KeyCode main = pressed.LastOrDefault(k => Array.IndexOf(ModifierKeys, k) < 0);
            if (main == KeyCode.None)
            {
                main = pressed[pressed.Count - 1];
            }
            KeyCode[] modifiers = pressed.Where(k => k != main).ToArray();

            object value;
            if (row.Kind == RowKind.KeyCode)
            {
                if (row.Options != null && Array.IndexOf(row.Options, main) < 0)
                {
                    SetStatus(KeyName(main) + " is not one of the keys " + row.Name.text + " accepts.", true);
                    return;
                }
                value = main;
            }
            else
            {
                value = Hotkeys.Make(row.Setting.SettingType, main, modifiers);
            }

            _model.RecordDepth++;
            try
            {
                _model.Write(row, value);
            }
            finally
            {
                _model.RecordDepth--;
            }
            SetStatus(row.Name.text + " is now " + ShortcutText(value) + ".");
        }

        // ------------------------------------------------------------------ color

        private static readonly GUIContent SwatchOpenLabel = new GUIContent(string.Empty, "Click to change the color");
        private static readonly GUIContent SwatchCloseLabel = new GUIContent(string.Empty, "Click to close");

        private void DrawColor(Row row)
        {
            Color color = row.Setting.Get() is Color c ? c : UMath.ColorWhite;
            bool expanded = _expandedColors.Contains(row);
            float swatchH = Tarkov ? _skin.ControlH : U(30);
            GUILayout.BeginHorizontal(NoOptions);
            if (Tarkov)
            {
                GUILayout.FlexibleSpace();
            }
            // The swatch is the button that opens the channel sliders: it is what players click.
            Rect swatch = GUILayoutUtility.GetRect(U(40), swatchH, Opts(Opt.Size, U(40), swatchH));
            if (GUI.Button(swatch, expanded ? SwatchCloseLabel : SwatchOpenLabel, GUIStyle.none))
            {
                if (!_expandedColors.Remove(row))
                {
                    _expandedColors.Add(row);
                }
                expanded = !expanded;
            }
            if (Event.current.type == EventType.Repaint)
            {
                if (Tarkov)
                {
                    float slim = UMath.Round((UMath.Height(swatch) - U(18)) / 2f);
                    swatch = new Rect(UMath.X(swatch), UMath.Y(swatch) + slim, UMath.Width(swatch), UMath.Height(swatch) - slim * 2f);
                }
                float edge = expanded ? UMath.Max(2f, U(2)) : 1f;
                Color border = expanded ? Skin.Accent : UMath.Contains(swatch, Event.current.mousePosition) ? Skin.InputHoverBorder : Skin.InputBorder;
                Rect inside = new Rect(UMath.X(swatch) + edge, UMath.Y(swatch) + edge, UMath.Width(swatch) - edge * 2, UMath.Height(swatch) - edge * 2);
                Color solid = new Color { r = color.r, g = color.g, b = color.b, a = 1f };
                if (Refined)
                {
                    _skin.Tint(_skin.Swatch, swatch, border);
                    _skin.Tint(_skin.Swatch, inside, solid);
                }
                else
                {
                    _skin.Fill(swatch, border);
                    _skin.Fill(inside, solid);
                }
            }
            GUILayout.Space(U(6));

            if (row.ValueText == null || !(row.ValueTextOf is Color shownColor) || UMath.Neq(shownColor, color))
            {
                row.ValueText = "#" + ColorUtility.ToHtmlStringRGBA(color);
                row.ValueTextOf = color;
            }
            string hex = row.ValueText;
            bool focused = _focusedName == row.ControlName;
            string shown = focused && _colorEditRow == row ? _colorEditBuffer : hex;
            GUI.SetNextControlName(row.ControlName);
            string typed = GUILayout.TextField(shown, _skin.TextField, Tarkov ? W(_skin.T(112)) : Expand);
            if (typed != shown)
            {
                _colorEditRow = row;
                _colorEditBuffer = typed;
                string candidate = typed.StartsWith("#", StringComparison.Ordinal) ? typed : "#" + typed;
                if ((candidate.Length == 7 || candidate.Length == 9) && ColorUtility.TryParseHtmlString(candidate, out Color parsed))
                {
                    _model.Write(row, parsed);
                }
            }
            else if (!focused && _colorEditRow == row)
            {
                _colorEditRow = null;
            }
            GUILayout.EndHorizontal();

            if (expanded)
            {
                Color next = color;
                next.r = ChannelSlider("R", color.r);
                next.g = ChannelSlider("G", color.g);
                next.b = ChannelSlider("B", color.b);
                next.a = ChannelSlider("A", color.a);
                if (UMath.Neq(next, color))
                {
                    _model.Write(row, next);
                }
            }
        }

        private float ChannelSlider(string label, float value)
        {
            GUILayout.BeginHorizontal(NoOptions);
            GUILayout.Label(Cached(label), _skin.Small, W(U(16)));
            Rect r = GUILayoutUtility.GetRect(U(60), U(30), _skin.Slider, Expand);
            if (Event.current.type == EventType.Repaint)
            {
                float thumb = _skin.SliderThumb.fixedWidth;
                Rect track = new Rect(UMath.X(r) + thumb / 2f, UMath.Y(r) + (UMath.Height(r) - _skin.TrackH) / 2f, UMath.Width(r) - thumb, _skin.TrackH);
                _skin.SliderTrack.Draw(track, false, false, false, false);
                _skin.SliderFill.Draw(new Rect(UMath.X(track), UMath.Y(track), UMath.Max(_skin.TrackH, UMath.Width(track) * value), UMath.Height(track)), false, false, false, false);
            }
            float v = GUI.HorizontalSlider(r, value, 0f, 1f, _skin.Slider, _skin.SliderThumb);
            GUILayout.Label(CountLabel(UMath.RoundToInt(v * 255f)), _skin.Small, W(U(32)));
            GUILayout.EndHorizontal();
            // Only snap to 1/255 when the slider moved; snapping an untouched 0.3 would write the
            // setting on every frame the sliders are open.
            return UMath.Approximately(v, value) ? value : UMath.Round(v * 255f) / 255f;
        }
    }
}
