using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Thock
{
    public struct ContextState
    {
        public bool MicInUse;
        public bool MediaPlaying;
        public bool FullscreenActive;
    }

    /// <summary>Detects active mic capture (calls), active media playback, and fullscreen apps/games.</summary>
    public static class CallDetector
    {
        private const uint DEVICE_STATE_ACTIVE = 0x00000001;
        private const uint CLSCTX_ALL = 23;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        public static bool MicInUse()
        {
            return HasActiveEndpointSession(EDataFlow.Capture, false);
        }

        public static bool MediaPlaying()
        {
            return HasActiveEndpointSession(EDataFlow.Render, true);
        }

        public static bool FullscreenActive()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == GetShellWindow() || fg == GetDesktopWindow()) return false;
                if (!IsWindowVisible(fg)) return false;

                var cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd")
                {
                    return false;
                }

                RECT r;
                if (!GetWindowRect(fg, out r)) return false;
                Rectangle bounds = Screen.FromHandle(fg).Bounds;
                return r.Left <= bounds.Left && r.Top <= bounds.Top &&
                       r.Right >= bounds.Right && r.Bottom >= bounds.Bottom;
            }
            catch
            {
                return false;
            }
        }

        public static ContextState SampleContext()
        {
            return new ContextState
            {
                MicInUse = MicInUse(),
                MediaPlaying = MediaPlaying(),
                FullscreenActive = FullscreenActive()
            };
        }

        private static bool HasActiveEndpointSession(EDataFlow flow, bool ignoreSystemSounds)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection devices = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                int hr = enumerator.EnumAudioEndpoints(flow, DEVICE_STATE_ACTIVE, out devices);
                if (hr < 0 || devices == null) return false;

                uint count;
                if (devices.GetCount(out count) < 0 || count == 0) return false;

                uint myPid = (uint)Process.GetCurrentProcess().Id;

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev = null;
                    try
                    {
                        if (devices.Item(i, out dev) < 0 || dev == null) continue;
                        if (DeviceHasActiveOtherSession(dev, myPid, ignoreSystemSounds)) return true;
                    }
                    finally
                    {
                        if (dev != null) Marshal.ReleaseComObject(dev);
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (devices != null) Marshal.ReleaseComObject(devices);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        private static bool DeviceHasActiveOtherSession(IMMDevice device, uint myPid, bool ignoreSystemSounds)
        {
            object mgrObj = null;
            IAudioSessionEnumerator sessionEnum = null;
            try
            {
                Guid iid = WasapiGuids.IID_IAudioSessionManager2;
                int hr = device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out mgrObj);
                if (hr < 0 || mgrObj == null) return false;

                var mgr = mgrObj as IAudioSessionManager2;
                if (mgr == null) return false;

                if (mgr.GetSessionEnumerator(out sessionEnum) < 0 || sessionEnum == null) return false;

                int count;
                if (sessionEnum.GetCount(out count) < 0 || count <= 0) return false;

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl = null;
                    try
                    {
                        if (sessionEnum.GetSession(i, out ctrl) < 0 || ctrl == null) continue;
                        var ctrl2 = ctrl as IAudioSessionControl2;
                        if (ctrl2 == null) continue;

                        AudioSessionState state;
                        if (ctrl2.GetState(out state) < 0 || state != AudioSessionState.Active) continue;

                        if (ignoreSystemSounds && ctrl2.IsSystemSoundsSession() == 0) continue;

                        uint pid;
                        if (ctrl2.GetProcessId(out pid) >= 0 && pid != 0 && pid != myPid)
                        {
                            return true;
                        }
                    }
                    finally
                    {
                        if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (sessionEnum != null) Marshal.ReleaseComObject(sessionEnum);
                if (mgrObj != null) Marshal.ReleaseComObject(mgrObj);
            }
        }
    }
}
