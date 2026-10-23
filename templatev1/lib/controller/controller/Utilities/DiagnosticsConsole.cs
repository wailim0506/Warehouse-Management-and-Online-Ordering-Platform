using System;
using System.IO;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace LMCIS.controller.Utilities
{
    public interface IConsoleNativeAdapter
    {
        bool IsAttachedToConsole { get; }
        bool AllocateConsole();
        bool SetVisible(bool visible);
    }

    public sealed class DiagnosticsConsole
    {
        private readonly IConsoleNativeAdapter native;
        private readonly TextWriter originalOut;
        private readonly TextWriter originalError;
        private bool visible;
        private bool streamsRebound;
        public static DiagnosticsConsole Shared { get; } = new DiagnosticsConsole(new WindowsConsoleNativeAdapter());
        public bool IsVisible { get { return visible; } }

        public DiagnosticsConsole(IConsoleNativeAdapter native)
        {
            this.native = native ?? throw new ArgumentNullException("native");
            originalOut = Console.Out;
            originalError = Console.Error;
            try { visible = native.IsAttachedToConsole; }
            catch (Exception) { visible = false; }
        }

        public bool TrySetVisible(bool value)
        {
            try
            {
                if (value && !native.IsAttachedToConsole && !native.AllocateConsole()) return false;
                if (!native.SetVisible(value)) return false;
                if (value) RebindStreamsAfterConsoleAttach();
                visible = value;
                if (value) Log.FlushPendingConsoleEntries();
                return true;
            }
            catch (Exception) { return false; }
        }

        private void RebindStreamsAfterConsoleAttach()
        {
            var adapter = native as WindowsConsoleNativeAdapter;
            if (streamsRebound || adapter == null || !adapter.IsAttachedToConsole) return;
            try
            {
                var output = GetStdHandle(-11);
                var error = GetStdHandle(-12);
                if (Console.Out == originalOut && output != IntPtr.Zero && output != new IntPtr(-1))
                    Console.SetOut(new StreamWriter(new FileStream(new SafeFileHandle(output, false), FileAccess.Write), Console.OutputEncoding) { AutoFlush = true });
                if (Console.Error == originalError && error != IntPtr.Zero && error != new IntPtr(-1))
                    Console.SetError(new StreamWriter(new FileStream(new SafeFileHandle(error, false), FileAccess.Write), Console.OutputEncoding) { AutoFlush = true });
                streamsRebound = true;
            }
            catch (Exception) { }
        }

        private sealed class WindowsConsoleNativeAdapter : IConsoleNativeAdapter
        {
            private const int SwHide = 0;
            private const int SwShow = 5;
            private const uint SwpNoSize = 0x0001;
            private const uint SwpNoMove = 0x0002;
            private const uint SwpNoZOrder = 0x0004;
            private const uint SwpShowWindow = 0x0040;
            private const uint SwpHideWindow = 0x0080;
            private const uint ScClose = 0xF060;
            private const uint MenuByCommand = 0;
            private const int AttachParentProcess = -1;
            private static readonly ConsoleCtrlHandler CloseHandler = HandleConsoleClose;
            public bool CreatedConsole { get; private set; }
            public bool IsAttachedToConsole { get { return GetConsoleWindow() != IntPtr.Zero; } }

            public bool AllocateConsole()
            {
                if (IsAttachedToConsole) return true;
                if (AttachConsole(AttachParentProcess))
                {
                    var parentWindow = GetConsoleWindow();
                    if (parentWindow != IntPtr.Zero && IsWindowVisible(parentWindow)) return true;
                    // Detach only this process from a hidden parent console. The parent keeps its console.
                    FreeConsole();
                }
                if (!AllocConsole()) return false;
                CreatedConsole = true;
                try
                {
                    SetConsoleCtrlHandler(CloseHandler, true);
                    var window = GetConsoleWindow();
                    if (window != IntPtr.Zero) DeleteMenu(GetSystemMenu(window, false), ScClose, MenuByCommand);
                }
                catch (Exception) { }
                return true;
            }

            public bool SetVisible(bool visible)
            {
                var window = GetConsoleWindow();
                if (window == IntPtr.Zero) return false;
                if (!CreatedConsole) return IsWindowVisible(window) == visible;
                ShowWindow(window, visible ? SwShow : SwHide);
                if (visible && !IsWindowVisible(window))
                {
                    ShowWindowAsync(window, SwShow);
                    SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                        SwpNoSize | SwpNoMove | SwpNoZOrder | SwpShowWindow);
                }
                else if (!visible && IsWindowVisible(window))
                {
                    SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                        SwpNoSize | SwpNoMove | SwpNoZOrder | SwpHideWindow);
                }
                return IsWindowVisible(window) == visible;
            }

            private static bool HandleConsoleClose(uint controlType) { return controlType == 2; }

            [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AllocConsole();
            [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AttachConsole(int processId);
            [DllImport("kernel32.dll", SetLastError = true)] private static extern bool FreeConsole();
            [DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();
            [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetConsoleCtrlHandler(ConsoleCtrlHandler handler, bool add);
            [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
            [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
            [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
            [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
                int x, int y, int width, int height, uint flags);
            [DllImport("user32.dll")] private static extern IntPtr GetSystemMenu(IntPtr window, bool revert);
            [DllImport("user32.dll", SetLastError = true)] private static extern bool DeleteMenu(IntPtr menu, uint position, uint flags);
            private delegate bool ConsoleCtrlHandler(uint controlType);
        }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GetStdHandle(int handle);
    }
}
