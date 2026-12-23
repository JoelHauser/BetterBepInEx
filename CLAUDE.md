# BetterBepInEx

SPT client mod that replaces the F12 BepInEx configuration menu (ConfigurationManager) with
its own IMGUI window. Client only; no server part.

## Branches and versions

| Branch | Game | Version line | Notes |
|---|---|---|---|
| `main` | SPT 4.1.x (Mono, BepInEx 5) | 1.x | The 4.1 version on the Forge. |
| `spt-5.0` | SPT 5.0 / EFT 1.3.5 (IL2CPP, BepInEx 6, .NET 10) | 2.x | Port of main. |
| `release-2.0.1` | SPT 5.0 | 2.0.1 | The released 5.0 version, on the Forge. Has language support; no menu styles. |

- A change on `main` is ported by hand to `spt-5.0`: the port's code has the same shape, but
  calls `UMath` (src/BetterBepInEx/UMath.cs) where main calls `Mathf`/`Rect`/`Color` members,
  and patches go through SPT's `ModulePatch` (SPT 5 disables client mods that patch with raw
  Harmony). New code that sticks to `System.Math` and existing helpers ports unchanged.
- The version is in two places that must agree: `PluginVersion` in
  src/BetterBepInEx/BetterBepInExPlugin.cs and `<Version>` in src/BetterBepInEx/BetterBepInEx.csproj.
  pack.ps1 refuses to pack if they differ.

## Build, test, pack

Run pack.ps1 from PowerShell, not Bash (Bash mangles `H:\...` paths):

```
scripts\pack.ps1 -SPTPath <SPT root>            # build, test, check references, zip
scripts\pack.ps1 -SPTPath <SPT root> -Install   # also copy the DLL into that install
```

- main needs an SPT 4.1 root (`BepInEx\core\BepInEx.dll`). On the work laptop that is `C:\HUH`.
- spt-5.0 needs an SPT 5 root that has been launched once (`BepInEx\interop\Assembly-CSharp.dll`).
  The work laptop has SPT 5 at `C:\spt` since 2026-12-23, but it was never launched (the game can't be
  run at work), so there is no `BepInEx\interop` and 2.x can't be built there yet. Copying that folder
  from an SPT 5 install of the same SPT and game version should be enough. Generating it without the
  game doesn't work: BepInEx's Cpp2IL rejects `global-metadata.dat` (magic number check failed).
