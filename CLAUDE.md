# BetterBepInEx

SPT client mod that replaces the F12 BepInEx configuration menu (ConfigurationManager) with
its own IMGUI window. Client only; no server part.

## Branches and versions

| Branch | Game | Version line | Notes |
|---|---|---|---|
| `main` | SPT 4.1.x (Mono, BepInEx 5) | 1.x | What is posted on the Forge. |
| `spt-5.0` | SPT 5.0 / EFT 1.3.5 (IL2CPP, BepInEx 6, .NET 10) | 2.x | Port of main. |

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
  `KeyCode`).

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

The user builds and publishes the full 2.0.1 at home, on the SPT 5 machine:

1. `git fetch`, `git switch release-2.0.1`, `git pull`, then `scripts\pack.ps1 -SPTPath <SPT 5 root> -Install`.
   This is the first compile of the language support on SPT 5, so expect possible errors.
2. Unzip https://github.com/JoelHauser/BBE-RU/releases/tag/v1.0.0 into the same install and open F12: the menu should be
   Russian. Look for cut-off text. Set General > Language to English, restart, check again.
3. `powershell -ExecutionPolicy Bypass -File scripts\publish-2.0.1.ps1` (never run for real yet). Notes: scripts/notes-2.0.1.md.
4. Afterwards: take "not out yet" and the pre-release warning out of BBE-RU's README and release notes.

Still open after that: zzzzNIKOzzzz's OK for the add-on and a native check of the last 24 texts in ru.txt; memory
numbers from liquidwarp; porting language support to spt-5.0 and main (4.1).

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
  The released 2.0.0 zip still has the problem. main (Mono) is not affected: nothing to port.
- 2.0.1 = the v2.0.0 tag plus that fix only (no typed percent, no menu styles), branch `release-2.0.1`.
  PRE-RELEASED 2026-12-23 as `v2.0.1` with liquidwarp's own build, compared with 2.0.0 by decompiling: only
  this fix differs. No memory numbers received yet. spt-5.0 itself is not yet compiled on SPT 5.
- The v2.0.1 pre-release (853a126) is to be REPLACED by a full 2.0.1 = liquidwarp's fixes + language support
  (`release-2.0.1`, ba9f4a7): Core/MenuLang.cs, setting General > Language, add-ons are text files in
  `BepInEx\plugins\BetterBepInEx\lang`, each in its own zip (scripts/pack-lang.ps1). Text in code must go through
  `MenuLang.T/F/Count` or `Say`. Next: build with pack.ps1 on SPT 5, try in game, replace zip + tag + notes.
  Not yet on spt-5.0 or main.
- To publish the full 2.0.1 on the SPT 5 machine, from `release-2.0.1`: pack.ps1 -Install, try F12 in game, then
  `scripts\publish-2.0.1.ps1` (replaces zip, tag and notes; refuses a build without language support).
- Russian add-on: own repo https://github.com/JoelHauser/BBE-RU, 1.0.0 released 2026-12-23 at the user's request,
  translation by zzzzNIKOzzzz. 24 texts at the end of ru.txt are Claude's own Russian and need a native check.
  After changing it, copy ru.txt to lang\ here and run the tests: they check it against the code. When the full
  2.0.1 is out, take "not out yet" out of BBE-RU's release notes and README.
- The v2.0.0 release page says "Everything from 1.1.0", but its zip predates the typed percent.
- Deferred: a per-row Ignore/Unignore button (sp-mod.com issue #4, Antimen777 offered a PR).
