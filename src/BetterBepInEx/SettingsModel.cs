using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using ConfigurationManager;
using BetterBepInEx.Core;
using UnityEngine;

namespace BetterBepInEx
{
    // The game's interop assemblies have global-namespace types with these names; an alias
    // inside the namespace takes precedence over them.
    using SearchQuery = BetterBepInEx.Core.SearchQuery;

    /// <summary>How a row's value is drawn. Decided once, when the list is built.</summary>
    internal enum RowKind
    {
        Bool,
        Range,
        Number,
        Text,
        Converted,
        Enum,
        Flags,
        List,
        Shortcut,
        KeyCode,
        Color,

        /// <summary>
        /// Drawn by the stock drawer: CustomDrawer and CustomHotkeyDrawer callbacks, vectors,
        /// quaternions, types a mod registered a drawer for, and anything unknown.
        /// </summary>
        Stock,
    }

    internal sealed class Row
    {
        public SettingEntryBase Setting;

        /// <summary>The config entry behind the setting; null for the stock debug-only property rows.</summary>
        public ConfigEntryBase Entry;

        public Page Page;
        public string Section;
        public RowKind Kind;

        /// <summary>The name with the description as its tooltip, for when descriptions are not printed.</summary>
        public GUIContent Name;

        /// <summary>The name alone, for when the description is printed under it.</summary>
        public GUIContent NamePlain;

        /// <summary>The Reset link with "Back to (default)" as its tooltip, made on first draw.</summary>
        public GUIContent ResetLabel;

        /// <summary>The keycaps last drawn for a keybind row, and the value they were made from.</summary>
        public GUIContent[] KeyCaps;
        public object KeyCapsValue;

        public string Description;
        public GUIContent DescriptionContent;

        /// <summary>IMGUI control name for this row's text field, so focus can be checked by row.</summary>
        public string ControlName;
        public string Haystack;
        public bool IsChanged;
        public bool IsAdvanced;

        /// <summary>
        /// Hidden by its author: Browsable = false on the entry, or [Browsable(false)] on the
        /// plugin. Shown only with "Show hidden", tagged, and left out of counts and conflicts
        /// otherwise.
        /// </summary>
        public bool IsHidden;
        public bool IsReadOnly;
        public bool CanReset;

        /// <summary>
        /// The key that opens this menu. BepInEx's default for it is F1, but SPT ships it as F12, so
        /// it never counts as changed and is never reset or unbound: either would leave the player
        /// with a menu that no longer opens on the key they know.
        /// </summary>
        public bool IsMenuHotkey;
        public object[] Options;
        public GUIContent[] OptionLabels;

        /// <summary>The value as of the last change this model saw, so the next change knows what it replaced.</summary>
        public object LastValue;

        /// <summary>
        /// The value's text as the row's field shows it, and the value it was made from. Formatting
        /// a number allocates a string, and the field is drawn several times a frame.
        /// </summary>
        public string ValueText;
        public object ValueTextOf;

        private string _defaultSerialized;

        /// <summary>
        /// The default this row shows, resets to and counts "changed" against. A mod can give the
        /// menu its own default (ConfigurationManagerAttributes.DefaultValue or [DefaultValue]) that
        /// differs from the one it bound the entry with, or is the wrong type (1 for a float). Using
        /// the entry's default for one and the mod's for the others listed settings as changed while
        /// offering to reset them to the value they already had.
        /// </summary>
        public object Default;

        public void InitDefault()
        {
            Default = EffectiveDefault(Setting, Entry);
            _defaultSerialized = null;
            if (Entry != null && Default != null && Entry.SettingType.IsInstanceOfType(Default))
            {
                try
                {
                    _defaultSerialized = TomlTypeConverter.ConvertToString(Default, Entry.SettingType);
                }
                catch (Exception)
                {
                    _defaultSerialized = null;
                }
            }
            LastValue = Setting.Get();
            RefreshChanged();
        }