- The zip lands in `releases\` (git-ignored) and holds only `BepInEx\plugins\BetterBepInEx.dll`.
  Never put a README in a release zip.
- Tests: tests/BetterBepInEx.Tests (xUnit, net10.0) cover the Unity-free code in
  src/BetterBepInEx/Core. On spt-5.0 the test project does not build (Core\Hotkeys.cs uses
  `KeyCode`). release-2.0.1 leaves that file out, so its tests run: `dotnet test tests/BetterBepInEx.Tests`.

## Releasing

- Releases go straight to the branch plus a tag (`v1.1.0`, `v2.0.0`) and a GitHub release with
  the zip attached. Untested builds have usually gone out as pre-releases; the user decides.
- Release notes: short bold-led bullets, credit the reporter, end with
  `**Install:** unzip into your SPT folder, replacing the old BetterBepInEx.dll. Client only.`
- The Forge upload is done by the user. MOD-PAGE.md is the Forge page text; README.md is GitHub's.
- Multi-line commit messages and release notes: use Bash with `git commit -F` /
  `gh release create --notes-file`. PowerShell 5.1 splits them into separate arguments.

## How the menu is put together

- MenuWindow.cs: window, sidebar, status bar, input routing. MenuWindow.Pages.cs: a mod's page and
  its rows. MenuWindow.Fields.cs: the controls (switches, sliders, edit fields, keybinds, colours).
- SettingsModel.cs reads every ConfigEntry into `Row`s; `RowKind` picks the control.
- Edit fields keep a buffer (`_editingRow`/`_editBuffer`) and write on Enter or when focus leaves
  (`CommitEdit`), never per keystroke: BepInEx saves the whole .cfg on each change.
- Sliders (`DrawRange`) are drawn by hand. A drag is one undo group, the .cfg is saved once on
  release, and the setting follows the thumb only when it rests (`SlideApplyAfter`), because some
  mods rebuild things on every change.
- Sliders with `ShowRangeAsPercent` show their number as a percent of the range in the same edit
  field; typed `40` or `40%` is converted back to the range in `CommitEdit` (since 1.1.0 / 2.0.0).

## Menu styles (spt-5.0 only, since 2.2.0)

Look > "Menu style" picks the look. All three have the same features.

- **Classic** (default): the look from 2.0.0.
- **Refined (preview)**: Classic's layout with softer styles. Skin.Refined.cs, MenuWindow.Refined.cs.
- **Tarkov (preview)**: its own layout, with tabs along the top, one-line rows and a panel for the
  setting under the mouse. Skin.Tarkov.cs, MenuWindow.Tarkov.cs. "Highlight color" is used only here.

`Refined` in the code is true for any style but Classic; `Tarkov` is checked before it.

**The redesign is still open. The user dislikes both new styles.** Don't release, port or polish
them, and ask before removing either.

- The brief: every feature stays as it is, only the look changes; refined and polished, not bland;
  an F12 option that can be tested; colours the user can customize.
- Classic: "just looks bland". Refined: "too bubbly", "a bit mac like". A flat Windows-like style:
  "looks much worse" (removed). Tarkov: picked from a mockup, then disliked once built, no reason given.
- Before building another, find out what puts the user off and which menus they like.

## Next up (left off 2026-12-23)

2.0.1 is done: full release on GitHub, and on the Forge with the Russian add-on. Still open:

1. Port language support from `release-2.0.1` (ba9f4a7) to spt-5.0, then to main (4.1). Until then a build
   from spt-5.0 has no Language setting, so releasing one would take the translation away.
2. Check F12 in game on 2.0.1, in Russian and in English. The language support was released without a run in game.
3. zzzzNIKOzzzz's OK for the add-on, and a native check of the last 24 texts in ru.txt.
4. Memory numbers from liquidwarp.
5. The redesign (see Menu styles).

## State (2026-12-23)

- 1.1.0 (typed percent on percent sliders) is released on GitHub as the latest release.
- spt-5.0 has the same change (commit 82f74e0) but the v2.0.0 release zip and tag are still the
  build from before it. To update: on the machine with SPT 5, pull spt-5.0, run pack.ps1, replace
  `BetterBepInEx_V2.0.0-SPT5.0.zip` on the v2.0.0 release and move the tag to the new commit.
- Neither 1.1.0 nor the 5.0 change has been tried in game.
- 2.2.0 is on spt-5.0, not released: the menu styles above, the typed percent, and a fix for tooltips
  staying on the mouse (`ClearTooltip`, all styles). It compiles on 5.0 and passes the offline checks;
  the tooltip fix is not confirmed in game and is not on main.
- 2026-12-23, spt-5.0 only: layout options are `Il2CppReferenceArray<GUILayoutOption>`, never managed arrays,
  which the interop copies on every call (reported by liquidwarp). Every GUILayout call that takes options
  gets some, `NoOptions` if it has none, including BeginHorizontal/BeginVertical/BeginScrollView: the
  generated wrappers turn a null into a new empty IL2CPP array. The cache key is a tuple, not a Vector3.
  Those last two are liquidwarp's patch (https://github.com/liquidwarp); 2db8d4b wrongly took null to be free.
  Fixed in 2.0.1; the 2.0.0 zip still has the problem. main (Mono) is not affected: nothing to port.
- spt-5.0 with that fix compiles on SPT 5 (2026-12-23); not run in game.
- 2.0.1 = the v2.0.0 tag plus that fix and language support (no typed percent, no menu styles), branch
  `release-2.0.1`. RELEASED in full 2026-12-23 (tag `v2.0.1` at 2ca8d06, replacing the pre-release at 853a126;
  1.1.0 stays the latest release), and on the Forge. Compiled on SPT 5, 135 tests pass, and an offline render
  in Russian had nothing cut off at normal size. At text size 1.3 in a narrow window the Russian title bar
  runs off the right edge. liquidwarp ran the memory fix in game; the language support is not confirmed in game.
- Language support: Core/MenuLang.cs, setting General > Language, add-ons are text files in
  `BepInEx\plugins\BetterBepInEx\lang`, each in its own zip (scripts/pack-lang.ps1). Text in code must go through
  `MenuLang.T/F/Count` or `Say`. Not yet on spt-5.0 or main.
- Russian add-on: own repo https://github.com/JoelHauser/BBE-RU, 1.0.0 released 2026-12-23 at the user's request,
  translation by zzzzNIKOzzzz. 24 texts at the end of ru.txt are Claude's own Russian and need a native check.
  After changing it, copy ru.txt to lang\ on `release-2.0.1` and run the tests: they check it against the code. On the
  Forge with 2.0.1 since 2026-12-23.
- The v2.0.0 release page says "Everything from 1.1.0", but its zip predates the typed percent.
- Deferred: a per-row Ignore/Unignore button (sp-mod.com issue #4, Antimen777 offered a PR).
