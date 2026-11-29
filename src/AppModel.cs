using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Thock
{
    public enum CallMode
    {
        Keep,
        Softer,
        Mute
    }

    public static class CallModeInfo
    {
        public static readonly CallMode[] All = new CallMode[] { CallMode.Keep, CallMode.Softer, CallMode.Mute };

        public static float Factor(CallMode mode)
        {
            switch (mode)
            {
                case CallMode.Keep: return 1.0f;
                case CallMode.Softer: return 0.35f;
                case CallMode.Mute: return 0.0f;
                default: return 1.0f;
            }
        }

        public static string Title(CallMode mode)
        {
            return mode.ToString();
        }
    }

    public sealed class AppModel : INotifyPropertyChanged, IDisposable
    {
        private const string SettingsRegPath = @"Software\PopcornKeys";
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "PopcornKeys";

        public event PropertyChangedEventHandler PropertyChanged;
        public event Action<int, bool> KeyActivity;

        public readonly SoundEngine Sound;
        private readonly InputMonitor _monitor;
        private readonly Dispatcher _dispatcher;
        private readonly DispatcherTimer _timer;
        private readonly Queue<DateTime> _keyTimes = new Queue<DateTime>();

        private bool _enabled;
        private string _profileId;
        private double _volume;
        private double _tone;
        private bool _spatial;
        private bool _keyRelease;
        private bool _mouseClicks;
        private bool _mediaAware;
        private CallMode _callMode;
        private CaseStyle _caseStyle;

        private bool _onCall;
        private bool _onMedia;
        private bool _onFullscreen;
        private int _wpm;
        private int _todayCount;
        private string _countDate;
        private int _ticks;

        public AppModel(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            LoadSettings();

            Sound = new SoundEngine();
            Sound.OnDemoKey = delegate(int code, bool down)
            {
                _dispatcher.BeginInvoke((Action)delegate
                {
                    Action<int, bool> ka = KeyActivity;
                    if (ka != null) ka(code, down);
                });
            };
            PushConfig();
            Reload(false);

            _monitor = new InputMonitor(_mouseClicks);
            _monitor.OnKey = delegate(int code, bool down)
            {
                Sound.PlayKey(code, down, false);
                _dispatcher.BeginInvoke((Action)delegate
                {
                    if (down) CountKey();
                    Action<int, bool> ka = KeyActivity;
                    if (ka != null) ka(code, down);
                });
            };
            _monitor.OnMouse = delegate(MouseButtonKind button, bool down, double x)
            {
                Sound.PlayMouse(button, down, x);
            };
            _monitor.OnHotkey = delegate
            {
                _dispatcher.BeginInvoke((Action)delegate
                {
                    Enabled = !Enabled;
                });
            };

            _timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher);
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += delegate { Tick(); };
            _timer.Start();
        }

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                SaveBool("enabled", value);
                PushConfig();
                Notify("Enabled");
                Notify("StatusLine");
            }
        }

        public string ProfileId
        {
            get { return _profileId; }
            set
            {
                if (_profileId == value) return;
                _profileId = value;
                SaveString("profile", value);
                Notify("ProfileId");
                Reload(true);
            }
        }

        public double Volume
        {
            get { return _volume; }
            set
            {
                if (Math.Abs(_volume - value) < 0.0001) return;
                _volume = value;
                SaveDouble("volume", value);
                PushConfig();
                Notify("Volume");
            }
        }

        public double Tone
        {
            get { return _tone; }
            set
            {
                if (Math.Abs(_tone - value) < 0.0001) return;
                _tone = value;
                SaveDouble("tone", value);
                Notify("Tone");
            }
        }

        public bool Spatial
        {
            get { return _spatial; }
            set
            {
                if (_spatial == value) return;
                _spatial = value;
                SaveBool("spatial", value);
                PushConfig();
                Notify("Spatial");
            }
        }

        public bool KeyRelease
        {
            get { return _keyRelease; }
            set
            {
                if (_keyRelease == value) return;
                _keyRelease = value;
                SaveBool("keyRelease", value);
                PushConfig();
                Notify("KeyRelease");
            }
        }

        public bool MouseClicks
        {
            get { return _mouseClicks; }
            set
            {
                if (_mouseClicks == value) return;
                _mouseClicks = value;
                SaveBool("mouseClicks", value);
                PushConfig();
                _monitor.SetMouseEnabled(value);
                Notify("MouseClicks");
            }
        }

        public bool MediaAware
        {
            get { return _mediaAware; }
            set
            {
                if (_mediaAware == value) return;
                _mediaAware = value;
                SaveBool("mediaAware", value);
                PushConfig();
                Notify("MediaAware");
                Notify("StatusLine");
            }
        }

        public CallMode CallMode
        {
            get { return _callMode; }
            set
            {
                if (_callMode == value) return;
                _callMode = value;
                SaveString("callMode", value.ToString());
                PushConfig();
                Notify("CallMode");
                Notify("StatusLine");
            }
        }

        public CaseStyle CaseStyle
        {
            get { return _caseStyle; }
            set
            {
                if (_caseStyle == value) return;
                _caseStyle = value;
                SaveString("caseStyle", value.ToString());
                PushConfig();
                Notify("CaseStyle");
            }
        }

        public bool LaunchAtLogin
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegPath, false))
                    {
                        return key != null && key.GetValue(RunValueName) != null;
                    }
                }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                    {
                        if (key != null)
                        {
                            if (value)
                            {
                                string exe = Assembly.GetExecutingAssembly().Location;
                                key.SetValue(RunValueName, "\"" + exe + "\"");
                            }
                            else
                            {
                                key.DeleteValue(RunValueName, false);
                            }
                        }
                    }
                }
                catch { }
                Notify("LaunchAtLogin");
            }
        }

        public bool OnCall
        {
            get { return _onCall; }
            private set
            {
                if (_onCall == value) return;
                _onCall = value;
                PushConfig();
                Notify("OnCall");
                Notify("StatusLine");
            }
        }

        public bool OnMedia
        {
            get { return _onMedia; }
            private set
            {
                if (_onMedia == value) return;
                _onMedia = value;
                PushConfig();
                Notify("OnMedia");
                Notify("StatusLine");
            }
        }

        public bool OnFullscreen
        {
            get { return _onFullscreen; }
            private set
            {
                if (_onFullscreen == value) return;
                _onFullscreen = value;
                PushConfig();
                Notify("OnFullscreen");
                Notify("StatusLine");
            }
        }

        public int Wpm
        {
            get { return _wpm; }
            private set
            {
                if (_wpm == value) return;
                _wpm = value;
                Notify("Wpm");
                Notify("StatusLine");
            }
        }

        public int TodayCount
        {
            get { return _todayCount; }
            private set
            {
                if (_todayCount == value) return;
                _todayCount = value;
                Notify("TodayCount");
                Notify("StatusLine");
            }
        }

        public string StatusLine
        {
            get
            {
                string s = string.Format("{0} wpm · {1:N0} keys today", _wpm, _todayCount);
                if (_onCall && _callMode != CallMode.Keep)
                {
                    s += (_callMode == CallMode.Mute) ? " · muted for call" : " · softer for call";
                }
                else if (_mediaAware && _onFullscreen)
                {
                    s += " · softer for fullscreen";
                }
                else if (_mediaAware && _onMedia)
                {
                    s += " · softer for media";
                }
                return s;
            }
        }

        public void Reload(bool demo)
        {
            Sound.Load(SwitchProfile.ById(_profileId), _tone, demo ? (Action)delegate { Sound.Demo(); } : null);
        }

        private void PushConfig()
        {
            float callDuck = _onCall ? CallModeInfo.Factor(_callMode) : 1.0f;
            float contextDuck = (_mediaAware && (_onMedia || _onFullscreen)) ? 0.35f : 1.0f;
            var c = new SoundEngine.Config
            {
                Enabled = _enabled,
                Volume = (float)_volume,
                Spatial = _spatial,
                KeyRelease = _keyRelease,
                Mouse = _mouseClicks,
                Duck = Math.Min(callDuck, contextDuck),
                Case = _caseStyle
            };
            Sound.SetConfig(c);
        }

        private void CountKey()
        {
            _keyTimes.Enqueue(DateTime.UtcNow);
            TodayCount = _todayCount + 1;
        }

        private void Tick()
        {
            _ticks++;
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-10);
            while (_keyTimes.Count > 0 && _keyTimes.Peek() < cutoff)
            {
                _keyTimes.Dequeue();
            }
            int newWpm = _keyTimes.Count * 6 / 5;
            if (newWpm != _wpm) Wpm = newWpm;

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (_countDate != today)
            {
                _countDate = today;
                SaveString("countDate", today);
                if (_ticks > 1) TodayCount = 0;
            }
            if (_ticks % 5 == 0)
            {
                SaveInt("count", _todayCount);
            }

            if (_ticks % 2 == 0)
            {
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    ContextState ctx = CallDetector.SampleContext();
                    _dispatcher.BeginInvoke((Action)delegate
                    {
                        OnCall = ctx.MicInUse;
                        OnMedia = ctx.MediaPlaying;
                        OnFullscreen = ctx.FullscreenActive;
                    });
                });
            }
        }

        private void LoadSettings()
        {
            _enabled = true;
            _profileId = "thock";
            _volume = 0.6;
            _tone = 0.0;
            _spatial = true;
            _keyRelease = true;
            _mouseClicks = false;
            _mediaAware = true;
            _callMode = CallMode.Softer;
            _caseStyle = CaseStyle.Laptop;
            _countDate = DateTime.Now.ToString("yyyy-MM-dd");
            _todayCount = 0;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key == null) return;
                    _enabled = ReadBool(key, "enabled", true);
                    _profileId = key.GetValue("profile") as string ?? "thock";
                    _volume = ReadDouble(key, "volume", 0.6);
                    _tone = ReadDouble(key, "tone", 0.0);
                    _spatial = ReadBool(key, "spatial", true);
                    _keyRelease = ReadBool(key, "keyRelease", true);
                    _mouseClicks = ReadBool(key, "mouseClicks", false);
                    _mediaAware = ReadBool(key, "mediaAware", true);

                    string cm = key.GetValue("callMode") as string;
                    if (!string.IsNullOrEmpty(cm))
                    {
                        CallMode parsed;
                        if (Enum.TryParse(cm, true, out parsed)) _callMode = parsed;
                    }

                    string cs = key.GetValue("caseStyle") as string;
                    if (!string.IsNullOrEmpty(cs))
                    {
                        CaseStyle parsedCase;
                        if (Enum.TryParse(cs, true, out parsedCase)) _caseStyle = parsedCase;
                    }

                    string savedDate = key.GetValue("countDate") as string;
                    if (savedDate == _countDate)
                    {
                        object cObj = key.GetValue("count");
                        if (cObj is int) _todayCount = (int)cObj;
                    }
                }
            }
            catch { }
        }

        private static bool ReadBool(RegistryKey key, string name, bool fallback)
        {
            object v = key.GetValue(name);
            if (v is int) return (int)v != 0;
            return fallback;
        }

        private static double ReadDouble(RegistryKey key, string name, double fallback)
        {
            object v = key.GetValue(name) as string;
            double d;
            if (v != null && double.TryParse((string)v, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out d))
            {
                return d;
            }
            return fallback;
        }

        private static void SaveBool(string name, bool val)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null) key.SetValue(name, val ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static void SaveInt(string name, int val)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null) key.SetValue(name, val, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static void SaveDouble(string name, double val)
        {
            SaveString(name, val.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void SaveString(string name, string val)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null) key.SetValue(name, val, RegistryValueKind.String);
                }
            }
            catch { }
        }

        private void Notify(string prop)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(prop));
        }

        public void Dispose()
        {
            _timer.Stop();
            SaveInt("count", _todayCount);
            SaveString("countDate", _countDate);
            _monitor.Dispose();
            Sound.Dispose();
        }
    }
}
