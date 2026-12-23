using System.Text.RegularExpressions;
using BetterBepInEx.Core;

namespace BetterBepInEx.Tests;

/// <summary>MenuLang holds the language in use in a static, so these run as one class, never in parallel.</summary>
public class MenuLangTests : IDisposable
{
    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    private static MenuLangFile Russian() => MenuLangFile.Parse(new[]
    {
        "language: Русский", "code: ru",
        "en: Undo", "tr: Отменить",
        "en: MODS", "tr: МОДЫ",
        "en: advanced", "tr: расширенных",
        "en: {0} settings", "tr: {0} настройка|{0} настройки|{0} настроек",
    });

    /// <summary>The language add-ons in the repo's lang folder, if any.</summary>
    private static string[] AddOns()
    {
        string folder = Path.Combine(Root(), "lang");
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.txt") : Array.Empty<string>();
    }

    public void Dispose() => MenuLang.Use(null);

    [Fact]
    public void WithoutAFileEverythingStaysEnglish()
    {
        Assert.Same("Undo", MenuLang.T("Undo"));
        Assert.Equal("MODS  ", MenuLang.Padded("MODS  "));
        Assert.Equal("Kept F5.", MenuLang.F("Kept {0}.", "F5"));
        Assert.Equal("1 setting", MenuLang.Count(1, "{0} setting", "{0} settings"));
        Assert.Equal("5 settings", MenuLang.Count(5, "{0} setting", "{0} settings"));
    }

    [Fact]
    public void RussianIsUsedAndGapsStayEnglish()
    {
        MenuLang.Use(Russian());
        Assert.Equal("Отменить", MenuLang.T("Undo"));
        Assert.Equal("МОДЫ  ", MenuLang.Padded("MODS  "));
        Assert.Equal(" расширенных", MenuLang.Padded(" advanced"));
        Assert.Equal("+", MenuLang.Padded("+"));
        Assert.Equal("Not in the file", MenuLang.T("Not in the file"));
        Assert.Null(MenuLang.T(null));
    }

    [Theory]
    [InlineData(0, "0 настроек")]
    [InlineData(1, "1 настройка")]
    [InlineData(3, "3 настройки")]
    [InlineData(5, "5 настроек")]
    [InlineData(11, "11 настроек")]
    [InlineData(12, "12 настроек")]
    [InlineData(21, "21 настройка")]
    [InlineData(22, "22 настройки")]
    [InlineData(112, "112 настроек")]
    public void RussianPlurals(int n, string expected)
    {
        MenuLang.Use(Russian());
        Assert.Equal(expected, MenuLang.Count(n, "{0} setting", "{0} settings"));
    }

    [Fact]
    public void ABrokenPlaceholderFallsBackToEnglish()
    {
        MenuLang.Use(MenuLangFile.Parse(new[] { "language: X", "en: Kept {0}.", "tr: Bad {0", "en: Undid {0}.", "tr: Bad {3}" }));
        Assert.Equal("Kept F5.", MenuLang.F("Kept {0}.", "F5"));
        Assert.Equal("Undid F5.", MenuLang.F("Undid {0}.", "F5"));
    }

    [Fact]
    public void BadLinesAreReportedNotFatal()
    {
        MenuLangFile f = MenuLangFile.Parse(new[] { "\uFEFFlanguage: X", "nonsense", "tr: orphan", "en: Undo", "tr: a: b", "en: Redo", "tr:" });
        Assert.Equal("X", f.Name);
        Assert.Equal(2, f.Problems.Count);
        Assert.Equal("a: b", f.Texts["Undo"]);
        Assert.False(f.Texts.ContainsKey("Redo"));
    }

    [Fact]
    public void ChoosesTheLanguage()
    {
        MenuLangFile de = new() { Name = "Deutsch", Code = "de" };
        MenuLangFile ru = new() { Name = "Русский", Code = "ru" };
        List<MenuLangFile> both = new() { de, ru };
        Assert.Null(MenuLang.Choose(new(), MenuLang.Auto, "ru"));
        Assert.Null(MenuLang.Choose(both, MenuLang.English, "ru"));
        Assert.Same(ru, MenuLang.Choose(both, MenuLang.Auto, "ru"));
        Assert.Same(de, MenuLang.Choose(both, MenuLang.Auto, "en"));
        Assert.Same(ru, MenuLang.Choose(both, "Русский", "de"));
    }

    /// <summary>Every en line must be text the menu really has, or its translation never shows.</summary>
    [Fact]
    public void AddOnsMatchTheCode()
    {
        foreach (string path in AddOns())
        {
            MatchesTheCode(MenuLangFile.Parse(File.ReadAllLines(path)));
        }
    }

    private static void MatchesTheCode(MenuLangFile file)
    {
        Assert.Empty(file.Problems);
        string code = string.Join("\n", Directory.GetFiles(Path.Combine(Root(), "src", "BetterBepInEx"), "*.cs").Select(File.ReadAllText));
        code = Regex.Replace(code, "\"\\s*\\+\\s*PluginGuid\\s*\\+\\s*\"", "com.mybutthasarash.betterbepinex");
        code = Regex.Replace(code, "\"\\s*\\+\\s*\"", string.Empty);
        HashSet<string> texts = Regex.Matches(code, "\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"")
            .Select(m => m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\").Trim()).ToHashSet();
        Assert.Equal(Array.Empty<string>(), file.Texts.Keys.Where(k => !texts.Contains(k)).ToArray());

        // And the other way: text passed to MenuLang that the file lacks, apart from what is the same in both.
        string[] same = { "Ctrl", "Shift", "Alt", "AltGr", "Win", "Enter", "Esc", "Num {0}", "{0} setting", "in {0} mod", "used by {0} setting" };
        IEnumerable<string> used = Regex.Matches(code, "(?:MenuLang\\.[A-Z]\\w*|Say)\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\"")
            .Select(m => m.Groups[1].Value.Replace("\\\"", "\"").Trim());
        Assert.Equal(Array.Empty<string>(), used.Where(k => !file.Texts.ContainsKey(k) && !same.Contains(k)).ToArray());

        foreach ((string en, string tr) in file.Texts)
        {
            string Holes(string s) => string.Concat(Regex.Matches(s, "\\{\\d\\}").Select(m => m.Value).Distinct().OrderBy(x => x));
            Assert.All(tr.Split('|'), form => Assert.Equal(Holes(en), Holes(form)));
        }
    }
}
