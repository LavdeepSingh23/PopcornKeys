using System;
using System.Collections.Generic;

namespace Thock
{
    public enum Family
    {
        Linear,
        Tactile,
        Clicky,
        Quiet,
        Playful
    }

    public static class FamilyInfo
    {
        public static readonly Family[] All = new Family[]
        {
            Family.Linear, Family.Tactile, Family.Clicky, Family.Quiet, Family.Playful
        };

        public static string Title(Family f)
        {
            switch (f)
            {
                case Family.Linear: return "Linear";
                case Family.Tactile: return "Tactile";
                case Family.Clicky: return "Clicky";
                case Family.Quiet: return "Quiet";
                case Family.Playful: return "Playful";
                default: return f.ToString();
            }
        }
    }

    public enum ClickMechanism
    {
        None,
        Jacket,
        ClickBar,
        Buckling
    }

    /// <summary>A damped sine: one resonance of the keycap / plate / case.</summary>
    public struct Mode
    {
        public double Freq;
        public double Decay; // ms (time constant)
        public double Amp;

        public Mode(double f, double decay, double amp)
        {
            Freq = f;
            Decay = decay;
            Amp = amp;
        }
    }

    public class MechParams
    {
        public Mode[] Modes = new Mode[0];
        public double TransientFreq;
        public double TransientQ = 0.8;
        public double TransientDecay = 1.2;
        public double TransientAmp = 1.0;
        public Mode? Thud = null;
        public ClickMechanism ClickKind = ClickMechanism.None;
        public double Click = 0.0;
        public double ClickFreq = 4500.0;
        public double Bump = 0.0;
        public double PreDelay = 0.0;
        public Mode? Spring = null;
        public double Rattle = 0.25;
        public double ReleaseGain = 0.4;
        public double ReleasePitch = 1.2;
        public double TopOutFreq = 0.0;   // 0 = derived from TransientFreq * ReleasePitch
        public double TopOutDecay = 0.0;  // 0 = derived from TransientDecay
        public bool Dampened = false;     // silicone top-out / bottom-out pad
        public double Lowpass = 9000.0;
        public bool Bell = false;
    }

    public enum VoiceKind
    {
        Mech,
        Bubble,
        Marimba,
        Retro
    }

    public class SwitchProfile
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public string Blurb { get; private set; }
        public Family Family { get; private set; }
        public VoiceKind Voice { get; private set; }
        public MechParams Mech { get; private set; }

        public bool Pitched
        {
            get { return Voice == VoiceKind.Marimba || Voice == VoiceKind.Retro; }
        }

        private SwitchProfile(string id, string name, string blurb, Family family, VoiceKind voice, MechParams mech)
        {
            Id = id;
            Name = name;
            Blurb = blurb;
            Family = family;
            Voice = voice;
            Mech = mech;
        }

        public static SwitchProfile ById(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return All[0];
        }

