using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Microsoft.Win32;
using WpfColor = System.Windows.Media.Color;
using WpfBrush = System.Windows.Media.SolidColorBrush;

namespace Thock
{
    public sealed class ThemePalette
    {
        public bool IsDark;
        public WpfColor Accent;
        public WpfColor AccentSoft;
        public WpfBrush WindowBg;
        public WpfBrush GlassBg;
        public WpfBrush WindowBorder;
        public WpfBrush Divider;
        public WpfBrush TextPrimary;
        public WpfBrush TextSecondary;
        public WpfBrush CardBg;
        public WpfBrush CardHoverBg;
        public WpfBrush KeycapLipBg;
        public WpfBrush KeycapActiveBg;
        public WpfBrush SegmentBg;
        public WpfBrush TrackBg;
        public WpfBrush ToggleOffBg;
        public WpfBrush ButtonBg;
        public WpfBrush ButtonHoverBg;
        public WpfBrush AccentBrush;
        public WpfBrush AccentSoftBrush;

        public static ThemePalette Current()
        {
            bool isDark = true; // Pure #000000 OLED Studio monochrome high-contrast theme
            WpfColor accent = WpfColor.FromRgb(255, 255, 255);

            var p = new ThemePalette();
            p.IsDark = isDark;
            p.Accent = accent;
            p.AccentSoft = WpfColor.FromArgb(30, 255, 255, 255);
            p.AccentBrush = Freeze(new WpfBrush(accent));
            p.AccentSoftBrush = Freeze(new WpfBrush(p.AccentSoft));

            p.WindowBg = Freeze(new WpfBrush(WpfColor.FromRgb(0, 0, 0)));
            p.GlassBg = Freeze(new WpfBrush(WpfColor.FromRgb(0, 0, 0)));
            p.WindowBorder = Freeze(new WpfBrush(WpfColor.FromRgb(46, 46, 54)));
            p.Divider = Freeze(new WpfBrush(WpfColor.FromRgb(34, 34, 40)));
            p.TextPrimary = Freeze(new WpfBrush(WpfColor.FromRgb(250, 250, 252)));
            p.TextSecondary = Freeze(new WpfBrush(WpfColor.FromRgb(162, 162, 174)));
            p.CardBg = Freeze(new WpfBrush(WpfColor.FromRgb(13, 13, 16)));
            p.CardHoverBg = Freeze(new WpfBrush(WpfColor.FromRgb(26, 26, 32)));
            p.KeycapLipBg = Freeze(new WpfBrush(WpfColor.FromRgb(5, 5, 7)));
            p.KeycapActiveBg = Freeze(new WpfBrush(WpfColor.FromRgb(28, 28, 34)));
            p.SegmentBg = Freeze(new WpfBrush(WpfColor.FromRgb(16, 16, 20)));
            p.TrackBg = Freeze(new WpfBrush(WpfColor.FromRgb(42, 42, 50)));
            p.ToggleOffBg = Freeze(new WpfBrush(WpfColor.FromRgb(56, 56, 64)));
            p.ButtonBg = Freeze(new WpfBrush(WpfColor.FromRgb(20, 20, 25)));
            p.ButtonHoverBg = Freeze(new WpfBrush(WpfColor.FromRgb(36, 36, 44)));
            return p;
        }

        public static bool SystemTaskbarIsLight()
        {
            return ReadRegDword(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) != 0;
        }

