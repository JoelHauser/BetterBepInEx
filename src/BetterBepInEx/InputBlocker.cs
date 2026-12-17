using System;
using System.Collections.Generic;
using BepInEx.Logging;
using EFT;
using EFT.InputSystem;
using HarmonyLib;
using UnityEngine;

namespace BetterBepInEx
{
    /// <summary>
    /// Keeps the raid player still while the menu is open. The stock menu only calls
    /// Input.ResetInputAxes from OnGUI, which runs after the game has already read the frame's
    /// input, so the camera turns and the player walks while you drag a slider.
    ///
    /// EFT has a switch for exactly this: <c>GamePlayerOwner.SetIgnoreInput(bool)</c>, which every
    /// in-raid screen (inventory, map, menu) sets when it opens. SPT 5 (EFT 1.3.5, IL2CPP) compiles
    /// against the real names, so it is called directly and read back through
    /// <c>GamePlayerOwner.IgnoreInput</c>; see Hold for when it is taken and given back.
    ///
    /// Outside a raid the switch is read by nothing, so setting it there is harmless.
    /// </summary>
    internal sealed class InputBlocker
    {
        // What the mouse buttons start: fire, aim, and the two grenade throws. Only the starts:
        // the matching ends (EndShooting...) always go through, so a held trigger can't stick.
        private static readonly ECommand[] ClickCommands =
        {
            ECommand.ToggleShooting, ECommand.ToggleAlternativeShooting, ECommand.TryHighThrow, ECommand.TryLowThrow
        };

        private bool _available;
        private bool _blocking;

        private readonly List<ECommand> _clicksAdded = new List<ECommand>();
        private bool _holdingClicks;

        private static float _swallowEscapeUntil;

        public bool Available => _available;

        /// <summary>
        /// Esc closes the menu, and the game must not see that press too: in raid it opens the
        /// exit menu, in the main menu it steps back a screen. EFT collects key commands in
        /// InputManager._commandsList and delivers them from Update or FixedUpdate (DeliverInput
        /// and DispatchInput are inlined in 1.3.5, so they cannot be hooked themselves). The
        /// press is taken out of that list just before delivery while the menu is up and for a
        /// moment after it closes.
        /// </summary>
        public static void SwallowEscape(float seconds)
        {
            _swallowEscapeUntil = UMath.Max(_swallowEscapeUntil, Time.realtimeSinceStartup + seconds);
        }

        public static void PatchEscape(Harmony harmony, ManualLogSource log)
        {
            try
            {
                // Unity calls these two through the method pointer the patch replaces, so the
                // prefix runs even though their own callers in native code were inlined away.
                new DropEscapePatch(AccessTools.DeclaredMethod(typeof(InputManager), nameof(InputManager.Update))).Enable();
                new DropEscapePatch(AccessTools.DeclaredMethod(typeof(InputManager), nameof(InputManager.FixedUpdate))).Enable();
            }
            catch (Exception e)
            {
                log.LogWarning("Could not patch InputManager; Esc closes the menu but the game sees it too: " + e.Message);
            }
        }

        private static void DropEscape(InputManager __instance)
        {
            if (Time.realtimeSinceStartup >= _swallowEscapeUntil)
            {
                return;
            }
            Il2CppSystem.Collections.Generic.List<ECommand> commands = __instance._commandsList;
            if (commands == null || commands.Count == 0)
            {
                return;
            }
            while (commands.Contains(ECommand.Escape))
            {
                commands.Remove(ECommand.Escape);
            }
        }

        public bool Resolve(ManualLogSource log)
        {
            _available = true;
            return true;
        }

        /// <summary>
        /// Called every frame while the menu is open. Takes the switch only when it is off, then
        /// re-asserts it, because a screen change underneath (the raid ending, say) can clear it.
        /// A switch someone else already holds is left alone, and not put back on close: the menu
        /// can stay open across a raid load, and EFT clears a stale one at raid start, so
        /// restoring the value from when the menu opened froze the player for the whole raid.
        /// </summary>
        public void Hold()
        {
            if (!_available)
            {
                return;
            }
            if (!_blocking && GamePlayerOwner.IgnoreInput)
            {
                return;
            }
            _blocking = true;
            GamePlayerOwner.SetIgnoreInput(true);
        }

        public void Release()
        {
            if (!_available || !_blocking)
            {
                return;
            }
            _blocking = false;
            GamePlayerOwner.SetIgnoreInput(false);
        }

        /// <summary>
        /// While the pointer is over the faded menu: the game reads the mouse button before the
        /// menu sees the click, so without this the click that wakes the menu also fires. Only the
        /// mouse commands are dropped (PlayerOwner.ignoredCommands); looking, moving and keys carry
        /// on. Commands someone else already put in the set are left there on release.
        /// </summary>
        public void HoldClicks()
        {
            Il2CppSystem.Collections.Generic.HashSet<ECommand> ignored = PlayerOwner.ignoredCommands;
            if (ignored == null || _holdingClicks)
            {
                return;
            }
            _holdingClicks = true;
            foreach (ECommand command in ClickCommands)
            {
                if (!ignored.Contains(command))
                {
                    ignored.Add(command);
                    _clicksAdded.Add(command);
                }
            }
        }

        public void ReleaseClicks()
        {
            if (!_holdingClicks)
            {
                return;
            }
            _holdingClicks = false;
            Il2CppSystem.Collections.Generic.HashSet<ECommand> ignored = PlayerOwner.ignoredCommands;
            foreach (ECommand command in _clicksAdded)
            {
                ignored?.Remove(command);
            }
            _clicksAdded.Clear();
        }

        /// <summary>SPT 5: ModulePatch, one instance per target; forwards to the method that always did this.</summary>
        private sealed class DropEscapePatch : BetterBepInExTargetPatch
        {
            internal DropEscapePatch(System.Reflection.MethodBase target) : base(target)
            {
            }

            [SPTushonka.Reflection.Patching.PatchPrefix]
            private static void Prefix(InputManager __instance) => DropEscape(__instance);
        }
    }
}
