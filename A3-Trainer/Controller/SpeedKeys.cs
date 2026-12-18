using System;
using System.Runtime.InteropServices;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Keyboard shortcuts for the game speed while the game is in front: Ctrl + Plus faster, Ctrl + Minus slower,
    /// Ctrl + 0 normal (main keyboard or numpad).
    /// </summary>
    /// <remarks>
    /// The key state is polled (GetAsyncKeyState) instead of hooking the keyboard: that works on Windows 98 and
    /// under Wine as well, and the keys still reach the game. A shortcut acts once per press.
    /// </remarks>
    internal sealed class SpeedKeys
    {
        private const int Control = 0x11;
        private static readonly int[] Faster = { 0xBB, 0x6B };   // VK_OEM_PLUS, VK_ADD
        private static readonly int[] Slower = { 0xBD, 0x6D };   // VK_OEM_MINUS, VK_SUBTRACT
        private static readonly int[] Reset = { 0x30, 0x60 };    // 0, VK_NUMPAD0

        /// <summary>Whether a virtual key is held down; tests replace it.</summary>
        internal Func<int, bool> IsDown = key => (GetAsyncKeyState(key) & 0x8000) != 0;

        /// <summary>The process owning the window in front, or 0; tests replace it.</summary>
        internal Func<int> ForegroundProcess = () =>
        {
            IntPtr window = GetForegroundWindow();
            if (window == IntPtr.Zero)
                return 0;
            GetWindowThreadProcessId(window, out uint process);
            return unchecked((int)process);
        };

        // The shortcut held at the last poll (0 none, 1 faster, -1 slower, 2 normal).
        private int held;

        /// <summary>
        /// The speed a newly pressed shortcut asks for, starting from <paramref name="rate"/>, or null if none was
        /// pressed since the last poll or the game (<paramref name="gameProcess"/>) isn't in front.
        /// </summary>
        internal int? Poll(int gameProcess, int rate)
        {
            int pressed = 0;
            if (gameProcess != 0 && this.ForegroundProcess() == gameProcess && this.IsDown(Control))
            {
                if (this.AnyDown(Faster))
                    pressed = 1;
                else if (this.AnyDown(Slower))
                    pressed = -1;
                else if (this.AnyDown(Reset))
                    pressed = 2;
            }
            bool fresh = pressed != 0 && pressed != this.held;
            this.held = pressed;
            if (!fresh)
                return null;
            return pressed == 2 ? GameSpeed.Normal : Step(rate, pressed);
        }

        /// <summary>The next offered speed above (<paramref name="direction"/> 1) or below (-1) <paramref name="rate"/>, the last one at the ends.</summary>
        internal static int Step(int rate, int direction)
        {
            int[] rates = GameSpeed.Rates;
            if (direction > 0)
            {
                foreach (int r in rates)
                {
                    if (r > rate)
                        return r;
                }
                return rates[rates.Length - 1];
            }
            for (int i = rates.Length - 1; i >= 0; i--)
            {
                if (rates[i] < rate)
                    return rates[i];
            }
            return rates[0];
        }

        private bool AnyDown(int[] keys)
        {
            foreach (int key in keys)
            {
                if (this.IsDown(key))
                    return true;
            }
            return false;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    }
}
