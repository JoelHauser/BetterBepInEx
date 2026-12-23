using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BetterBepInEx.Core
{
    /// <summary>
    /// The menu's language. The English text in the code is also the key: a language add-on is a
    /// text file of "en:" lines, each followed by its "tr:" line, and whatever it leaves out stays
    /// English. With no file loaded every call hands back the text it was given.
    ///
    /// A language's plural forms are separated by '|' on one tr line, in the order one, few, many
    /// for Russian and its relatives, else one, other.
    /// </summary>
    public sealed class MenuLangFile
    {
        public string Code = string.Empty;
        public string Name = string.Empty;
        public string Path;
        public readonly Dictionary<string, string> Texts = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Lines that could not be used, for the log.</summary>
        public readonly List<string> Problems = new List<string>();

        public static MenuLangFile Parse(IEnumerable<string> lines)
        {
            MenuLangFile file = new MenuLangFile();
            string english = null;
            int number = 0;
            foreach (string raw in lines)
            {
                number++;
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                int colon = line.IndexOf(':');
                string key = colon < 0 ? string.Empty : line.Substring(0, colon).Trim();
                string value = colon < 0 ? string.Empty : line.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "language":
                        file.Name = value;
                        break;
                    case "code":
                        file.Code = value.ToLowerInvariant();
                        break;
                    case "en":
                        english = value;
                        break;
                    case "tr":
                        if (string.IsNullOrEmpty(english))
                        {
                            file.Problems.Add("line " + number + ": a tr line with no en line above it");
                        }
                        else if (value.Length > 0)
                        {
                            file.Texts[english] = value;
                        }
                        english = null;
                        break;
                    default:
                        file.Problems.Add("line " + number + ": not an en: or tr: line");
                        break;
                }
            }
            return file;
        }
    }

    public static class MenuLang
    {
        public const string Auto = "Auto";
        public const string English = "English";

        private static MenuLangFile _file;

        public static void Use(MenuLangFile file)
        {
            _file = file;
        }

        /// <summary>Every readable language file in the folders, the first of each name.</summary>
        public static List<MenuLangFile> Find(IEnumerable<string> folders, Action<string> warn)
        {
            List<MenuLangFile> found = new List<MenuLangFile>();
            foreach (string folder in folders)
            {
                try
                {
                    if (!Directory.Exists(folder))
                    {
                        continue;
                    }
                    string[] paths = Directory.GetFiles(folder, "*.txt");
                    Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
                    foreach (string path in paths)
                    {
                        MenuLangFile file = MenuLangFile.Parse(File.ReadAllLines(path));
                        file.Path = path;
                        if (file.Name.Length == 0 || file.Texts.Count == 0)
                        {
                            warn(path + " is not a language file: it needs a language: line and translations.");
                            continue;
                        }
                        if (file.Problems.Count > 0)
                        {
                            warn(path + ": " + string.Join("; ", file.Problems.ToArray()));
                        }
                        if (file.Name != Auto && file.Name != English && !found.Exists(f => f.Name == file.Name))
                        {
                            found.Add(file);
                        }
                    }
                }
                catch (Exception e)
                {
                    warn("Could not read the language files in " + folder + ": " + e.Message);
                }
            }
            return found;
        }

        /// <summary>
        /// The file for the Language setting, or null for English. Auto takes the add-on that
        /// matches Windows, else the first: whoever installs one wants it used.
        /// </summary>
        public static MenuLangFile Choose(List<MenuLangFile> files, string setting, string systemCode)
        {
            if (setting == English || files.Count == 0)
            {
                return null;
            }
            return files.Find(f => f.Name == setting)
                   ?? files.Find(f => f.Code.Length > 0 && string.Equals(f.Code, systemCode, StringComparison.OrdinalIgnoreCase))
                   ?? files[0];
        }

        /// <summary>The text in the menu's language. Makes no garbage, so it can be called while drawing.</summary>
        public static string T(string english)
        {
            return _file != null && english != null && _file.Texts.TryGetValue(english, out string text) ? text : english;
        }

        /// <summary>T for text with spaces around it that set it off from a number; the file holds it without them.</summary>
        public static string Padded(string english)
        {
            if (_file == null || string.IsNullOrEmpty(english))
            {
                return english;
            }
            string core = english.Trim();
            if (core.Length == 0)
            {
                return english;
            }
            int lead = english.IndexOf(core, StringComparison.Ordinal);
            return english.Substring(0, lead) + T(core) + english.Substring(lead + core.Length);
        }

        /// <summary>T with {0}, {1}... filled in.</summary>
        public static string F(string english, params object[] args)
        {
            return Fill(T(english), english, args);
        }

        /// <summary>"1 setting" or "5 settings". The file translates the plural text, with its forms split by '|'.</summary>
        public static string Count(int n, string one, string many)
        {
            string english = n == 1 ? one : many;
            if (_file == null || !_file.Texts.TryGetValue(many, out string text))
            {
                return Fill(english, english, n);
            }
            string[] forms = text.Split('|');
            return Fill(forms[Math.Min(PluralForm(_file.Code, n), forms.Length - 1)], english, n);
        }

        /// <summary>Which of a language's plural forms a number takes.</summary>
        public static int PluralForm(string code, int n)
        {
            n = Math.Abs(n);
            if (code == "ru" || code == "uk" || code == "be")
            {
                int ten = n % 10;
                int hundred = n % 100;
                return ten == 1 && hundred != 11 ? 0
                    : ten >= 2 && ten <= 4 && (hundred < 12 || hundred > 14) ? 1
                    : 2;
            }
            return n == 1 ? 0 : 1;
        }

        /// <summary>A translation with a broken {0} falls back to English rather than breaking the menu.</summary>
        private static string Fill(string text, string english, params object[] args)
        {
            try
            {
                return string.Format(CultureInfo.InvariantCulture, text, args);
            }
            catch (FormatException)
            {
                return string.Format(CultureInfo.InvariantCulture, english, args);
            }
        }
    }
}
