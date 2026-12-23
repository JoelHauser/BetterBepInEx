- **Fixed the F12 menu allocating memory while it is open.** It made new copies of its layout options on every draw. It now reuses them. Thanks to [liquidwarp](https://github.com/liquidwarp), who caught the leak and wrote part of the fix.
- **Language add-ons.** The menu can now be translated. Install a language and it is used by itself; change it under General > Language, then restart the game.
- **Russian is the first one:** [BBE-RU](https://github.com/JoelHauser/BBE-RU/releases), a separate download, translated by [zzzzNIKOzzzz](https://github.com/zzzzNIKOzzzz).

Needs SPT 5.0. SPT 4.1.x is not affected by the leak; stay on [1.1.0](https://github.com/JoelHauser/BetterBepInEx/releases/tag/v1.1.0).

**Install:** unzip into your SPT folder, replacing the old BetterBepInEx.dll. Client only.
