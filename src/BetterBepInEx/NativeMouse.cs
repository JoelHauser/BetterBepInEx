using System.Runtime.InteropServices;
using UnityEngine;

namespace BetterBepInEx
{
    /// <summary>
    /// The right, middle and side mouse buttons, read from Windows itself, for binding a key.
    /// Unity's Input alone missed them for some players (Forge issues #1 and #3: the bind kept the
    /// old key), while keyboard keys bound fine. Reading Windows works whatever Unity's input
    /// reports, as it did for Esc (see EscapeKey).
    /// </summary>
    internal static class NativeMouse
    {
        private const int VkLButton = 0x01;
        private const int VkRButton = 0x02;
        private const int VkMButton = 0x04;
        private const int VkXButton1 = 0x05;
        private const int VkXButton2 = 0x06;
        private const int SmSwapButton = 23;

        /// <summary>The buttons this can read, in Unity's numbering (Mouse3 is the back side button).</summary>
        public static readonly KeyCode[] Buttons = { KeyCode.Mouse1, KeyCode.Mouse2, KeyCode.Mouse3, KeyCode.Mouse4 };

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        public static bool IsDown(KeyCode button)
        {
            int vk = VirtualKey(button);
            return vk != 0 && (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private static int VirtualKey(KeyCode button)
        {
            switch (button)
            {
                // Windows reports the physical buttons; Unity's Mouse1 is the logical right button,
                // the physical left one when the buttons are swapped for a left hand.
                case KeyCode.Mouse1:
                    return GetSystemMetrics(SmSwapButton) != 0 ? VkLButton : VkRButton;
                case KeyCode.Mouse2:
                    return VkMButton;
                case KeyCode.Mouse3:
                    return VkXButton1;
                case KeyCode.Mouse4:
                    return VkXButton2;
                default:
                    return 0;
            }
        }
    }
}
