# Read-only shortcut diagnostic. Run in a dedicated PowerShell process.
# -SelfTest compiles and checks message routing without registering any shortcut.
[CmdletBinding()]
param(
    [ValidateRange(1, 600)]
    [int] $Seconds = 90,

    [switch] $SelfTest
)

$ErrorActionPreference = 'Stop'

if (-not ('G15Backlight.Diagnostics.KeyWatcher' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace G15Backlight.Diagnostics
{
    public static class KeyWatcher
    {
        private const uint WmHotkey = 0x0312;
        private const uint NoRepeat = 0x4000;
        private const int FnId = 1;
        private const int BackupId = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Window;
            public uint Id;
            public UIntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public Point Position;
            public uint Private;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out Message message, IntPtr window,
            uint firstMessage, uint lastMessage, uint remove);

        private static void Print(string value)
        {
            Console.WriteLine("{0} {1}", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"), value);
        }

        private static string Describe(uint message, ulong id, long data)
        {
            if (message != WmHotkey) return null;
            uint key = (uint)((data >> 16) & 0xffff);
            uint modifiers = (uint)(data & 0xffff) & ~NoRepeat;
            if (id == FnId && key == 0x81 && modifiers == 0) return "F18 (Fn lighting event)";
            if (id == BackupId && key == 0x74 && modifiers == 3) return "Ctrl+Alt+F5 (backup)";
            return null;
        }

        private static bool Register(int id, uint modifiers, uint key, string label)
        {
            bool registered = RegisterHotKey(IntPtr.Zero, id, modifiers | NoRepeat, key);
            int error = registered ? 0 : Marshal.GetLastWin32Error();
            Print(String.Format("register={0};success={1};win32_error={2};detail={3}",
                label, registered, error, registered ? "OK" : new Win32Exception(error).Message));
            return registered;
        }

        private static void Unregister(int id, string label)
        {
            bool released = UnregisterHotKey(IntPtr.Zero, id);
            int error = released ? 0 : Marshal.GetLastWin32Error();
            Print(String.Format("unregister={0};success={1};win32_error={2}", label, released, error));
        }

        public static void SelfTest()
        {
            if (Describe(0x0312, 1, 0x810000) != "F18 (Fn lighting event)" ||
                Describe(0x0312, 2, 0x740003) != "Ctrl+Alt+F5 (backup)" ||
                Describe(0x0312, 2, 0x740000) != null ||
                Describe(0x0100, 1, 0x810000) != null ||
                Describe(0x0312, 99, 0x810000) != null ||
                Describe(0x0312, 1, 0x814000) != "F18 (Fn lighting event)")
            {
                throw new InvalidOperationException("Shortcut message routing self-test failed.");
            }
            Print("self_test=passed;checks=6;native_hotkey_registration=not_called");
        }

        public static void Run(int seconds)
        {
            bool fnRegistered = false;
            bool backupRegistered = false;
            int events = 0;
            try
            {
                // Creates this thread's message queue without creating a window.
                Message message;
                PeekMessage(out message, IntPtr.Zero, WmHotkey, WmHotkey, 0);
                Print("diagnostic=starting;duration_seconds=" + seconds);
                fnRegistered = Register(FnId, 0, 0x81, "F18");
                backupRegistered = Register(BackupId, 3, 0x74, "Ctrl+Alt+F5");
                Print("listening=true;hardware_and_settings_writes=none;other_keys=not_monitored");
                var timer = Stopwatch.StartNew();
                while (timer.Elapsed.TotalSeconds < seconds)
                {
                    while (PeekMessage(out message, IntPtr.Zero, WmHotkey, WmHotkey, 1))
                    {
                        bool owned = (message.WParam.ToUInt64() == FnId && fnRegistered) ||
                            (message.WParam.ToUInt64() == BackupId && backupRegistered);
                        string label = owned ? Describe(message.Id, message.WParam.ToUInt64(),
                            message.LParam.ToInt64()) : null;
                        if (label != null)
                        {
                            events++;
                            Print("key=" + label + ";event=" + events);
                        }
                    }
                    Thread.Sleep(10);
                }
                Print("listening=false;events=" + events);
            }
            finally
            {
                if (fnRegistered) Unregister(FnId, "F18");
                if (backupRegistered) Unregister(BackupId, "Ctrl+Alt+F5");
                Print("diagnostic=finished");
            }
        }
    }
}
'@
}

if ($SelfTest) {
    [G15Backlight.Diagnostics.KeyWatcher]::SelfTest()
} else {
    [G15Backlight.Diagnostics.KeyWatcher]::Run($Seconds)
}
