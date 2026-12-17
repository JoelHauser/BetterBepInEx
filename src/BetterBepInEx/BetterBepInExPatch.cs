using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace BetterBepInEx
{
    /// <summary>Every Better BepInEx patch: SPT 5.0 requires patches to go through ModulePatch (its analyzer rule SPT0014: SPT will
    /// disable mods that patch with [HarmonyPatch], PatchAll or harmony.Patch). All of them share Better BepInEx's Harmony id, so the
    /// game log and Harmony's patch info still show them as Better BepInEx's.</summary>
    public abstract class BetterBepInExPatch : ModulePatch
    {
        private static readonly List<BetterBepInExPatch> Enabled = new List<BetterBepInExPatch>();

        protected BetterBepInExPatch() : base(BetterBepInExPlugin.PluginGuid)
        {
        }

        /// <summary>Set by a patch whose target may legitimately be missing: logged as this warning and skipped, not as an
        /// error (Harmony's Prepare returning false, before).</summary>
        protected virtual string MissingTarget => null;

        /// <summary>Every patch with a target of its own, in the order PatchAll used before (the assembly's type order), which
        /// decides the order of two patches on one method. Listed by hand so SPT's analyzer sees each one enabled (SPT0013). One
        /// failing patch is logged and skipped, the rest go on.</summary>
        internal static void EnableAll()
        {
            var failed = 0;
            // (every patch here has a run-time target: none listed)
            if (failed > 0)
            {
                BetterBepInExPlugin.Logger.LogError($"Better BepInEx: {failed} patch class(es) failed: see above");
            }
        }

        private static void Enable(BetterBepInExPatch patch, ref int failed)
        {
            if (!patch.TryEnable())
            {
                failed++;
            }
        }

        /// <summary>Enables this patch; false (and logged) when it can't be. A missing target with MissingTarget set only warns
        /// and counts as done.</summary>
        internal bool TryEnable()
        {
            var name = GetType().Name;
            try
            {
                if (MissingTarget != null && GetTargetMethod() == null)
                {
                    BetterBepInExPlugin.Logger.LogWarning(MissingTarget);
                    return true;
                }

                Enable();
                Enabled.Add(this);
                return true;
            }
            catch (Exception ex)
            {
                BetterBepInExPlugin.Logger.LogError($"Better BepInEx: patch {name} failed, skipped (the rest go on): {ex.InnerException?.Message ?? ex.Message}");
                return false;
            }
        }

        /// <summary>Takes every enabled Better BepInEx patch off again (hot reload).</summary>
        internal static void DisableAll()
        {
            foreach (var patch in Enabled)
            {
                try
                {
                    patch.Disable();
                }
                catch (Exception ex)
                {
                    BetterBepInExPlugin.Logger.LogWarning($"Better BepInEx: patch {patch.GetType().Name} couldn't be taken off: {ex.InnerException?.Message ?? ex.Message}");
                }
            }

            Enabled.Clear();
        }
    }

    /// <summary>A patch on a method found at run time (several targets, a generic instantiation, a class in a later assembly):
    /// one instance per target. Its patch methods are declared on the subclass, as ModulePatch requires.</summary>
    public abstract class BetterBepInExTargetPatch : BetterBepInExPatch
    {
        private readonly MethodBase _target;

        protected BetterBepInExTargetPatch(MethodBase target)
        {
            _target = target;
        }

        protected override MethodBase GetTargetMethod() => _target;
    }
}
