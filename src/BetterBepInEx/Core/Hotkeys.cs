using System;
using System.Linq;
using UnityEngine;
using NewShortcut = BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut;

#pragma warning disable CS0618 // the old type is still what most mods (and the stock menu's own key) use: both are kept
using OldShortcut = BepInEx.Configuration.KeyboardShortcut;

namespace BetterBepInEx.Core
{
    /// <summary>The two keyboard shortcut types a setting can have. BepInEx be.86 (2026-12) made BepInEx.Configuration.KeyboardShortcut
    /// obsolete in favour of BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut; mods move over one at a time, so the menu reads,
    /// writes and clears either, and a setting keeps the type it was bound with.</summary>
    internal static class Hotkeys
    {
        internal static bool IsShortcutType(Type type) => type == typeof(OldShortcut) || type == typeof(NewShortcut);

        /// <summary>The main key and modifiers of a shortcut value of either type; false for anything else.</summary>
        internal static bool TryRead(object value, out KeyCode main, out KeyCode[] modifiers)
        {
            switch (value)
            {
                case OldShortcut old:
                    main = old.MainKey;
                    modifiers = old.Modifiers.ToArray();
                    return true;
                case NewShortcut now:
                    main = now.MainKey;
                    modifiers = now.Modifiers.ToArray();
                    return true;
                default:
                    main = KeyCode.None;
                    modifiers = Array.Empty<KeyCode>();
                    return false;
            }
        }

        /// <summary>A shortcut of the setting's own type.</summary>
        internal static object Make(Type settingType, KeyCode main, KeyCode[] modifiers) =>
            settingType == typeof(NewShortcut) ? new NewShortcut(main, modifiers) : (object)new OldShortcut(main, modifiers);

        /// <summary>The unbound value of the setting's own type.</summary>
        internal static object Empty(Type settingType) =>
            settingType == typeof(NewShortcut) ? NewShortcut.Empty : (object)OldShortcut.Empty;
    }
}