        public static readonly SwitchProfile[] All = new SwitchProfile[]
        {
            new SwitchProfile("thock", "Thock", "deep, lubed", Family.Linear, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(210, 18, 1.0),
                    new Mode(470, 12, 0.6),
                    new Mode(1050, 6, 0.3),
                    new Mode(2300, 3, 0.12)
                },
                TransientFreq = 1800, TransientDecay = 1.5, TransientAmp = 0.7,
                Thud = new Mode(105, 24, 0.7),
                Rattle = 0.15, ReleaseGain = 0.32, ReleasePitch = 1.32, TopOutFreq = 2400, TopOutDecay = 1.0,
                Dampened = true, Lowpass = 5000
            }),
            new SwitchProfile("silk", "Silk", "creamy", Family.Linear, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(340, 14, 1.0),
                    new Mode(760, 9, 0.6),
                    new Mode(1500, 5, 0.35),
                    new Mode(3100, 2.5, 0.15)
                },
                TransientFreq = 2500, TransientDecay = 1.2, TransientAmp = 0.8,
                Thud = new Mode(140, 18, 0.4),
                TopOutFreq = 3000, TopOutDecay = 0.9, Lowpass = 7000
            }),
            new SwitchProfile("marble", "Marble", "bright clack", Family.Linear, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(900, 8, 1.0),
                    new Mode(1900, 6, 0.7),
                    new Mode(3600, 4, 0.45),
                    new Mode(5200, 2, 0.2)
                },
                TransientFreq = 4500, TransientQ = 0.7, TransientDecay = 0.8, TransientAmp = 1.1,
                Thud = new Mode(180, 10, 0.2),
                ReleaseGain = 0.55, TopOutFreq = 5100, TopOutDecay = 0.7, Lowpass = 12000
            }),
            new SwitchProfile("pebble", "Pebble", "muted bump", Family.Tactile, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(300, 12, 1.0),
                    new Mode(680, 8, 0.6),
                    new Mode(1400, 4, 0.3)
                },
                TransientFreq = 2000, TransientDecay = 1.3, TransientAmp = 0.8,
                Thud = new Mode(130, 16, 0.45),
                Bump = 0.38, PreDelay = 9, TopOutFreq = 2450, TopOutDecay = 0.95, Dampened = true, Lowpass = 6000
            }),
            new SwitchProfile("cocoa", "Cocoa", "rounded bump", Family.Tactile, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(420, 11, 1.0),
                    new Mode(980, 7, 0.55),
                    new Mode(2100, 3.5, 0.3)
                },
                TransientFreq = 2800, TransientDecay = 1.0, TransientAmp = 0.9,
                Thud = new Mode(160, 12, 0.35),
                Bump = 0.55, PreDelay = 11, ReleaseGain = 0.45, TopOutFreq = 3300, TopOutDecay = 0.85, Lowpass = 8000
            }),
            new SwitchProfile("bluebird", "Bluebird", "crisp click", Family.Clicky, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(600, 8, 0.8),
                    new Mode(1400, 6, 0.5),
                    new Mode(2800, 3, 0.3)
                },
                TransientFreq = 3500, TransientAmp = 0.9,
                Thud = new Mode(150, 10, 0.3),
                ClickKind = ClickMechanism.ClickBar, Click = 1.0, ClickFreq = 5200, PreDelay = 7,
                ReleaseGain = 0.6, TopOutFreq = 4400, TopOutDecay = 0.75, Lowpass = 11000
            }),
            new SwitchProfile("spring", "Spring", "buckling spring", Family.Clicky, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(500, 10, 0.8),
                    new Mode(1300, 7, 0.5)
                },
                TransientFreq = 3000, TransientAmp = 0.9,
                Thud = new Mode(140, 14, 0.4),
                ClickKind = ClickMechanism.Buckling, Click = 0.9, ClickFreq = 3800, PreDelay = 4,
                Spring = new Mode(2400, 40, 0.18),
                Rattle = 0.35, ReleaseGain = 0.55, TopOutFreq = 3600, TopOutDecay = 0.85, Lowpass = 10000
            }),
            new SwitchProfile("typewriter", "Typewriter", "bell on return", Family.Clicky, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(180, 30, 0.8),
                    new Mode(420, 20, 0.6),
                    new Mode(1200, 10, 0.5),
                    new Mode(2600, 6, 0.4)
                },
                TransientFreq = 2800, TransientQ = 0.6, TransientDecay = 2.0, TransientAmp = 1.2,
                Thud = new Mode(90, 35, 0.8),
                ClickKind = ClickMechanism.Jacket, Click = 0.85, ClickFreq = 3000, PreDelay = 12,
                Rattle = 0.6, ReleaseGain = 0.3, TopOutFreq = 3200, TopOutDecay = 1.1, Lowpass = 9000, Bell = true
            }),
            new SwitchProfile("laptop", "Scissor", "laptop-quiet", Family.Quiet, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(1200, 4, 0.8),
                    new Mode(2600, 3, 0.5)
                },
                TransientFreq = 3800, TransientQ = 1.0, TransientDecay = 0.6, TransientAmp = 1.0,
                Rattle = 0.1, ReleaseGain = 0.3, TopOutFreq = 4200, TopOutDecay = 0.5, Dampened = true, Lowpass = 9000
            }),
            new SwitchProfile("felt", "Felt", "soft & dampened", Family.Quiet, VoiceKind.Mech, new MechParams
            {
                Modes = new Mode[]
                {
                    new Mode(260, 9, 1.0),
                    new Mode(620, 5, 0.4)
                },
                TransientFreq = 1200, TransientDecay = 1.5, TransientAmp = 0.5,
                Thud = new Mode(120, 12, 0.5),
                Rattle = 0.05, ReleaseGain = 0.2, ReleasePitch = 1.4, TopOutFreq = 1550, TopOutDecay = 1.1,
                Dampened = true, Lowpass = 2800
            }),
            new SwitchProfile("bubble", "Bubble", "pop pop", Family.Playful, VoiceKind.Bubble, null),
            new SwitchProfile("marimba", "Marimba", "keys play notes", Family.Playful, VoiceKind.Marimba, null),
            new SwitchProfile("retro", "Retro", "8-bit blips", Family.Playful, VoiceKind.Retro, null),
        };
    }

    public sealed class SoundBank
    {
        public readonly bool Pitched;
        public readonly Dictionary<KeyCategory, float[][]> Press;
        public readonly Dictionary<KeyCategory, float[][]> Release;
        public readonly Dictionary<MouseButtonKind, float[][]> MouseDown;
        public readonly Dictionary<MouseButtonKind, float[][]> MouseUp;
        private readonly Random _rng = new Random();

        public SoundBank(
            bool pitched,
            Dictionary<KeyCategory, float[][]> press,
            Dictionary<KeyCategory, float[][]> release,
            Dictionary<MouseButtonKind, float[][]> mouseDown,
            Dictionary<MouseButtonKind, float[][]> mouseUp)
        {
            Pitched = pitched;
            Press = press;
            Release = release;
            MouseDown = mouseDown;
            MouseUp = mouseUp;
        }

        public float[] GetBuffer(KeyCategory cat, bool isRelease, double x, int vkCode)
        {
            Dictionary<KeyCategory, float[][]> map = isRelease ? Release : Press;
            float[][] list;
            if (!map.TryGetValue(cat, out list) || list == null || list.Length == 0) return null;
            if (Pitched && cat == KeyCategory.Normal && !isRelease)
            {
                int i = (int)(x * list.Length);
                if (i < 0) i = 0;
                if (i >= list.Length) i = list.Length - 1;
                return list[i];
            }
            // Give each physical normal key a consistent 2-take pair so 'E' always has its own character
            if (!Pitched && cat == KeyCategory.Normal && list.Length >= 4)
            {
                uint hash = unchecked((uint)vkCode * 2654435761u);
                int baseIdx = (int)(hash % (uint)list.Length);
                int pick;
                lock (_rng)
                {
                    pick = (baseIdx + _rng.Next(2)) % list.Length;
                }
                return list[pick];
            }
            lock (_rng)
            {
                return list[_rng.Next(list.Length)];
            }
        }

        public float[] GetMouseBuffer(MouseButtonKind button, bool isRelease)
        {
            Dictionary<MouseButtonKind, float[][]> map = isRelease ? MouseUp : MouseDown;
            float[][] list;
            if (!map.TryGetValue(button, out list) || list == null || list.Length == 0) return null;
            lock (_rng)
            {
                return list[_rng.Next(list.Length)];
            }
        }
    }

    public static class Synth
    {
        public const double SampleRate = 48000.0;
        private static readonly KeyCategory[] AllCategories = new KeyCategory[]
        {
            KeyCategory.Normal, KeyCategory.Big, KeyCategory.Enter, KeyCategory.Space
        };
        private static readonly MouseButtonKind[] AllMouseButtons = new MouseButtonKind[]
        {
            MouseButtonKind.Left, MouseButtonKind.Right, MouseButtonKind.Middle, MouseButtonKind.Side
        };
        private static readonly int[] Pentatonic = new int[] { 0, 2, 4, 7, 9 };

        public static SoundBank MakeBank(SwitchProfile profile, double tone)
        {
            Random rng = new Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
            var press = new Dictionary<KeyCategory, float[][]>();
            var release = new Dictionary<KeyCategory, float[][]>();

            for (int c = 0; c < AllCategories.Length; c++)
            {
                KeyCategory cat = AllCategories[c];
                if (profile.Pitched && cat == KeyCategory.Normal)
                {
                    float[][] arr = new float[10][];
                    for (int n = 0; n < 10; n++) arr[n] = Render(profile, cat, false, n, tone, rng);
                    press[cat] = arr;
                }
                else
                {
                    int pressVariants = (cat == KeyCategory.Normal) ? 8 : 5;
                    float[][] arr = new float[pressVariants][];
                    for (int n = 0; n < pressVariants; n++) arr[n] = Render(profile, cat, false, 0, tone, rng);
                    press[cat] = arr;
                }

                float[][] rel = new float[6][];
                for (int n = 0; n < 6; n++) rel[n] = Render(profile, cat, true, 0, tone, rng);
                release[cat] = rel;
            }

            var mDown = new Dictionary<MouseButtonKind, float[][]>();
            var mUp = new Dictionary<MouseButtonKind, float[][]>();
            for (int b = 0; b < AllMouseButtons.Length; b++)
            {
                MouseButtonKind kind = AllMouseButtons[b];
                float[][] downArr = new float[4][];
                float[][] upArr = new float[3][];
                for (int i = 0; i < 4; i++) downArr[i] = RenderMouse(kind, false, tone, rng);
                for (int i = 0; i < 3; i++) upArr[i] = RenderMouse(kind, true, tone, rng);
                mDown[kind] = downArr;
                mUp[kind] = upArr;
            }

            return new SoundBank(profile.Pitched, press, release, mDown, mUp);
        }

        private static float[] Render(SwitchProfile p, KeyCategory cat, bool release, int note, double tone, Random rng)
        {
            switch (p.Voice)
            {
                case VoiceKind.Mech: return RenderMech(p.Mech, cat, release, tone, rng);
                case VoiceKind.Bubble: return RenderBubble(cat, release, tone, rng);
                case VoiceKind.Marimba: return RenderMarimba(cat, release, note, tone, rng);
                case VoiceKind.Retro: return RenderRetro(cat, release, note, tone, rng);
                default: return new float[1];
            }
        }

        private static float[] RenderMech(MechParams p, KeyCategory cat, bool release, double tone, Random rng)
        {
            bool ringsLong = p.Bell && cat == KeyCategory.Enter && !release;
            float[] samples = new float[Ms(ringsLong ? 1600 : 350)];
            double toneMul = Math.Pow(2.0, tone * 0.6);
            double fMul = toneMul * Jit(rng, 0.035);
            double dMul = 1.0;
            double gain = 1.0;

            switch (cat)
            {
                case KeyCategory.Big:
                case KeyCategory.Enter:
                    fMul *= 0.8;
                    dMul = 1.35;
                    gain = 1.05;
                    break;
                case KeyCategory.Space:
                    fMul *= 0.68;
                    dMul = 1.6;
                    gain = 1.1;
                    break;
            }

            if (release)
            {
                RenderTopOut(samples, p, cat, toneMul, fMul, dMul, ref gain, rng);
            }
            else
            {
                int t0 = 0;
                if (p.Click > 0)
                {
                    AddMechanismClick(samples, p, false, toneMul, rng);
                    t0 = Ms(p.PreDelay * Jit(rng, 0.15));
                }
                else if (p.Bump > 0)
                {
                    // Two-stage tactile bump: soft stem slide followed by rounded leaf-bump impulse
                    AddNoise(samples, 0, 2.2, p.Bump * 1.1, new Biquad(BiquadKind.Bandpass, 1100.0 * toneMul, 0.9), rng);
                    AddMode(samples, Ms(1.2), 235.0 * fMul, 5.5, p.Bump * 0.55, rng);
                    AddMode(samples, Ms(1.8), 440.0 * fMul, 3.5, p.Bump * 0.25, rng);
                    t0 = Ms(p.PreDelay * Jit(rng, 0.15));
                }

                Impact(samples, p, t0, fMul, dMul, true, rng);

                if (p.Spring.HasValue)
                {
                    Mode s = p.Spring.Value;
                    AddMode(samples, t0, s.Freq * toneMul * Jit(rng, 0.03), s.Decay * dMul, s.Amp, rng);
                    if (p.ClickKind == ClickMechanism.Buckling)
                    {
                        AddMode(samples, t0 + Ms(1.5), s.Freq * 2.04 * toneMul * Jit(rng, 0.03), s.Decay * 0.45, s.Amp * 0.35, rng);
                    }
                }

                if (cat != KeyCategory.Normal && p.Rattle > 0)
                {
                    AddStabilizerRattle(samples, t0, cat, p.Rattle, toneMul, rng);
                }

                if (ringsLong)
                {
                    double b = 2093.0 * toneMul;
                    AddMode(samples, t0 + Ms(40), b, 450.0, 0.35, rng);
                    AddMode(samples, t0 + Ms(40), b * 2.76, 150.0, 0.12, rng);
                }
            }

            return Finish(samples, gain, p.Lowpass * Math.Pow(2.0, tone));
        }

        private static void RenderTopOut(float[] samples, MechParams p, KeyCategory cat,
            double toneMul, double fMul, double dMul, ref double gain, Random rng)
        {
            double topMul = fMul * p.ReleasePitch;
            double topDecayMul = dMul * 0.62;
            int t0 = 0;

            if (p.Click > 0)
            {
                AddMechanismClick(samples, p, true, toneMul, rng);
                t0 = Ms(2.8);
            }

            // Stem colliding with upper switch housing (distinct from bottom-out case thud)
            double tickFreq = (p.TopOutFreq > 0 ? p.TopOutFreq : p.TransientFreq * p.ReleasePitch) * (fMul / toneMul) * toneMul;
            double tickDecay = (p.TopOutDecay > 0 ? p.TopOutDecay : p.TransientDecay * 0.72) * topDecayMul;
            double tickAmp = p.TransientAmp * (p.Dampened ? 1.8 : 2.6);
            AddNoise(samples, t0, tickDecay, tickAmp, new Biquad(BiquadKind.Bandpass, tickFreq, 1.05), rng);

            // Emphasize upper housing modes, attenuate deep plate modes
            for (int i = 0; i < p.Modes.Length; i++)
            {
                Mode m = p.Modes[i];
                double modeScale = (i == 0) ? 0.55 : 0.9;
                double dec = m.Decay * topDecayMul * (p.Dampened ? 0.65 : 0.85);
                AddMode(samples, t0, m.Freq * topMul * Jit(rng, 0.025), dec, m.Amp * modeScale * Jit(rng, 0.1), rng);
            }

            if (p.Spring.HasValue)
            {
                Mode s = p.Spring.Value;
                AddMode(samples, t0, s.Freq * toneMul * 1.05 * Jit(rng, 0.03), s.Decay * 0.85, s.Amp * 0.95, rng);
            }

            if (cat != KeyCategory.Normal && p.Rattle > 0)
            {
                AddNoise(samples, t0 + Ms(2.5), 0.5, p.Rattle * 1.4,
                    new Biquad(BiquadKind.Bandpass, 3100.0 * toneMul, 1.4), rng);
            }

            gain *= p.ReleaseGain;
        }

        private static void AddMechanismClick(float[] samples, MechParams p, bool release, double toneMul, Random rng)
        {
            double baseFreq = p.ClickFreq * toneMul * Jit(rng, 0.045);
            ClickMechanism kind = p.ClickKind;
            if (kind == ClickMechanism.None) kind = ClickMechanism.Jacket;

            if (kind == ClickMechanism.ClickBar)
            {
                if (release)
                {
                    // Return stroke passes back over the torsion click bar: crisp lighter double-snap
                    AddNoise(samples, 0, 0.45, p.Click * 2.2, new Biquad(BiquadKind.Bandpass, baseFreq * 1.18, 2.4), rng);
                    AddMode(samples, 0, baseFreq * 1.18, 1.8, p.Click * 0.34, rng);
                    AddMode(samples, Ms(0.9), baseFreq * 1.65, 1.2, p.Click * 0.16, rng);
                }
                else
                {
                    // Brief stem pre-travel friction -> sharp metallic click-bar snap + high overtone
                    AddNoise(samples, 0, 1.1, p.Click * 0.65, new Biquad(BiquadKind.Highpass, 2400.0 * toneMul, 0.7), rng);
                    int snapAt = Ms(1.1);
                    AddNoise(samples, snapAt, 0.5, p.Click * 4.4, new Biquad(BiquadKind.Bandpass, baseFreq, 2.3), rng);
                    AddMode(samples, snapAt, baseFreq, 2.4, p.Click * 0.58, rng);
                    AddMode(samples, snapAt, baseFreq * 1.72, 1.3, p.Click * 0.24, rng);
                }
            }
            else if (kind == ClickMechanism.Buckling)
            {
                if (release)
                {
                    AddNoise(samples, 0, 0.55, p.Click * 1.9, new Biquad(BiquadKind.Bandpass, baseFreq * 1.08, 2.0), rng);
                    AddMode(samples, 0, baseFreq * 1.08, 2.2, p.Click * 0.28, rng);
                }
                else
                {
                    // Column-buckle snap with sharp mid-high transient
                    AddNoise(samples, 0, 0.65, p.Click * 3.8, new Biquad(BiquadKind.Bandpass, baseFreq, 1.8), rng);
                    AddMode(samples, 0, baseFreq, 2.8, p.Click * 0.52, rng);
                    AddMode(samples, Ms(0.6), baseFreq * 0.62, 3.2, p.Click * 0.25, rng);
                }
            }
            else // ClickMechanism.Jacket
            {
                if (release)
                {
                    AddNoise(samples, 0, 0.55, p.Click * 2.1, new Biquad(BiquadKind.Bandpass, baseFreq * 1.12, 2.0), rng);
                    AddMode(samples, 0, baseFreq * 1.12, 1.9, p.Click * 0.3, rng);
                }
                else
                {
                    AddNoise(samples, 0, 1.0, p.Click * 0.6, new Biquad(BiquadKind.Bandpass, 1900.0 * toneMul, 1.1), rng);
                    int snapAt = Ms(0.9);
                    AddNoise(samples, snapAt, 0.7, p.Click * 4.0, new Biquad(BiquadKind.Bandpass, baseFreq, 2.0), rng);
                    AddMode(samples, snapAt, baseFreq, 2.5, p.Click * 0.5, rng);
                }
            }
        }

        private static void AddStabilizerRattle(float[] samples, int t0, KeyCategory cat, double rattle, double toneMul, Random rng)
        {
            // Metallic stabilizer wire resonance + asymmetric left/right micro-bounce
            double wireFreq = (cat == KeyCategory.Space ? 2150.0 : 2650.0) * toneMul * Jit(rng, 0.06);
            AddMode(samples, t0 + Ms(2.0), wireFreq, 7.5, rattle * 0.22, rng);
            AddMode(samples, t0 + Ms(5.0), wireFreq * 1.42, 4.5, rattle * 0.11, rng);

            int grains = (cat == KeyCategory.Space) ? 4 : 3;
            for (int r = 0; r < grains; r++)
            {
                double offset = 3.0 + r * 3.2 + rng.NextDouble() * 3.0;
                double amp = rattle * (0.55 + rng.NextDouble() * 0.75) * 2.6 / (1.0 + r * 0.35);
                AddNoise(samples, t0 + Ms(offset), 0.55, amp,
                    new Biquad(BiquadKind.Bandpass, 3400.0 * toneMul * Jit(rng, 0.08), 1.6), rng);
            }
        }

        private static void Impact(float[] samples, MechParams p, int t0, double fMul, double dMul, bool thud, Random rng)
        {
            AddNoise(samples, t0, p.TransientDecay * dMul, p.TransientAmp * 3.0,
                new Biquad(BiquadKind.Bandpass, p.TransientFreq * fMul, p.TransientQ), rng);
            for (int i = 0; i < p.Modes.Length; i++)
            {
                Mode m = p.Modes[i];
                AddMode(samples, t0, m.Freq * fMul * Jit(rng, 0.02), m.Decay * dMul, m.Amp * Jit(rng, 0.1), rng);
            }
            if (thud && p.Thud.HasValue)
            {
                Mode t = p.Thud.Value;
                AddMode(samples, t0, t.Freq * fMul, t.Decay * dMul, t.Amp, rng);
            }
        }

        private static float[] RenderBubble(KeyCategory cat, bool release, double tone, Random rng)
        {
            float[] samples = new float[Ms(200)];
            double catMul = 1.0;
            if (cat == KeyCategory.Big) catMul = 0.8;
            else if (cat == KeyCategory.Enter) catMul = 0.75;
            else if (cat == KeyCategory.Space) catMul = 0.6;

            double baseFreq = (480.0 + rng.NextDouble() * 280.0) * Math.Pow(2.0, tone * 0.6) * catMul;
            if (release)
            {
                AddSweep(samples, 0, baseFreq * 1.6, baseFreq * 2.4, 8.0, 18.0, 1.0, false);
                return Finish(samples, 0.35, 8000.0);
            }
            AddSweep(samples, 0, baseFreq, baseFreq * 1.9, 14.0, 38.0, 1.0, false);
            AddNoise(samples, 0, 0.4, 1.2, new Biquad(BiquadKind.Bandpass, 2500.0, 1.0), rng);
            return Finish(samples, 1.0, 8000.0);
        }

        private static double NoteFreq(int i)
        {
            return 523.25 * Math.Pow(2.0, (Pentatonic[i % 5] + 12 * (i / 5)) / 12.0);
        }

        private static float[] RenderMarimba(KeyCategory cat, bool release, int note, double tone, Random rng)
        {
            float[] samples = new float[Ms(release ? 100 : 1200)];
            double toneMul = Math.Pow(2.0, tone * 0.5);
            if (release)
            {
                AddNoise(samples, 0, 0.8, 0.8, new Biquad(BiquadKind.Bandpass, 1800.0, 1.0), rng);
                return Finish(samples, 0.12, 6000.0);
            }

            switch (cat)
            {
                case KeyCategory.Normal:
                    AddMarimbaBar(samples, NoteFreq(note) * toneMul, 0, 1.0, rng);
                    break;
                case KeyCategory.Big:
                    AddMarimbaBar(samples, 392.0 * toneMul, 0, 1.0, rng);
                    break;
                case KeyCategory.Space:
                    AddMarimbaBar(samples, 261.63 * toneMul, 0, 1.0, rng);
                    break;
                case KeyCategory.Enter:
                    double[] mults = new double[] { 1.0, 1.26, 1.5, 2.0 };
                    for (int k = 0; k < mults.Length; k++)
                    {
                        AddMarimbaBar(samples, 523.25 * mults[k] * toneMul, Ms(k * 45.0), 0.8, rng);
                    }
                    break;
            }
            return Finish(samples, 1.0, 9000.0);
        }

        private static void AddMarimbaBar(float[] samples, double f, int t, double amp, Random rng)
        {
            AddMode(samples, t, f, 300.0, amp, rng);
            AddMode(samples, t, f * 3.93, 70.0, 0.28 * amp, rng);
            AddMode(samples, t, f * 9.1, 18.0, 0.07 * amp, rng);
            AddNoise(samples, t, 1.5, 1.2 * amp, new Biquad(BiquadKind.Lowpass, 2500.0, 0.7), rng);
        }

        private static float[] RenderRetro(KeyCategory cat, bool release, int note, double tone, Random rng)
        {
            float[] samples = new float[Ms(release ? 60 : 400)];
            double toneMul = Math.Pow(2.0, tone * 0.5);
            if (release)
            {
                AddSweep(samples, 0, 1400.0 * toneMul, 1400.0 * toneMul, 1.0, 6.0, 1.0, true);
                return Finish(samples, 0.15, 5500.0);
            }

            switch (cat)
            {
                case KeyCategory.Normal:
                    double f = NoteFreq(note) * toneMul;
                    AddSweep(samples, 0, f * 1.5, f, 8.0, 45.0, 1.0, true);
                    break;
                case KeyCategory.Big:
                    double bf = 392.0 * toneMul;
                    AddSweep(samples, 0, bf * 1.5, bf, 8.0, 45.0, 1.0, true);
                    break;
                case KeyCategory.Space:
                    AddSweep(samples, 0, 330.0 * toneMul, 160.0 * toneMul, 30.0, 60.0, 1.0, true);
                    break;
                case KeyCategory.Enter:
                    double[] mults = new double[] { 1.0, 1.26, 1.5, 2.0 };
                    for (int k = 0; k < mults.Length; k++)
                    {
                        double ef = 523.25 * mults[k] * toneMul;
                        AddSweep(samples, Ms(k * 40.0), ef * 1.5, ef, 8.0, 45.0, 1.0, true);
                    }
                    break;
            }
            return Finish(samples, 0.8, 5500.0);
        }

        private static float[] RenderMouse(MouseButtonKind button, bool release, double tone, Random rng)
        {
            float[] samples = new float[Ms(65)];
            double toneMul = Math.Pow(2.0, tone * 0.5) * Jit(rng, 0.035);
            double relMul = release ? 1.18 : 1.0;

            double shellFreq = 1150.0;
            double contactFreq = 4200.0;
            double transientFreq = 5200.0;
            double gain = release ? 0.34 : 0.62;

            switch (button)
            {
                case MouseButtonKind.Left:
                    shellFreq = 1150.0;
                    contactFreq = 4150.0;
                    transientFreq = 5100.0;
                    break;
                case MouseButtonKind.Right:
                    shellFreq = 1320.0;
                    contactFreq = 4650.0;
                    transientFreq = 5600.0;
                    gain *= 0.94;
                    break;
                case MouseButtonKind.Middle:
                    shellFreq = 860.0;
                    contactFreq = 2650.0;
                    transientFreq = 3200.0;
                    gain *= 1.06;
                    break;
                case MouseButtonKind.Side:
                    shellFreq = 1520.0;
                    contactFreq = 3500.0;
                    transientFreq = 4200.0;
                    gain *= 0.86;
                    break;
            }

            double f = toneMul * relMul;
            // Ultra-short microswitch leaf-spring snap + shell cavity + brass contact ping
            AddNoise(samples, 0, release ? 0.3 : 0.4, release ? 2.1 : 3.2,
                new Biquad(BiquadKind.Bandpass, transientFreq * f, 1.25), rng);
            AddMode(samples, 0, contactFreq * f, release ? 1.1 : 1.7, release ? 0.75 : 1.0, rng);
            AddMode(samples, 0, contactFreq * 1.62 * f, 0.9, release ? 0.25 : 0.42, rng);
            AddMode(samples, Ms(0.3), shellFreq * f, release ? 1.8 : 3.0, release ? 0.22 : 0.38, rng);

            if (!release && button != MouseButtonKind.Middle)
            {
                // Tiny microswitch rebound tick ~2.5ms later
                AddMode(samples, Ms(2.4), contactFreq * 1.25 * toneMul, 0.7, 0.14, rng);
            }

            return Finish(samples, gain, 13000.0);
        }

        private static int Ms(double v) { return (int)(v * SampleRate / 1000.0); }

        private static double Jit(Random rng, double amount)
        {
            return 1.0 + (rng.NextDouble() * 2.0 - 1.0) * amount;
        }

        private static void AddMode(float[] samples, int start, double f, double decay, double amp, Random rng)
        {
            if (start >= samples.Length || f >= SampleRate * 0.45) return;
            int len = Math.Min(samples.Length - start, Ms(decay * 7.0));
            double w = 2.0 * Math.PI * f / SampleRate;
            double phase = rng.NextDouble() * 2.0 * Math.PI;
            double dk = Math.Exp(-1000.0 / (decay * SampleRate));
            double ak = Math.Exp(-1000.0 / (0.12 * SampleRate));
            double env = 1.0, att = 1.0;
            for (int i = 0; i < len; i++)
            {
                samples[start + i] += (float)(amp * (1.0 - att) * env * Math.Sin(w * i + phase));
                env *= dk;
                att *= ak;
            }
        }

        private static void AddNoise(float[] samples, int start, double decay, double amp, Biquad filter, Random rng)
        {
            if (start >= samples.Length) return;
            int len = Math.Min(samples.Length - start, Ms(decay * 8.0) + 256);
            double dk = Math.Exp(-1000.0 / (decay * SampleRate));
            double env = 1.0;
            for (int i = 0; i < len; i++)
            {
                float n = (float)((rng.NextDouble() * 2.0 - 1.0) * env);
                samples[start + i] += (float)amp * filter.Process(n);
                env *= dk;
            }
        }

        private static void AddSweep(float[] samples, int start, double f0, double f1,
            double sweep, double decay, double amp, bool square)
        {
            if (start >= samples.Length) return;
            int len = Math.Min(samples.Length - start, Ms(decay * 7.0));
            double dk = Math.Exp(-1000.0 / (decay * SampleRate));
            double sk = Math.Exp(-1000.0 / (sweep * SampleRate));
            double ak = Math.Exp(-1000.0 / (0.3 * SampleRate));
            double env = 1.0, sw = 1.0, att = 1.0, phase = 0.0;
            for (int i = 0; i < len; i++)
            {
                double f = f1 + (f0 - f1) * sw;
                phase += 2.0 * Math.PI * f / SampleRate;
                double s = Math.Sin(phase);
                if (square) s = s >= 0.0 ? 0.5 : -0.5;
                samples[start + i] += (float)(amp * (1.0 - att) * env * s);
                env *= dk;
                sw *= sk;
                att *= ak;
            }
        }

        private static float[] Finish(float[] input, double gain, double lowpass)
        {
            Biquad lp = new Biquad(BiquadKind.Lowpass, lowpass, 0.707);
            Biquad hp = new Biquad(BiquadKind.Highpass, 40.0, 0.707);
            float peak = 0f;
            for (int i = 0; i < input.Length; i++)
            {
                input[i] = hp.Process(lp.Process(input[i]));
                float abs = Math.Abs(input[i]);
                if (abs > peak) peak = abs;
            }
            if (peak <= 0f) return new float[] { 0f };

            int end = input.Length;
            float threshold = peak * 0.0005f;
            while (end > 1 && Math.Abs(input[end - 1]) < threshold) end--;
            end = Math.Min(input.Length, end + Ms(2.0));

            float[] trimmed = new float[end];
            float k = (float)(0.75 * gain) / peak;
            int fade = Math.Min(end, Ms(3.0));
            for (int i = 0; i < end; i++)
            {
                int fromEnd = end - 1 - i;
                float mult = fromEnd < fade ? k * fromEnd / (float)fade : k;
                trimmed[i] = input[i] * mult;
            }
            return trimmed;
        }
    }

    public enum BiquadKind
    {
        Lowpass,
        Highpass,
        Bandpass
    }

    public struct Biquad
    {
        private readonly float _b0, _b1, _b2, _a1, _a2;
        private float _z1, _z2;

        public Biquad(BiquadKind kind, double f, double q)
        {
            f = Math.Min(Math.Max(f, 20.0), Synth.SampleRate * 0.45);
            double w = 2.0 * Math.PI * f / Synth.SampleRate;
            double cw = Math.Cos(w);
            double alpha = Math.Sin(w) / (2.0 * q);
            double a0 = 1.0 + alpha;
            double nb0 = 0, nb1 = 0, nb2 = 0;
            switch (kind)
            {
                case BiquadKind.Lowpass:
                    nb0 = (1.0 - cw) / 2.0;
                    nb1 = 1.0 - cw;
                    nb2 = (1.0 - cw) / 2.0;
                    break;
                case BiquadKind.Highpass:
                    nb0 = (1.0 + cw) / 2.0;
                    nb1 = -(1.0 + cw);
                    nb2 = (1.0 + cw) / 2.0;
                    break;
                case BiquadKind.Bandpass:
                    nb0 = alpha;
                    nb1 = 0.0;
                    nb2 = -alpha;
                    break;
            }
            _b0 = (float)(nb0 / a0);
            _b1 = (float)(nb1 / a0);
            _b2 = (float)(nb2 / a0);
            _a1 = (float)(-2.0 * cw / a0);
            _a2 = (float)((1.0 - alpha) / a0);
            _z1 = 0f;
            _z2 = 0f;
        }

        public float Process(float x)
        {
            float y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return y;
        }
    }
}