        /// <summary>The menu's default, converted to the setting's type; the entry's own if it cannot be.</summary>
        internal static object EffectiveDefault(SettingEntryBase setting, ConfigEntryBase entry)
        {
            object def = setting.DefaultValue;
            Type type = setting.SettingType;
            if (def == null || type.IsInstanceOfType(def))
            {
                return def;
            }
            try
            {
                if (def is string s && TomlTypeConverter.CanConvert(type))
                {
                    return TomlTypeConverter.ConvertToValue(s, type);
                }
                if (type.IsEnum)
                {
                    return def is string name ? Enum.Parse(type, name, true) : Enum.ToObject(type, Convert.ToInt64(def));
                }
                if (def is IConvertible && (type.IsPrimitive || type == typeof(decimal)))
                {
                    return Convert.ChangeType(def, type, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch (Exception)
            {
                // Falls through to the entry's own default.
            }
            return entry != null ? entry.DefaultValue : def;
        }

        public void RefreshChanged()
        {
            if (IsMenuHotkey)
            {
                IsChanged = false;
                return;
            }
            object def = Default;
            if (def == null && !Setting.SettingType.IsClass)
            {
                IsChanged = false;
                return;
            }
            if (Entry != null && _defaultSerialized != null)
            {
                // Text alone can differ for equal values: a keybind bound with
                // new KeyboardShortcut(KeyCode.None) keeps KeyboardShortcut.Empty as its value
                // (BepInEx skips setting an equal value), which writes "" while the default writes "None".
                IsChanged = Entry.GetSerializedValue() != _defaultSerialized && !Equals(Setting.Get(), def);
            }
            else
            {
                IsChanged = !Equals(Setting.Get(), def);
            }
        }
    }

    internal sealed class Section
    {
        public string Name;
        public GUIContent Label;
        public readonly List<Row> Rows = new List<Row>();

        /// <summary>
        /// The section at the end of a page that holds every setting its mod hides, whatever
        /// section the mod put it in, so a hidden setting never sits among the ones meant to be changed.
        /// </summary>
        public bool IsHiddenGroup;

        /// <summary>What the note under a hidden group's heading keeps its measured height under.</summary>
        public readonly object NoteKey = new object();
    }

    internal sealed class Page
    {
        public string Guid;
        public string DisplayName;
        public string OriginalName;
        public string SortKey;
        public string Version;
        public string Author;
        private string _authorUpper;

        /// <summary>The author as the mods list heads a group with it, made once.</summary>
        public string AuthorUpper => _authorUpper ?? (_authorUpper = Author?.ToUpperInvariant());
        public string Website;
        public PluginInfo Plugin;
        public readonly List<Section> Sections = new List<Section>();
        public readonly List<Row> Rows = new List<Row>();
        public int ChangedCount;
        public int VisibleCount;

        /// <summary>A loaded plugin with no config entries at all; listed only with "Show hidden".</summary>
        public bool HasNoSettings;

        /// <summary>Every row is hidden, or there are none: the page is in the sidebar only with "Show hidden".</summary>
        public bool IsHidden;
        public GUIContent SidebarLabel;

        /// <summary>Lower-cased names for the sidebar's filter box, made on first use.</summary>
        public string SidebarHaystack;
        public GUIContent Title;
        public GUIContent Subtitle;
    }

    /// <summary>
    /// The menu's view of every setting. Built once while the game loads and kept; rebuilt only
    /// when the set of settings changes (see StockManager.Signature). Values are kept current
    /// through each config file's SettingChanged event, open or closed. Tracks which settings
    /// differ from their default, which keybinds collide, and the undo history.
    /// </summary>
    internal sealed class SettingsModel
    {
        public readonly List<Page> Pages = new List<Page>();
        public readonly Dictionary<string, Page> PagesByGuid = new Dictionary<string, Page>();
        public readonly List<Row> AllRows = new List<Row>();
        public readonly UndoHistory<Row> History = new UndoHistory<Row>();

        /// <summary>Rows that share a keybind with at least one other row, mapped to the others.</summary>
        public readonly Dictionary<Row, List<Row>> Conflicts = new Dictionary<Row, List<Row>>();

        public readonly List<List<Row>> ConflictGroups = new List<List<Row>>();
        public readonly List<Row> KeybindRows = new List<Row>();
        public readonly List<Row> ChangedRows = new List<Row>();
        public int ChangedCount;

        private readonly Dictionary<ConfigEntryBase, Row> _rowsByEntry = new Dictionary<ConfigEntryBase, Row>();
        private readonly HashSet<ConfigFile> _watched = new HashSet<ConfigFile>();

        /// <summary>
        /// Entries saved in a config file but never listed anywhere, not even with Show advanced:
        /// the menu has its own control for them.
        /// </summary>
        public readonly HashSet<ConfigEntryBase> Unlisted = new HashSet<ConfigEntryBase>();

        public const string HiddenSectionName = "HIDDEN BY THE MOD'S AUTHOR";
        private readonly StockManager _stock;
        private bool _countsDirty = true;
        private bool _keybindsDirty = true;

        /// <summary>
        /// Changes are only recorded for undo while this is above zero: while the menu is drawing
        /// (so a control, or a mod's own drawer, made the change) or during a menu operation such
        /// as pasting settings. A mod that writes its own config on a timer stays out of the history.
        /// </summary>
        public int RecordDepth;

        /// <summary>Goes up whenever the rows, what changed, or the keybinds were worked out again.</summary>
        public int Version;

        public bool Suppress;

        public SettingsModel(StockManager stock)
        {
            _stock = stock;
        }

        /// <summary>Pages that only "Show hidden" lists.</summary>
        public int HiddenPageCount;

        public void Build(IEnumerable<SettingEntryBase> settings, IEnumerable<SettingEntryBase> extra, IEnumerable<PluginInfo> withoutSettings)
        {
            Pages.Clear();
            PagesByGuid.Clear();
            AllRows.Clear();
            _rowsByEntry.Clear();
            // The rows undo points at are being replaced, so their history goes with them. This
            // only happens when the set of settings changed, not on every open.
            History.Clear();

            HashSet<SettingEntryBase> extras = new HashSet<SettingEntryBase>(extra);
            foreach (SettingEntryBase setting in settings.Concat(extras))
            {
                if (setting == null || setting.PluginInfo == null || Unlisted.Contains(_stock.EntryOf(setting)))
                {
                    continue;
                }
                Page page = PageFor(setting.PluginInfo, setting.PluginInstance);
                Row row = MakeRow(setting, page);
                row.IsHidden = setting.Browsable == false
                               || setting.PluginInstance?.Instance != null && StockManager.IsHidden(setting.PluginInstance.Instance.GetType());
                if (extras.Contains(setting))
                {
                    // The only extra row is the stock menu's own hotkey; see Row.IsMenuHotkey.
                    row.IsMenuHotkey = true;
                    row.CanReset = false;
                    row.RefreshChanged();
                }
                page.Rows.Add(row);
                AllRows.Add(row);
                if (row.Entry != null)
                {
                    _rowsByEntry[row.Entry] = row;
                    Watch(row.Entry.ConfigFile);
                }
            }

            foreach (Page page in Pages)
            {
                // Sections keep the order the mod bound them in, as the stock menu does; settings
                // within a section follow the mod's Order, then their name. Hidden settings leave
                // their section for one of their own at the end (see Section.IsHiddenGroup).
                List<string> sectionOrder = page.Rows.Where(r => !r.IsHidden).Select(r => r.Section).Distinct().ToList();
                foreach (string name in sectionOrder)
                {
                    Section section = new Section { Name = name, Label = new GUIContent((IsOwn(page) ? MenuLang.T(name) : name).ToUpperInvariant()) };
                    section.Rows.AddRange(page.Rows
                        .Where(r => !r.IsHidden && r.Section == name)
                        .OrderByDescending(r => r.Setting.Order)
                        .ThenBy(r => r.Name.text, StringComparer.OrdinalIgnoreCase));
                    page.Sections.Add(section);
                }
                if (page.Rows.Any(r => r.IsHidden))
                {
                    Section hidden = new Section { Name = HiddenSectionName, Label = new GUIContent(MenuLang.T(HiddenSectionName)), IsHiddenGroup = true };
                    // Still in the mod's section order, the way the sections above are.
                    foreach (IGrouping<string, Row> group in page.Rows.Where(r => r.IsHidden).GroupBy(r => r.Section))
                    {
                        hidden.Rows.AddRange(group
                            .OrderByDescending(r => r.Setting.Order)
                            .ThenBy(r => r.Name.text, StringComparer.OrdinalIgnoreCase));
                    }
                    page.Sections.Add(hidden);
                }
                page.Rows.Clear();
                foreach (Section section in page.Sections)
                {
                    page.Rows.AddRange(section.Rows);
                }
            }

            foreach (PluginInfo plugin in withoutSettings)
            {
                if (plugin != null && plugin.Metadata != null)
                {
                    PageFor(plugin.Metadata, plugin).HasNoSettings = true;
                }
            }

            HiddenPageCount = 0;
            foreach (Page page in Pages)
            {
                page.IsHidden = page.HasNoSettings || page.Rows.All(r => r.IsHidden);
                if (page.IsHidden)
                {
                    HiddenPageCount++;
                }
            }

            Pages.Sort((a, b) => string.CompareOrdinal(a.SortKey, b.SortKey));
            Version++;
            _countsDirty = true;
            _keybindsDirty = true;
        }

        private Page PageFor(BepInPlugin info, PluginInfo plugin)
        {
            if (PagesByGuid.TryGetValue(info.GUID, out Page page))
            {
                return page;
            }

            string display = DisplayNames.Pretty(info.Name, info.GUID);
            page = new Page
            {
                Guid = info.GUID,
                DisplayName = display,
                OriginalName = info.Name ?? string.Empty,
                SortKey = DisplayNames.SortKey(display),
                Version = info.Version == null ? string.Empty : info.Version.ToString(),
                Author = DisplayNames.AuthorFromGuid(info.GUID) ?? DisplayNames.AuthorFromName(info.Name),
                Plugin = plugin,
                Website = WebsiteOf(plugin),
            };
            page.Title = new GUIContent(display);
            page.Subtitle = new GUIContent("v" + page.Version + (page.Author != null ? "  \u00B7  " + page.Author : string.Empty) + "  \u00B7  " + info.GUID);
            page.SidebarLabel = new GUIContent(display);
            PagesByGuid[info.GUID] = page;
            Pages.Add(page);
            return page;
        }

        /// <summary>This menu's own page: the only mod whose settings a language add-on translates.</summary>
        private static bool IsOwn(Page page) => page.Guid == BetterBepInExPlugin.PluginGuid;

        private Row MakeRow(SettingEntryBase setting, Page page)
        {
            ConfigEntryBase entry = _stock.EntryOf(setting);
            string name = (setting.DispName ?? string.Empty).TrimStart('!');
            string section = setting.Category ?? string.Empty;
            string description = setting.Description;
            string english = null;
            if (IsOwn(page))
            {
                // The .cfg keeps the English names; search finds a setting by either.
                english = SearchQuery.Haystack(name, description);
                name = MenuLang.T(name);
                description = MenuLang.T(description);
            }
            Row row = new Row
            {
                Setting = setting,
                Entry = entry,
                Page = page,
                Section = section,
                Name = new GUIContent(name, description),
                NamePlain = new GUIContent(name),
                Description = string.IsNullOrEmpty(description) ? null : description.Trim(),
                ControlName = "bbeRow" + AllRows.Count,
                IsAdvanced = setting.IsAdvanced == true,
                IsReadOnly = setting.ReadOnly == true,
            };
            row.CanReset = !setting.HideDefaultButton && (setting.DefaultValue != null || setting.SettingType.IsClass)
                           && !row.IsReadOnly;
            row.DescriptionContent = row.Description == null ? null : new GUIContent(row.Description);
            row.Haystack = SearchQuery.Haystack(page.DisplayName, page.OriginalName, page.Guid, page.Author, section, name, description, english);
            row.Kind = Classify(setting, row);
            row.InitDefault();
            return row;
        }

        private RowKind Classify(SettingEntryBase setting, Row row)
        {
            Type type = setting.SettingType;
            if (setting.CustomDrawer != null || setting.CustomHotkeyDrawer != null)
            {
                return RowKind.Stock;
            }
            if (type == typeof(bool))
            {
                return RowKind.Bool;
            }
            if (Hotkeys.IsShortcutType(type))
            {
                return RowKind.Shortcut;
            }
            if (type == typeof(KeyCode))
            {
                if (setting.AcceptableValues != null && setting.AcceptableValues.Length > 0)
                {
                    row.Options = setting.AcceptableValues;
                }
                return RowKind.KeyCode;
            }
            if (setting.AcceptableValueRange.Key != null && IsNumber(type))
            {
                return RowKind.Range;
            }
            if (setting.AcceptableValues != null && setting.AcceptableValues.Length > 0
                && type.IsInstanceOfType(setting.AcceptableValues.FirstOrDefault(v => v != null)))
            {
                SetOptions(row, setting.AcceptableValues);
                return RowKind.List;
            }
            if (type.IsEnum)
            {
                if (type.GetCustomAttributes(typeof(FlagsAttribute), false).Length > 0)
                {
                    return RowKind.Flags;
                }
                SetOptions(row, Enum.GetValues(type).Cast<object>().ToArray());
                return RowKind.Enum;
            }
            if (type == typeof(Color))
            {
                return RowKind.Color;
            }
            if (type == typeof(string))
            {
                return RowKind.Text;
            }
            if (IsNumber(type))
            {
                return RowKind.Number;
            }
            if (_stock.HasStockHandler(type))
            {
                return RowKind.Stock;
            }
            if (setting.ObjToStr != null && setting.StrToObj != null)
            {
                return RowKind.Converted;
            }
            return RowKind.Stock;
        }

        private static void SetOptions(Row row, object[] options)
        {
            row.Options = options;
            row.OptionLabels = options.Select(o => new GUIContent(OptionText(o))).ToArray();
        }

        /// <summary>Enum values show their [Description] if they have one, otherwise a spaced-out name.</summary>
        public static string OptionText(object value)
        {
            if (value == null)
            {
                return MenuLang.T("(none)");
            }
            if (value is Enum)
            {
                System.Reflection.MemberInfo member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
                if (member != null
                    && member.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
                        .FirstOrDefault() is System.ComponentModel.DescriptionAttribute description)
                {
                    return value.GetType().Assembly == typeof(SettingsModel).Assembly ? MenuLang.T(description.Description) : description.Description;
                }
                return SpaceOut(value.ToString());
            }
            return value.ToString();
        }

        private static string SpaceOut(string s)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_')
                {
                    sb.Append(' ');
                    continue;
                }
                if (i > 0 && char.IsUpper(c) && char.IsLower(s[i - 1]))
                {
                    sb.Append(' ');
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static bool IsNumber(Type type)
        {
            return type == typeof(int) || type == typeof(float) || type == typeof(double) || type == typeof(long)
                   || type == typeof(short) || type == typeof(byte) || type == typeof(uint) || type == typeof(ulong)
                   || type == typeof(ushort) || type == typeof(sbyte) || type == typeof(decimal);
        }

        public static bool IsWholeNumber(Type type)
        {
            return IsNumber(type) && type != typeof(float) && type != typeof(double) && type != typeof(decimal);
        }

        /// <summary>Per DLL path, so the version info is read once per session and not on every open.</summary>
        private static readonly Dictionary<string, string> WebsiteCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static string WebsiteOf(PluginInfo plugin)
        {
            string location = plugin?.Location;
            if (string.IsNullOrEmpty(location))
            {
                return null;
            }
            if (WebsiteCache.TryGetValue(location, out string cached))
            {
                return cached;
            }

            // The same rule as the stock menu: the first well formed absolute URL among the DLL's
            // version-info strings.
            string found = null;
            try
            {
                if (File.Exists(location))
                {
                    FileVersionInfo v = FileVersionInfo.GetVersionInfo(location);
                    foreach (string s in new[] { v.CompanyName, v.FileDescription, v.Comments, v.LegalCopyright, v.LegalTrademarks })
                    {
                        if (!string.IsNullOrEmpty(s) && Uri.IsWellFormedUriString(s, UriKind.Absolute))
                        {
                            found = s;
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            WebsiteCache[location] = found;
            return found;
        }

        private void Watch(ConfigFile file)
        {
            if (file != null && _watched.Add(file))
            {
                file.SettingChanged += OnSettingChanged;
            }
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (e == null || e.ChangedSetting == null || !_rowsByEntry.TryGetValue(e.ChangedSetting, out Row row))
            {
                return;
            }
            object now = row.Setting.Get();
            if (RecordDepth > 0 && !Suppress)
            {
                History.Record(row, row.LastValue, now, Time.realtimeSinceStartup, row.Name.text);
            }
            row.LastValue = now;
            row.RefreshChanged();
            _countsDirty = true;
            if (row.Kind == RowKind.Shortcut || row.Kind == RowKind.KeyCode)
            {
                _keybindsDirty = true;
            }
        }

        /// <summary>
        /// Rows without a config entry (the stock debug rows) raise no event, so the menu calls
        /// this after drawing one.
        /// </summary>
        public void Touch(Row row)
        {
            bool was = row.IsChanged;
            row.RefreshChanged();
            if (was != row.IsChanged)
            {
                _countsDirty = true;
            }
        }

        private bool _countedHidden;

        /// <summary>
        /// Recounts what changed and rebuilds the keybind list when something did. Hidden rows
        /// count only while they are shown, so a mod's private window position does not turn up
        /// as a "changed setting" or a key conflict nobody can see.
        /// </summary>
        public void RefreshIfDirty(bool showHidden)
        {
            if (showHidden != _countedHidden)
            {
                _countedHidden = showHidden;
                _countsDirty = true;
                _keybindsDirty = true;
            }
            if (_countsDirty)
            {
                _countsDirty = false;
                _previousChanged.Clear();
                _previousChanged.AddRange(ChangedRows);
                ChangedCount = 0;
                ChangedRows.Clear();
                foreach (Page page in Pages)
                {
                    page.ChangedCount = 0;
                    page.VisibleCount = 0;
                    foreach (Row row in page.Rows)
                    {
                        if (row.IsHidden && !showHidden)
                        {
                            continue;
                        }
                        if (row.IsChanged)
                        {
                            page.ChangedCount++;
                            ChangedRows.Add(row);
                        }
                        if (showHidden || !row.IsAdvanced)
                        {
                            page.VisibleCount++;
                        }
                    }
                    ChangedCount += page.ChangedCount;
                }
                // Lists are rebuilt only when what they could show changed: a mod writing one of
                // its settings every frame must not rebuild the open list every frame.
                if (!SameRows(_previousChanged, ChangedRows))
                {
                    Version++;
                }
            }
            if (_keybindsDirty)
            {
                _keybindsDirty = false;
                _previousKeybinds.Clear();
                AppendKeybindShape(_previousKeybinds);
                RebuildKeybinds(showHidden);
                _currentKeybinds.Clear();
                AppendKeybindShape(_currentKeybinds);
                KeybindsVersion++;
                // A conflict heading names its key, which may have changed with the same rows.
                if (ConflictGroups.Count > 0 || !SameRows(_previousKeybinds, _currentKeybinds))
                {
                    Version++;
                }
            }
        }

        /// <summary>Goes up each time the keybinds are worked out again: the conflict lists are new objects then.</summary>
        public int KeybindsVersion;

        private readonly List<Row> _previousChanged = new List<Row>();
        private readonly List<Row> _previousKeybinds = new List<Row>();
        private readonly List<Row> _currentKeybinds = new List<Row>();

        /// <summary>The keybind rows, then each conflict group after a null: enough to tell whether anything shown moved.</summary>
        private void AppendKeybindShape(List<Row> into)
        {
            into.AddRange(KeybindRows);
            foreach (List<Row> group in ConflictGroups)
            {
                into.Add(null);
                into.AddRange(group);
            }
        }

        private static bool SameRows(List<Row> a, List<Row> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        public void MarkCountsDirty() => _countsDirty = true;

        private void RebuildKeybinds(bool showHidden)
        {
            KeybindRows.Clear();
            Conflicts.Clear();
            ConflictGroups.Clear();

            List<HotkeyConflicts.Binding<Row>> bindings = new List<HotkeyConflicts.Binding<Row>>();
            foreach (Row row in AllRows)
            {
                if (row.IsHidden && !showHidden)
                {
                    continue;
                }
                if (row.Kind != RowKind.Shortcut && row.Kind != RowKind.KeyCode
                    && !Hotkeys.IsShortcutType(row.Setting.SettingType) && row.Setting.SettingType != typeof(KeyCode))
                {
                    continue;
                }
                KeybindRows.Add(row);
                object value = row.Setting.Get();
                if (Hotkeys.TryRead(value, out KeyCode mainKey, out KeyCode[] modifiers))
                {
                    bindings.Add(new HotkeyConflicts.Binding<Row>
                    {
                        Owner = row,
                        MainKey = (int)mainKey,
                        Modifiers = modifiers.Select(k => (int)k).ToArray(),
                    });
                }
                else if (value is KeyCode key)
                {
                    bindings.Add(new HotkeyConflicts.Binding<Row> { Owner = row, MainKey = (int)key, Modifiers = new int[0] });
                }
            }

            foreach (List<HotkeyConflicts.Binding<Row>> group in HotkeyConflicts.Find(bindings))
            {
                List<Row> rows = group.Select(b => b.Owner).ToList();
                ConflictGroups.Add(rows);
                foreach (Row row in rows)
                {
                    Conflicts[row] = rows.Where(r => r != row).ToList();
                }
            }
        }

        /// <summary>Writes values back for undo, redo or reset, as one undo step when grouped.</summary>
        public void Write(Row row, object value)
        {
            if (row.IsReadOnly)
            {
                return;
            }
            try
            {
                row.Setting.Set(value);
            }
            catch (Exception e)
            {
                BetterBepInExPlugin.Logger.LogWarning("Could not set " + row.Page.DisplayName + " / " + row.Name.text + ": " + e.Message);
            }
            if (row.Entry == null)
            {
                Touch(row);
            }
        }

        public bool Undo(out string label) => Apply(History.Undo(out label));

        public bool Redo(out string label) => Apply(History.Redo(out label));

        private bool Apply(List<KeyValuePair<Row, object>> writes)
        {
            if (writes == null)
            {
                return false;
            }
            Suppress = true;
            try
            {
                foreach (KeyValuePair<Row, object> w in writes)
                {
                    Write(w.Key, w.Value);
                }
            }
            finally
            {
                Suppress = false;
            }
            return true;
        }
    }
}
