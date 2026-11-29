using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Thock
{
    public enum CaseStyle
    {
        Laptop,
        Gasket,
        Alu
    }

    public static class CaseStyleInfo
    {
        public static readonly CaseStyle[] All = new CaseStyle[] { CaseStyle.Laptop, CaseStyle.Gasket, CaseStyle.Alu };

        public static string Title(CaseStyle s)
        {
            switch (s)
            {
                case CaseStyle.Laptop: return "Laptop";
                case CaseStyle.Gasket: return "Gasket";
                case CaseStyle.Alu: return "Alu";
                default: return s.ToString();
            }
        }
    }

    /// <summary>
    /// Low-latency 24-voice polyphonic stereo mixer backed by Windows WASAPI shared mode.
    /// Includes typing cadence/dwell velocity shaping, board-flex pitch/tone nuance, case acoustics, and device recovery.
    /// </summary>
    public sealed class SoundEngine : IDisposable
    {
        public struct Config
        {
            public bool Enabled;
            public float Volume;
            public bool Spatial;
            public bool KeyRelease;
            public bool Mouse;
            public float Duck;
            public CaseStyle Case;

            public static Config Default()
            {
                return new Config
                {
                    Enabled = true,
                    Volume = 0.6f,
                    Spatial = true,
                    KeyRelease = true,
                    Mouse = false,
                    Duck = 1.0f,
                    Case = CaseStyle.Laptop
                };
            }
        }

        private struct Voice
        {
            public float[] Samples;
            public double Pos;
            public double PitchScale;
            public float LeftGain;
            public float RightGain;
            public float LpAlpha;
            public float LpState;
            public bool Active;
        }

        private const int MaxVoices = 24;
        private const uint CLSCTX_ALL = 23;
        private const uint AUDCLNT_STREAMFLAGS_EVENTCALLBACK = 0x00040000;
        private const int AUDCLNT_E_DEVICE_INVALIDATED = unchecked((int)0x88890004);

        private readonly Voice[] _voices = new Voice[MaxVoices];
        private int _nextVoice = 0;
        private readonly object _voiceLock = new object();
        private readonly object _stateLock = new object();
        private readonly object _timingLock = new object();

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double _lastKeyDownMs = -1000.0;
        private readonly Dictionary<int, double> _keyDownMs = new Dictionary<int, double>();

        private SoundBank _bank;
        private Config _config = Config.Default();
        private int _genToken = 0;
        private int _demoToken = 0;
        private readonly Random _rng = new Random();

        private volatile bool _running = true;
        private volatile bool _resetDevice = false;
        private Thread _audioThread;
        private AutoResetEvent _audioEvent;
        private double _deviceSampleRate = Synth.SampleRate;
        private IMMDeviceEnumerator _enumerator;
        private EndpointWatcher _watcher;
        public volatile string LastStatus = "starting";

        public SoundEngine()
        {
            _audioEvent = new AutoResetEvent(false);
            _audioThread = new Thread(AudioLoop);
            _audioThread.Name = "PopcornKeys WASAPI Audio";
            _audioThread.IsBackground = true;
            _audioThread.Priority = ThreadPriority.Highest;
            _audioThread.Start();
        }

        public void SetConfig(Config c)
        {
            lock (_stateLock)
            {
                _config = c;
            }
        }

        /// <summary>Re-synthesizes the sound bank off the UI thread. Latest request wins.</summary>
        public void Load(SwitchProfile profile, double tone, Action onDone)
        {
            int token;
            lock (_stateLock)
            {
                _genToken++;
                token = _genToken;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                SoundBank b = Synth.MakeBank(profile, tone);
                bool current;
                lock (_stateLock)
                {
                    current = (token == _genToken);
                    if (current) _bank = b;
                }
                if (current && onDone != null) onDone();
            });
        }

        public void PlayKey(int code, bool down, bool force)
        {
            Config c;
            SoundBank b;
            lock (_stateLock)
            {
                c = _config;
                b = _bank;
            }
            if (b == null) return;
            if (!force)
            {
                if (!c.Enabled || c.Duck <= 0f) return;
                if (!down && !c.KeyRelease) return;
            }

            double velocity = ComputeVelocity(code, down);
            KeyInfo info = KeyLayout.Info(code);
            float[] buf = b.GetBuffer(info.Category, !down, info.X, code);
            if (buf == null) return;

            float pan = c.Spatial ? (float)((info.X - 0.5) * 1.6) : 0f;
            float duck = force ? 1f : c.Duck;
            float jitter;
            lock (_rng)
            {
                jitter = 0.94f + (float)_rng.NextDouble() * 0.10f;
            }

            float velGain = (float)Math.Pow(velocity, 1.35);
            double pitchScale = b.Pitched
                ? 1.0
                : (1.015 - 0.03 * info.CenterFlex) * (0.985 + 0.03 * velocity);

            float lpAlpha = 1.0f;
            if (!b.Pitched)
            {
                double norm = (velocity - 0.72) / 0.32;
                if (norm < 0.0) norm = 0.0;
                if (norm > 1.0) norm = 1.0;
                double alpha = 0.44 + 0.56 * norm - info.CenterFlex * 0.10;
                if (alpha < 0.35) alpha = 0.35;
                if (alpha > 1.0) alpha = 1.0;
                lpAlpha = (float)alpha;
            }

            Trigger(buf, pan, c.Volume * c.Volume * duck * velGain * jitter, pitchScale, lpAlpha);
        }

        public void PlayMouse(MouseButtonKind button, bool down, double x)
        {
            Config c;
            SoundBank b;
            lock (_stateLock)
            {
                c = _config;
                b = _bank;
            }
            if (b == null || !c.Enabled || !c.Mouse || c.Duck <= 0f) return;

            float[] buf = b.GetMouseBuffer(button, !down);
            if (buf == null) return;

            float pan = c.Spatial ? (float)((x - 0.5) * 1.6) : 0f;
            float jitter;
            double pitch;
            lock (_rng)
            {
                jitter = 0.93f + (float)_rng.NextDouble() * 0.10f;
                pitch = 0.985 + _rng.NextDouble() * 0.03;
            }
            Trigger(buf, pan, c.Volume * c.Volume * c.Duck * jitter, pitch, 1.0f);
        }

        public Action<int, bool> OnDemoKey;

        /// <summary>Types "hello world" + Enter so you can hear the current switch. Cancels any prior demo.</summary>
        public void Demo()
        {
            int token = Interlocked.Increment(ref _demoToken);
            int[] keys = new int[] { 0x48, 0x45, 0x4C, 0x4C, 0x4F, 0x20, 0x57, 0x4F, 0x52, 0x4C, 0x44, 0x0D };
            ThreadPool.QueueUserWorkItem(delegate
            {
                Random r = new Random();
                for (int i = 0; i < keys.Length; i++)
                {
                    if (!_running || Volatile.Read(ref _demoToken) != token) return;
                    int delay = 90 + r.Next(40);
                    Thread.Sleep(delay);
                    if (!_running || Volatile.Read(ref _demoToken) != token) return;
                    int code = keys[i];
                    PlayKey(code, true, true);
                    Action<int, bool> dcb = OnDemoKey;
                    if (dcb != null) dcb(code, true);
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        Thread.Sleep(55 + r.Next(25));
                        if (_running && Volatile.Read(ref _demoToken) == token)
                        {
                            PlayKey(code, false, true);
                            Action<int, bool> ucb = OnDemoKey;
                            if (ucb != null) ucb(code, false);
                        }
                    });
                }
            });
        }

        public void StopDemo()
        {
            Interlocked.Increment(ref _demoToken);
        }

        private double ComputeVelocity(int code, bool down)
        {
            double nowMs = _clock.Elapsed.TotalMilliseconds;
            lock (_timingLock)
            {
                if (down)
                {
                    double dt = nowMs - _lastKeyDownMs;
                    _lastKeyDownMs = nowMs;
                    _keyDownMs[code] = nowMs;

                    if (dt > 550.0) return 0.95; // fresh start / idle
                    if (dt <= 45.0) return 1.12; // fast burst
                    if (dt >= 240.0) return 0.80; // slow deliberate tap
                    // Smooth ramp from 1.12 (45ms) down to 0.80 (240ms)
                    double t = (dt - 45.0) / (240.0 - 45.0);
                    return 1.12 - t * 0.32;
                }
                else
                {
                    double downAt;
                    if (_keyDownMs.TryGetValue(code, out downAt))
                    {
                        _keyDownMs.Remove(code);
                        double dwell = nowMs - downAt;
                        if (dwell <= 65.0) return 1.06; // snappy rebound
                        if (dwell >= 260.0) return 0.76; // gentle slow release
                        double t = (dwell - 65.0) / (260.0 - 65.0);
                        return 1.06 - t * 0.30;
                    }
                    return 0.94;
                }
            }
        }

        private void Trigger(float[] samples, float pan, float gain, double pitchScale, float lpAlpha)
        {
            if (pan < -1f) pan = -1f;
            if (pan > 1f) pan = 1f;
            double angle = (pan + 1.0) * (Math.PI / 4.0);
            float left = gain * (float)Math.Cos(angle);
            float right = gain * (float)Math.Sin(angle);

            lock (_voiceLock)
            {
                int idx = _nextVoice;
                _nextVoice = (_nextVoice + 1) % MaxVoices;
                _voices[idx].Samples = samples;
                _voices[idx].Pos = 0.0;
                _voices[idx].PitchScale = pitchScale;
                _voices[idx].LeftGain = left;
                _voices[idx].RightGain = right;
                _voices[idx].LpAlpha = lpAlpha;
                _voices[idx].LpState = 0f;
                _voices[idx].Active = true;
            }
        }

        private void AudioLoop()
        {
            try
            {
                LastStatus = "creating enumerator";
                _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                _watcher = new EndpointWatcher(this);
                LastStatus = "registering watcher";
                _enumerator.RegisterEndpointNotificationCallback(_watcher);
            }
            catch (Exception ex)
            {
                LastStatus = "enum err: " + ex.Message;
            }

            while (_running)
            {
                _resetDevice = false;
                try
                {
                    LastStatus = "entering RunAudioSession";
                    RunAudioSession();
                }
                catch (Exception ex)
                {
                    LastStatus = "exception: " + ex.Message;
                }

                if (_running) Thread.Sleep(250);
            }

            try
            {
                if (_enumerator != null && _watcher != null)
                {
                    _enumerator.UnregisterEndpointNotificationCallback(_watcher);
                }
                if (_enumerator != null) Marshal.ReleaseComObject(_enumerator);
            }
            catch { }
        }

        private void RunAudioSession()
        {
            IMMDeviceEnumerator enumerator = _enumerator ?? (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice device = null;
            IAudioClient client = null;
            IAudioRenderClient renderClient = null;
            IntPtr mixFormatPtr = IntPtr.Zero;

            try
            {
                LastStatus = "1:GetDefaultAudioEndpoint";
                int hr = enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device);
                if (hr < 0 || device == null) { LastStatus = string.Format("GetDefaultAudioEndpoint hr=0x{0:X8}", hr); return; }

                LastStatus = "2:Activate";
                Guid iidClient = WasapiGuids.IID_IAudioClient;
                object clientObj;
                hr = device.Activate(ref iidClient, CLSCTX_ALL, IntPtr.Zero, out clientObj);
                if (hr < 0 || clientObj == null) { LastStatus = string.Format("Activate hr=0x{0:X8}", hr); return; }
                client = (IAudioClient)clientObj;

                LastStatus = "3:GetMixFormat";
                hr = client.GetMixFormat(out mixFormatPtr);
                if (hr < 0 || mixFormatPtr == null) { LastStatus = string.Format("GetMixFormat hr=0x{0:X8}", hr); return; }

                WaveFormatEx fmt = (WaveFormatEx)Marshal.PtrToStructure(mixFormatPtr, typeof(WaveFormatEx));
                bool isFloat = IsFloatFormat(mixFormatPtr, fmt);
                bool isPcm16 = !isFloat && fmt.wBitsPerSample == 16;
                if (!isFloat && !isPcm16)
                {
                    LastStatus = string.Format("Unsupported format tag={0} bits={1} ch={2}", fmt.wFormatTag, fmt.wBitsPerSample, fmt.nChannels);
                    return;
                }

                _deviceSampleRate = fmt.nSamplesPerSec > 0 ? fmt.nSamplesPerSec : 48000.0;
                int channels = Math.Max(1, (int)fmt.nChannels);

                LastStatus = "4:GetDevicePeriod";
                long defaultPeriod, minPeriod;
                client.GetDevicePeriod(out defaultPeriod, out minPeriod);
                if (defaultPeriod <= 0) defaultPeriod = 100000;

                LastStatus = "5:Initialize";
                bool useEvent = true;
                hr = client.Initialize(AudioClientShareMode.Shared, AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                    defaultPeriod, 0, mixFormatPtr, IntPtr.Zero);
                if (hr < 0)
                {
                    LastStatus = string.Format("5b:ReInit after 0x{0:X8}", hr);
                    Marshal.ReleaseComObject(client);
                    client = null;
                    hr = device.Activate(ref iidClient, CLSCTX_ALL, IntPtr.Zero, out clientObj);
                    if (hr < 0 || clientObj == null) { LastStatus = string.Format("ReActivate hr=0x{0:X8}", hr); return; }
                    client = (IAudioClient)clientObj;
                    useEvent = false;
                    hr = client.Initialize(AudioClientShareMode.Shared, 0,
                        defaultPeriod * 2, 0, mixFormatPtr, IntPtr.Zero);
                    if (hr < 0) { LastStatus = string.Format("Initialize hr=0x{0:X8}", hr); return; }
                }

                if (useEvent)
                {
                    LastStatus = "6:SetEventHandle";
                    hr = client.SetEventHandle(_audioEvent.SafeWaitHandle.DangerousGetHandle());
                    if (hr < 0) { LastStatus = string.Format("SetEventHandle hr=0x{0:X8}", hr); return; }
                }

                LastStatus = "7:GetBufferSize";
                uint bufferFrames;
                hr = client.GetBufferSize(out bufferFrames);
                if (hr < 0 || bufferFrames == 0) { LastStatus = string.Format("GetBufferSize hr=0x{0:X8}", hr); return; }

                LastStatus = "8:GetService";
                Guid iidRender = WasapiGuids.IID_IAudioRenderClient;
                object renderObj;
                hr = client.GetService(ref iidRender, out renderObj);
                if (hr < 0 || renderObj == null) { LastStatus = string.Format("GetService hr=0x{0:X8}", hr); return; }
                renderClient = (IAudioRenderClient)renderObj;

                LastStatus = "9:Prime";
                IntPtr initData;
                if (renderClient.GetBuffer(bufferFrames, out initData) >= 0)
                {
                    int initBytes = (int)bufferFrames * fmt.nBlockAlign;
                    byte[] zero = new byte[initBytes];
                    Marshal.Copy(zero, 0, initData, initBytes);
                    renderClient.ReleaseBuffer(bufferFrames, 0);
                }

                LastStatus = "10:Start";
                hr = client.Start();
                if (hr < 0) { LastStatus = string.Format("Start hr=0x{0:X8}", hr); return; }

                LastStatus = string.Format("OK rate={0} ch={1} float={2} event={3} buf={4}",
                    _deviceSampleRate, channels, isFloat, useEvent, bufferFrames);

                float[] mixBuf = new float[bufferFrames * channels];
                short[] pcm16Buf = isPcm16 ? new short[bufferFrames * channels] : null;

                while (_running && !_resetDevice)
                {
                    if (useEvent)
                    {
                        _audioEvent.WaitOne(100);
                    }
                    else
                    {
                        Thread.Sleep(5);
                    }
                    if (!_running || _resetDevice) break;

                    uint padding;
                    hr = client.GetCurrentPadding(out padding);
                    if (hr == AUDCLNT_E_DEVICE_INVALIDATED || hr < 0) break;

                    uint available = bufferFrames - padding;
                    if (available == 0) continue;

                    IntPtr dataPtr;
                    hr = renderClient.GetBuffer(available, out dataPtr);
                    if (hr == AUDCLNT_E_DEVICE_INVALIDATED || hr < 0) break;

                    MixFrames(mixBuf, (int)available, channels);

                    if (isFloat)
                    {
                        Marshal.Copy(mixBuf, 0, dataPtr, (int)available * channels);
                    }
                    else
                    {
                        int total = (int)available * channels;
                        for (int i = 0; i < total; i++)
                        {
                            float v = mixBuf[i];
                            if (v > 1f) v = 1f;
                            else if (v < -1f) v = -1f;
                            pcm16Buf[i] = (short)(v * 32767f);
                        }
                        Marshal.Copy(pcm16Buf, 0, dataPtr, total);
                    }

                    hr = renderClient.ReleaseBuffer(available, 0);
                    if (hr == AUDCLNT_E_DEVICE_INVALIDATED || hr < 0) break;
                }

                client.Stop();
            }
            finally
            {
                if (mixFormatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFormatPtr);
                if (renderClient != null) Marshal.ReleaseComObject(renderClient);
                if (client != null) Marshal.ReleaseComObject(client);
                if (device != null) Marshal.ReleaseComObject(device);
                if (_enumerator == null && enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        private void MixFrames(float[] mixBuf, int frames, int channels)
        {
            Array.Clear(mixBuf, 0, frames * channels);

            lock (_voiceLock)
            {
                double baseStep = Synth.SampleRate / _deviceSampleRate;
                for (int v = 0; v < MaxVoices; v++)
                {
                    if (!_voices[v].Active) continue;
                    float[] s = _voices[v].Samples;
                    double pos = _voices[v].Pos;
                    double step = baseStep * _voices[v].PitchScale;
                    float lGain = _voices[v].LeftGain;
                    float rGain = _voices[v].RightGain;
                    float lpAlpha = _voices[v].LpAlpha;
                    float lpState = _voices[v].LpState;
                    bool filter = lpAlpha < 0.999f;
                    int len = s.Length;

                    for (int f = 0; f < frames; f++)
                    {
                        int idx = (int)pos;
                        if (idx >= len)
                        {
                            _voices[v].Active = false;
                            break;
                        }

                        float sample;
                        if (idx + 1 < len)
                        {
                            float frac = (float)(pos - idx);
                            sample = s[idx] + (s[idx + 1] - s[idx]) * frac;
                        }
                        else
                        {
                            sample = s[idx];
                        }

                        if (filter)
                        {
                            lpState += lpAlpha * (sample - lpState);
                            sample = lpState;
                        }

                        int baseIdx = f * channels;
                        if (channels == 1)
                        {
                            mixBuf[baseIdx] += sample * (lGain + rGain) * 0.7071f;
                        }
                        else
                        {
                            mixBuf[baseIdx] += sample * lGain;
                            mixBuf[baseIdx + 1] += sample * rGain;
                        }
                        pos += step;
                    }
                    _voices[v].Pos = pos;
                    _voices[v].LpState = lpState;
                    if ((int)pos >= len) _voices[v].Active = false;
                }
            }

            int total = frames * channels;
            for (int i = 0; i < total; i++)
            {
                float x = mixBuf[i];
                if (x > 0.95f) mixBuf[i] = 0.95f + 0.05f * (float)Math.Tanh((x - 0.95f) * 4.0f);
                else if (x < -0.95f) mixBuf[i] = -0.95f + 0.05f * (float)Math.Tanh((x + 0.95f) * 4.0f);
            }
        }

        private static bool IsFloatFormat(IntPtr ptr, WaveFormatEx fmt)
        {
            if (fmt.wFormatTag == 3) return true;
            if (fmt.wFormatTag == 0xFFFE && fmt.cbSize >= 22)
            {
                byte[] guidBytes = new byte[16];
                Marshal.Copy(IntPtr.Add(ptr, 24), guidBytes, 0, 16);
                Guid subFormat = new Guid(guidBytes);
                return subFormat == WasapiGuids.KSDATAFORMAT_SUBTYPE_IEEE_FLOAT;
            }
            return false;
        }

        internal void NotifyDefaultDeviceChanged()
        {
            _resetDevice = true;
            _audioEvent.Set();
        }

        public void Dispose()
        {
            _running = false;
            _audioEvent.Set();
            if (_audioThread != null && _audioThread.IsAlive)
            {
                _audioThread.Join(500);
            }
            _audioEvent.Dispose();
        }

        private sealed class EndpointWatcher : IMMNotificationClient
        {
            private readonly SoundEngine _owner;
            public EndpointWatcher(SoundEngine owner) { _owner = owner; }
            public void OnDeviceStateChanged(string pwstrDeviceId, uint dwNewState) { }
            public void OnDeviceAdded(string pwstrDeviceId) { }
            public void OnDeviceRemoved(string pwstrDeviceId) { }
            public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, string pwstrDefaultDeviceId)
            {
                if (flow == EDataFlow.Render && role == ERole.Multimedia)
                {
                    _owner.NotifyDefaultDeviceChanged();
                }
            }
            public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
        }
    }
}