        private static WpfColor ReadAccentColor(bool isDark)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM", false))
                {
                    if (key != null)
                    {
                        object raw = key.GetValue("AccentColor");
                        if (raw is int)
                        {
                            uint abgr = (uint)(int)raw;
                            byte r = (byte)(abgr & 0xFF);
                            byte g = (byte)((abgr >> 8) & 0xFF);
                            byte b = (byte)((abgr >> 16) & 0xFF);
                            if (isDark && r + g + b < 180)
                            {
                                return WpfColor.FromRgb(255, 185, 0);
                            }
                            return WpfColor.FromRgb(r, g, b);
                        }
                    }
                }
            }
            catch { }
            return isDark ? WpfColor.FromRgb(255, 185, 0) : WpfColor.FromRgb(0, 120, 212);
        }

        private static int ReadRegDword(string path, string name, int fallback)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue(name);
                        if (v is int) return (int)v;
                    }
                }
            }
            catch { }
            return fallback;
        }

        private static WpfBrush Freeze(WpfBrush b)
        {
            b.Freeze();
            return b;
        }
    }

    public static class TrayIconRenderer
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        /// <summary>Draws a custom Popcorn + Keycap icon for the Windows system tray.</summary>
        public static Icon CreateKeyboardIcon(bool enabled, bool lightTaskbar)
        {
            int size = 32;
            using (var bmp = new Bitmap(size, size))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                System.Drawing.Color keyBase = lightTaskbar
                    ? System.Drawing.Color.FromArgb(enabled ? 245 : 150, 36, 36, 40)
                    : System.Drawing.Color.FromArgb(enabled ? 245 : 140, 232, 234, 240);

                System.Drawing.Color keyInner = lightTaskbar
                    ? System.Drawing.Color.FromArgb(255, 62, 62, 68)
                    : System.Drawing.Color.FromArgb(255, 255, 255, 255);

                System.Drawing.Color butter = System.Drawing.Color.FromArgb(enabled ? 255 : 140, 255, 188, 36);
                System.Drawing.Color puff = lightTaskbar
                    ? System.Drawing.Color.FromArgb(enabled ? 255 : 150, 255, 242, 200)
                    : System.Drawing.Color.FromArgb(enabled ? 255 : 150, 255, 248, 224);

                // Popcorn lobes popping above the keycap
                using (var puffBrush = new SolidBrush(puff))
                using (var butterBrush = new SolidBrush(butter))
                {
                    g.FillEllipse(puffBrush, 6.0f, 5.0f, 9.0f, 9.0f);
                    g.FillEllipse(puffBrush, 16.5f, 5.5f, 9.0f, 9.0f);
                    g.FillEllipse(puffBrush, 11.0f, 2.0f, 10.0f, 10.0f);
                    g.FillEllipse(butterBrush, 12.2f, 6.2f, 7.6f, 6.8f);
                }

                // 3D Keycap body below
                RectangleF skirt = new RectangleF(4.0f, 13.0f, 24.0f, 15.5f);
                RectangleF face = new RectangleF(6.5f, 14.5f, 19.0f, 10.5f);

                using (GraphicsPath skirtPath = RoundedRect(skirt, 4.0f))
                using (GraphicsPath facePath = RoundedRect(face, 2.6f))
                {
                    if (enabled)
                    {
                        using (var skirtBrush = new SolidBrush(keyBase))
                        {
                            g.FillPath(skirtBrush, skirtPath);
                        }
                        using (var faceBrush = new SolidBrush(keyInner))
                        {
                            g.FillPath(faceBrush, facePath);
                        }
                        // Crisp key legend dot / active indicator
                        using (var dot = new SolidBrush(System.Drawing.Color.FromArgb(255, 48, 209, 120)))
                        {
                            g.FillEllipse(dot, 22.0f, 21.5f, 7.5f, 7.5f);
                        }
                    }
                    else
                    {
                        using (var pen = new System.Drawing.Pen(keyBase, 2.0f))
                        {
                            g.DrawPath(pen, skirtPath);
                        }
                        using (var slash = new System.Drawing.Pen(System.Drawing.Color.FromArgb(220, 220, 90, 90), 2.5f))
                        {
                            slash.StartCap = LineCap.Round;
                            slash.EndCap = LineCap.Round;
                            g.DrawLine(slash, 5.0f, 27.0f, 27.0f, 5.0f);
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
