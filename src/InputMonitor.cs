using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Thock
{
    public enum MouseButtonKind
    {
        Left,
        Right,
        Middle,
        Side
    }

    public sealed class InputMonitor : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;

        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_XBUTTONDOWN = 0x020B;
        private const int WM_XBUTTONUP = 0x020C;

        private const int WM_QUIT = 0x0012;
        private const int WM_APP_SET_MOUSE = 0x8001;

        private const uint LLKHF_EXTENDED = 0x01;
        private const int ExtBit = 0x100;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        public Action<int, bool> OnKey;
        public Action<MouseButtonKind, bool, double> OnMouse;
        public Action OnHotkey;

        private readonly HashSet<int> _heldKeys = new HashSet<int>();
        private readonly ManualResetEvent _readyEvent = new ManualResetEvent(false);
        private Thread _hookThread;
        private uint _threadId;
        private IntPtr _kbHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;
        private HookProc _kbProc;
        private HookProc _mouseProc;
        private volatile bool _wantMouse;
        private volatile bool _disposed;
        public volatile int KbHookError = 0;
        public bool IsKbHookActive { get { return _kbHook != IntPtr.Zero; } }

        public InputMonitor(bool enableMouse)
        {
            _wantMouse = enableMouse;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            _hookThread = new Thread(HookLoop);
            _hookThread.Name = "PopcornKeys Input Hook";
            _hookThread.IsBackground = true;
            _hookThread.Priority = ThreadPriority.Highest;
            _hookThread.Start();
            _readyEvent.WaitOne(2000);
        }

        public void SetMouseEnabled(bool enabled)
        {
            _wantMouse = enabled;
            if (_threadId != 0)
            {
                PostThreadMessage(_threadId, WM_APP_SET_MOUSE, (IntPtr)(enabled ? 1 : 0), IntPtr.Zero);
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            lock (_heldKeys)
            {
                _heldKeys.Clear();
            }
        }

        private void HookLoop()
        {
            _threadId = GetCurrentThreadId();
            _kbProc = KeyboardHookCallback;
            _mouseProc = MouseHookCallback;

            IntPtr mod = GetModuleHandle(null);
            _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, mod, 0);
            if (_kbHook == IntPtr.Zero) KbHookError = Marshal.GetLastWin32Error();
            if (_wantMouse)
            {
                _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, mod, 0);
            }

            _readyEvent.Set();

            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_APP_SET_MOUSE)
                {
                    bool enable = msg.wParam != IntPtr.Zero;
                    if (enable && _mouseHook == IntPtr.Zero)
                    {
                        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, mod, 0);
                    }
                    else if (!enable && _mouseHook != IntPtr.Zero)
                    {
                        UnhookWindowsHookEx(_mouseHook);
                        _mouseHook = IntPtr.Zero;
                    }
                    continue;
                }
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            if (_kbHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_kbHook);
                _kbHook = IntPtr.Zero;
            }
            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                KBDLLHOOKSTRUCT kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                int vk = (int)kb.vkCode;
                bool ext = (kb.flags & LLKHF_EXTENDED) != 0;
                int code = vk | (ext ? ExtBit : 0);

                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    bool firstPress;
                    lock (_heldKeys)
                    {
                        firstPress = _heldKeys.Add(code);
                    }
                    if (firstPress)
                    {
                        // Global toggle hotkey: Ctrl+Alt+Shift+K or Ctrl+Alt+Win+K
                        if (vk == 0x4B && IsCtrlAltHotkeyActive())
                        {
                            Action hk = OnHotkey;
                            if (hk != null) hk();
                        }
                        else
                        {
                            Action<int, bool> cb = OnKey;
                            if (cb != null) cb(code, true);
                        }
                    }
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                {
                    lock (_heldKeys)
                    {
                        _heldKeys.Remove(code);
                        _heldKeys.Remove(vk);
                    }
                    Action<int, bool> cb = OnKey;
                    if (cb != null) cb(code, false);
                }
            }
            return CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private static bool IsCtrlAltHotkeyActive()
        {
            bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
            bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
            if (!ctrl || !alt) return false;
            bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
            bool win = ((GetAsyncKeyState(0x5B) & 0x8000) != 0) || ((GetAsyncKeyState(0x5C) & 0x8000) != 0);
            return shift || win;
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool isDown = false;
                bool isButton = false;
                MouseButtonKind btn = MouseButtonKind.Left;

                if (msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP)
                {
                    isButton = true;
                    isDown = (msg == WM_LBUTTONDOWN);
                    btn = MouseButtonKind.Left;
                }
                else if (msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP)
                {
                    isButton = true;
                    isDown = (msg == WM_RBUTTONDOWN);
                    btn = MouseButtonKind.Right;
                }
                else if (msg == WM_MBUTTONDOWN || msg == WM_MBUTTONUP)
                {
                    isButton = true;
                    isDown = (msg == WM_MBUTTONDOWN);
                    btn = MouseButtonKind.Middle;
                }
                else if (msg == WM_XBUTTONDOWN || msg == WM_XBUTTONUP)
                {
                    isButton = true;
                    isDown = (msg == WM_XBUTTONDOWN);
                    btn = MouseButtonKind.Side;
                }

                if (isButton)
                {
                    MSLLHOOKSTRUCT ms = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    double x = ScreenX(ms.pt.x, ms.pt.y);
                    Action<MouseButtonKind, bool, double> cb = OnMouse;
                    if (cb != null) cb(btn, isDown, x);
                }
            }
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private static double ScreenX(int x, int y)
        {
            try
            {
                Rectangle bounds = Screen.FromPoint(new Point(x, y)).Bounds;
                if (bounds.Width <= 0) return 0.5;
                double norm = (x - bounds.Left) / (double)bounds.Width;
                if (norm < 0.0) return 0.0;
                if (norm > 1.0) return 1.0;
                return norm;
            }
            catch
            {
                return 0.5;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SystemEvents.SessionSwitch -= OnSessionSwitch;

            if (_threadId != 0)
            {
                PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            }
            if (_hookThread != null && _hookThread.IsAlive)
            {
                _hookThread.Join(500);
            }
            _readyEvent.Dispose();
        }
    }
}
