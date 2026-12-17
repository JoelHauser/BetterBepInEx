using System;

namespace BetterBepInEx
{
    /// <summary>
    /// On IL2CPP an exception thrown inside Unity (GUILayout's control-count ArgumentException,
    /// GUIUtility.ExitGUI's ExitGUIException) reaches managed code as an Il2CppException whose
    /// message starts with the native type's full name, so it is told apart by that.
    /// </summary>
    internal static class Il2CppErrors
    {
        public static bool IsExitGui(Exception e) =>
            e is Il2CppInterop.Runtime.Il2CppException && e.Message.StartsWith("UnityEngine.ExitGUIException", StringComparison.Ordinal);

        public static bool IsArgument(Exception e) =>
            e is ArgumentException
            || e is Il2CppInterop.Runtime.Il2CppException && e.Message.StartsWith("System.Argument", StringComparison.Ordinal);
    }
}
