using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using FormsScreen = System.Windows.Forms.Screen;
using FormsCursor = System.Windows.Forms.Cursor;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfCursors = System.Windows.Input.Cursors;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfOrientation = System.Windows.Controls.Orientation;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;

namespace Thock
{
    public sealed class MainWindow : Window
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct OSVERSIONINFOEX
        {
            public int dwOSVersionInfoSize;
            public int dwMajorVersion;
            public int dwMinorVersion;
            public int dwBuildNumber;
            public int dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szCSDVersion;
            public ushort wServicePackMajor;
            public ushort wServicePackMinor;
            public ushort wSuiteMask;
            public byte wProductType;
            public byte wReserved;
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("ntdll.dll")]
        private static extern int RtlGetVersion(ref OSVERSIONINFOEX versionInfo);

        private readonly AppModel _model;
        private readonly Action _onQuit;
        private readonly bool _isWin11;
        private ThemePalette _palette;

        private Family? _filterFamily = null;
        private bool _pinned = false;
        private bool _hasMovedManually = false;

        private TextBlock _badgeNameText;
        private TextBlock _badgeFamText;
        private TextBlock _wpmBadgeText;
        private TextBlock _keysCountText;
        private TextBlock _contextBadgeText;
        private Border _contextBadge;
        private TextBlock _volumeValueText;
        private TextBlock _toneReadoutText;
        private Border _pinButton;
        private TextBlock _pinText;
        private ToggleSwitchControl _enabledToggle;
        private ToggleSwitchControl _spatialToggle;
        private ToggleSwitchControl _releaseToggle;
        private ToggleSwitchControl _mouseToggle;
        private ToggleSwitchControl _mediaToggle;
        private ToggleSwitchControl _loginToggle;
        private Slider _volumeSlider;
        private Slider _toneSlider;
        private StackPanel _switchGridHost;
        private MiniKeyboardControl _miniKeyboard;
        private PulseEqualizerControl _pulseEq;

        private readonly Dictionary<string, SwitchCard> _switchCards = new Dictionary<string, SwitchCard>();
        private readonly Dictionary<CallMode, SegmentButton> _callButtons = new Dictionary<CallMode, SegmentButton>();
        private readonly List<FilterPill> _filterPills = new List<FilterPill>();

        private bool _syncingUi;
        private DateTime _lastDeactivatedUtc = DateTime.MinValue;
        private DateTime _lastShownUtc = DateTime.MinValue;

        public MainWindow(AppModel model, Action onQuit)
        {
            _model = model;
            _onQuit = onQuit;
            _palette = ThemePalette.Current();
            _isWin11 = GetWindowsBuild() >= 22000;

            Title = "PopcornKeys";
            Width = _isWin11 ? 548 : 572;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = new WpfFontFamily("Segoe UI Variable, Segoe UI");
            Background = _palette.WindowBg; // Pure #000000

            if (_isWin11)
            {
                AllowsTransparency = false;
                var chrome = new WindowChrome
                {
                    GlassFrameThickness = new Thickness(0),
                    CaptionHeight = 0,
                    ResizeBorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(0)
                };
                WindowChrome.SetWindowChrome(this, chrome);
                SourceInitialized += delegate { ApplyDwmCorners(); };
            }
            else
            {
                AllowsTransparency = true;
                Background = WpfBrushes.Transparent;
            }

            BuildUi();
            SyncFromModel();

            _model.PropertyChanged += OnModelChanged;
            _model.KeyActivity += OnKeyActivity;

            Deactivated += delegate
            {
                if (_pinned) return;
                if ((DateTime.UtcNow - _lastShownUtc).TotalMilliseconds < 450) return;
                _lastDeactivatedUtc = DateTime.UtcNow;
                Hide();
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Hide();
                    e.Handled = true;
                }
            };
        }

        private static int GetWindowsBuild()
        {
            try
            {
                var info = new OSVERSIONINFOEX();
                info.dwOSVersionInfoSize = Marshal.SizeOf(typeof(OSVERSIONINFOEX));
                if (RtlGetVersion(ref info) == 0) return info.dwBuildNumber;
            }
            catch { }
            return 0;
        }

        private void ApplyDwmCorners()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = 1;
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            }
            catch { }
        }

        public bool WasJustDeactivated()
        {
            return (DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds < 220;
        }

        public void ShowNearTray(bool nearCursor)
        {
            _lastShownUtc = DateTime.UtcNow;
            Show();
            UpdateLayout();

            if (!_hasMovedManually || !IsVisible)
            {
                PositionWindow(nearCursor);
            }

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
            Activate();
        }

        private void PositionWindow(bool nearCursor)
        {
            System.Drawing.Point cursor = FormsCursor.Position;
            FormsScreen screen = nearCursor ? FormsScreen.FromPoint(cursor) : FormsScreen.PrimaryScreen;
            System.Drawing.Rectangle work = screen.WorkingArea;

            Matrix transform = Matrix.Identity;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                transform = src.CompositionTarget.TransformFromDevice;
            }

            System.Windows.Point workTL = transform.Transform(new System.Windows.Point(work.Left, work.Top));
            System.Windows.Point workBR = transform.Transform(new System.Windows.Point(work.Right, work.Bottom));
            System.Windows.Point curDip = transform.Transform(new System.Windows.Point(cursor.X, cursor.Y));

            double w = ActualWidth > 0 ? ActualWidth : Width;
            double h = ActualHeight > 0 ? ActualHeight : 460;
            double margin = 12;

            double left;
            double top;
            if (nearCursor)
            {
                left = curDip.X - w / 2.0;
                if (left + w > workBR.X - margin) left = workBR.X - w - margin;
                if (left < workTL.X + margin) left = workTL.X + margin;

                top = (curDip.Y > (workTL.Y + workBR.Y) / 2.0)
                    ? (workBR.Y - h - margin)
                    : (workTL.Y + margin);
            }
            else
            {
                left = workBR.X - w - margin;
                top = workBR.Y - h - margin;
            }
            if (left < workTL.X + margin) left = workTL.X + margin;
            if (top < workTL.Y + margin) top = workTL.Y + margin;

            Left = left;
            Top = top;
        }

        private void BuildUi()
        {
            _switchCards.Clear();
            _callButtons.Clear();
            _filterPills.Clear();

            var root = new StackPanel { Orientation = WpfOrientation.Vertical };
            root.Children.Add(BuildHeader());

            var bodyGrid = new Grid { Margin = new Thickness(0, 2, 0, 10) };
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(252) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCol = BuildLeftSwitchesColumn();
            Grid.SetColumn(leftCol, 0);
            bodyGrid.Children.Add(leftCol);

            var rightCol = BuildRightStudioColumn();
            Grid.SetColumn(rightCol, 2);
            bodyGrid.Children.Add(rightCol);

            root.Children.Add(bodyGrid);
            root.Children.Add(BuildFooter());

            if (_isWin11)
            {
                var frame = new Border
                {
                    Background = _palette.WindowBg, // Pure #000000
                    BorderBrush = _palette.WindowBorder,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(14, 12, 14, 12),
                    Child = root
                };
                Content = frame;
            }
            else
            {
                var shadowOuter = new Border
                {
                    Padding = new Thickness(12),
                    Background = WpfBrushes.Transparent
                };
                var card = new Border
                {
                    Background = _palette.WindowBg, // Pure #000000
                    BorderBrush = _palette.WindowBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(14, 12, 14, 12),
                    Effect = new DropShadowEffect
                    {
                        Color = Colors.Black,
                        BlurRadius = 20,
                        ShadowDepth = 4,
                        Opacity = 0.65
                    },
                    Child = root
                };
                shadowOuter.Child = card;
                Content = shadowOuter;
            }
        }

        private UIElement BuildHeader()
        {
            var headerBorder = new Border
            {
                Background = WpfBrushes.Transparent,
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = WpfCursors.SizeAll
            };
            headerBorder.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    _hasMovedManually = true;
                    try { DragMove(); } catch { }
                }
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel
            {
                Orientation = WpfOrientation.Horizontal,
                VerticalAlignment = WpfVerticalAlignment.Center
            };

            // Modern Popcorn + Keycap logo next to title
            left.Children.Add(MakeHeaderLogo());

            left.Children.Add(new TextBlock
            {
                Text = "PopcornKeys",
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary,
                VerticalAlignment = WpfVerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            });

            var badgeStack = new StackPanel { Orientation = WpfOrientation.Horizontal };
            _badgeNameText = new TextBlock
            {
                FontSize = 10.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary
            };
            _badgeFamText = new TextBlock
            {
                FontSize = 10.8,
                Foreground = _palette.TextSecondary,
                Margin = new Thickness(4, 0, 0, 0)
            };
            badgeStack.Children.Add(_badgeNameText);
            badgeStack.Children.Add(_badgeFamText);

            var badge = new Border
            {
                Background = _palette.CardBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = WpfVerticalAlignment.Center,
                Child = badgeStack
            };
            left.Children.Add(badge);

            _pulseEq = new PulseEqualizerControl(_palette);
            _pulseEq.VerticalAlignment = WpfVerticalAlignment.Center;
            left.Children.Add(_pulseEq);

            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var right = new StackPanel
            {
                Orientation = WpfOrientation.Horizontal,
                VerticalAlignment = WpfVerticalAlignment.Center
            };

            var demoBtn = MakePillButton("Hear", delegate { _model.Sound.Demo(); });
            demoBtn.Margin = new Thickness(0, 0, 6, 0);
            demoBtn.ToolTip = "Play a short typing demo with the selected switch";
            right.Children.Add(demoBtn);

            _pinText = new TextBlock
            {
                Text = "Pin",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = _palette.TextSecondary
            };
            _pinButton = new Border
            {
                Background = _palette.ButtonBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = WpfCursors.Hand,
                ToolTip = "Keep PopcornKeys floating on top while you type in other apps",
                Child = _pinText
            };
            _pinButton.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _pinned = !_pinned;
                RefreshPinButton();
            };
            _pinButton.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            right.Children.Add(_pinButton);

            _enabledToggle = new ToggleSwitchControl(_palette, false);
            _enabledToggle.VerticalAlignment = WpfVerticalAlignment.Center;
            _enabledToggle.Toggled += delegate(bool val) { if (!_syncingUi) _model.Enabled = val; };
            right.Children.Add(_enabledToggle);

            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            headerBorder.Child = grid;
            return headerBorder;
        }

        private UIElement MakeHeaderLogo()
        {
            var box = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(7),
                Background = _palette.CardBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                VerticalAlignment = WpfVerticalAlignment.Center
            };

            var canvas = new Canvas { Width = 24, Height = 24 };

            // Popcorn puff lobes
            var puffBrush = new SolidColorBrush(WpfColor.FromRgb(255, 248, 224));
            var butterBrush = new SolidColorBrush(WpfColor.FromRgb(245, 190, 68));

            var l1 = new Ellipse { Width = 7.5, Height = 7.5, Fill = puffBrush };
            Canvas.SetLeft(l1, 4.5); Canvas.SetTop(l1, 4.0);
            canvas.Children.Add(l1);

            var l2 = new Ellipse { Width = 7.5, Height = 7.5, Fill = puffBrush };
            Canvas.SetLeft(l2, 12.0); Canvas.SetTop(l2, 4.2);
            canvas.Children.Add(l2);

            var l3 = new Ellipse { Width = 8.0, Height = 8.0, Fill = puffBrush };
            Canvas.SetLeft(l3, 8.0); Canvas.SetTop(l3, 1.8);
            canvas.Children.Add(l3);

            var core = new Ellipse { Width = 5.8, Height = 5.4, Fill = butterBrush };
            Canvas.SetLeft(core, 9.1); Canvas.SetTop(core, 5.2);
            canvas.Children.Add(core);

            // Keycap base
            var skirt = new Border
            {
                Width = 17,
                Height = 10.5,
                CornerRadius = new CornerRadius(2.8),
                Background = new SolidColorBrush(WpfColor.FromRgb(235, 235, 240)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(120, 120, 132)),
                BorderThickness = new Thickness(0.8, 0.8, 0.8, 2.0)
            };
            Canvas.SetLeft(skirt, 3.5); Canvas.SetTop(skirt, 11.0);
            canvas.Children.Add(skirt);

            box.Child = canvas;
            return box;
        }

        private void RefreshPinButton()
        {
            if (_pinButton == null || _pinText == null) return;
            if (_pinned)
            {
                _pinButton.Background = _palette.AccentBrush;
                _pinButton.BorderBrush = _palette.AccentBrush;
                _pinText.Text = "Pinned";
                _pinText.Foreground = new SolidColorBrush(Colors.Black);
                _pinText.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                _pinButton.Background = _palette.ButtonBg;
                _pinButton.BorderBrush = _palette.WindowBorder;
                _pinText.Text = "Pin";
                _pinText.Foreground = _palette.TextSecondary;
                _pinText.FontWeight = FontWeights.Medium;
            }
        }

        private UIElement BuildLeftSwitchesColumn()
        {
            var outer = WrapSectionCard(null, new Thickness(0));
            outer.Padding = new Thickness(9);

            var colStack = new StackPanel { Orientation = WpfOrientation.Vertical };
            colStack.Children.Add(BuildFilterBar());

            _switchGridHost = new StackPanel { Orientation = WpfOrientation.Vertical };

            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 408,
                Content = _switchGridHost
            };
            // Custom ultra-slim dark scrollbar style (completely eliminates the white Windows 7 scrollbar)
            scroller.Resources.Add(typeof(ScrollBar), BuildDarkScrollBarStyle());

            colStack.Children.Add(scroller);
            RebuildSwitchSections();

            outer.Child = colStack;
            return outer;
        }

        private Style BuildDarkScrollBarStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "<Setter Property='Width' Value='5'/>" +
                "<Setter Property='MinWidth' Value='5'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "<Grid Background='Transparent' Width='5'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                "<Track.Thumb>" +
                "<Thumb Cursor='Hand'>" +
                "<Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Border Background='#3A3A44' CornerRadius='2.5' Margin='0,2,0,2'/>" +
                "</ControlTemplate></Thumb.Template>" +
                "</Thumb>" +
                "</Track.Thumb>" +
                "</Track>" +
                "</Grid>" +
                "</ControlTemplate></Setter.Value>" +
                "</Setter>" +
                "</Style>";
            return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private UIElement BuildFilterBar()
        {
            var bar = new Border
            {
                Background = _palette.SegmentBg,
                BorderBrush = _palette.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(2),
                Margin = new Thickness(0, 0, 0, 7)
            };
            var grid = new UniformGrid { Columns = 6 };

            string[] shortTitles = new string[] { "All", "Lin", "Tac", "Clk", "Qui", "Play" };
            var allPill = new FilterPill(shortTitles[0], null, _palette, delegate(Family? fam)
            {
                _filterFamily = fam;
                RefreshFilterPills();
                RebuildSwitchSections();
                SyncFromModel();
            });
            _filterPills.Add(allPill);
            grid.Children.Add(allPill);

            for (int i = 0; i < FamilyInfo.All.Length; i++)
            {
                Family f = FamilyInfo.All[i];
                var pill = new FilterPill(shortTitles[i + 1], f, _palette, delegate(Family? fam)
                {
                    _filterFamily = fam;
                    RefreshFilterPills();
                    RebuildSwitchSections();
                    SyncFromModel();
                });
                pill.ToolTip = FamilyInfo.Title(f);
                _filterPills.Add(pill);
                grid.Children.Add(pill);
            }

            RefreshFilterPills();
            bar.Child = grid;
            return bar;
        }

        private void RefreshFilterPills()
        {
            for (int i = 0; i < _filterPills.Count; i++)
            {
                _filterPills[i].Selected = (_filterPills[i].FamilyFilter == _filterFamily);
            }
        }

        private void RebuildSwitchSections()
        {
            _switchGridHost.Children.Clear();
            _switchCards.Clear();

            var visibleFamilies = new List<Family>();
            for (int f = 0; f < FamilyInfo.All.Length; f++)
            {
                if (!_filterFamily.HasValue || _filterFamily.Value == FamilyInfo.All[f])
                {
                    visibleFamilies.Add(FamilyInfo.All[f]);
                }
            }

            for (int f = 0; f < visibleFamilies.Count; f++)
            {
                Family family = visibleFamilies[f];
                var famProfiles = new List<SwitchProfile>();
                for (int i = 0; i < SwitchProfile.All.Length; i++)
                {
                    if (SwitchProfile.All[i].Family == family) famProfiles.Add(SwitchProfile.All[i]);
                }

                var famStack = new StackPanel
                {
                    Orientation = WpfOrientation.Vertical,
                    Margin = new Thickness(0, 0, 0, f == visibleFamilies.Count - 1 ? 0 : 5)
                };

                famStack.Children.Add(new TextBlock
                {
                    Text = FamilyInfo.Title(family).ToUpperInvariant(),
                    FontSize = 8.8,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.TextSecondary,
                    Margin = new Thickness(3, 0, 0, 2.5)
                });

                var grid = new UniformGrid { Columns = 2 };
                for (int i = 0; i < famProfiles.Count; i++)
                {
                    SwitchProfile prof = famProfiles[i];
                    var btn = new SwitchCard(prof, _palette, delegate(string id)
                    {
                        if (_model.ProfileId == id)
                        {
                            _model.Sound.Demo();
                        }
                        else
                        {
                            _model.ProfileId = id;
                        }
                    });
                    _switchCards[prof.Id] = btn;
                    grid.Children.Add(btn);
                }
                famStack.Children.Add(grid);
                _switchGridHost.Children.Add(famStack);
            }
        }

        private UIElement BuildRightStudioColumn()
        {
            var stack = new StackPanel { Orientation = WpfOrientation.Vertical };

            // 1. Live Mini Keyboard Heatmap + Stats Card
            var vizStack = new StackPanel { Orientation = WpfOrientation.Vertical };
            _miniKeyboard = new MiniKeyboardControl(_palette);
            vizStack.Children.Add(_miniKeyboard);

            var statsRow = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _wpmBadgeText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary
            };
            var wpmPill = new Border
            {
                Background = _palette.SegmentBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2.5, 8, 2.5),
                Child = _wpmBadgeText
            };
            Grid.SetColumn(wpmPill, 0);
            statsRow.Children.Add(wpmPill);

            _keysCountText = new TextBlock
            {
                FontSize = 11.2,
                Foreground = _palette.TextSecondary,
                VerticalAlignment = WpfVerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(_keysCountText, 1);
            statsRow.Children.Add(_keysCountText);

            _contextBadgeText = new TextBlock
            {
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary
            };
            _contextBadge = new Border
            {
                Background = _palette.ButtonHoverBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 2, 6, 2),
                Visibility = Visibility.Collapsed,
                Child = _contextBadgeText
            };
            Grid.SetColumn(_contextBadge, 2);
            statsRow.Children.Add(_contextBadge);

            vizStack.Children.Add(statsRow);
            stack.Children.Add(WrapSectionCard(vizStack, new Thickness(0, 0, 0, 9)));

            // 2. Volume & Tone Card
            stack.Children.Add(WrapSectionCard(BuildSliders(), new Thickness(0, 0, 0, 9)));

            // 3. Toggles & Mic Mode Card
            stack.Children.Add(WrapSectionCard(BuildToggles(), new Thickness(0)));

            return stack;
        }

        private Border WrapSectionCard(UIElement child, Thickness margin)
        {
            return new Border
            {
                Background = _palette.CardBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = margin,
                Child = child
            };
        }

        private UIElement BuildSliders()
        {
            var stack = new StackPanel { Orientation = WpfOrientation.Vertical };

            var volGrid = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });

            var spk = MakeSpeakerIcon(true);
            Grid.SetColumn(spk, 0);
            volGrid.Children.Add(spk);

            _volumeSlider = MakeSlider(0.0, 1.0, 0.01, true);
            _volumeSlider.ValueChanged += delegate
            {
                if (!_syncingUi) _model.Volume = _volumeSlider.Value;
                UpdateSliderLabels();
            };
            Grid.SetColumn(_volumeSlider, 1);
            volGrid.Children.Add(_volumeSlider);

            _volumeValueText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary,
                HorizontalAlignment = WpfHorizontalAlignment.Right,
                VerticalAlignment = WpfVerticalAlignment.Center
            };
            Grid.SetColumn(_volumeValueText, 2);
            volGrid.Children.Add(_volumeValueText);
            stack.Children.Add(volGrid);

            var toneLabelGrid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            toneLabelGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toneLabelGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            toneLabelGrid.Children.Add(new TextBlock
            {
                Text = "Tone (double-click to reset)",
                FontSize = 10.5,
                Foreground = _palette.TextSecondary
            });
            _toneReadoutText = new TextBlock
            {
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary
            };
            Grid.SetColumn(_toneReadoutText, 1);
            toneLabelGrid.Children.Add(_toneReadoutText);
            stack.Children.Add(toneLabelGrid);

            var toneGrid = new Grid();
            toneGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            toneGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toneGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });

            toneGrid.Children.Add(new TextBlock
            {
                Text = "Warm",
                FontSize = 10.5,
                Foreground = _palette.TextSecondary,
                VerticalAlignment = WpfVerticalAlignment.Center
            });

            var toneHost = new Grid();
            toneHost.Children.Add(new Border
            {
                Width = 1.5,
                Height = 8,
                Background = _palette.TextSecondary,
                Opacity = 0.5,
                HorizontalAlignment = WpfHorizontalAlignment.Center,
                VerticalAlignment = WpfVerticalAlignment.Center
            });

            _toneSlider = MakeSlider(-1.0, 1.0, 0.02, false);
            _toneSlider.ValueChanged += delegate
            {
                if (_syncingUi) { UpdateSliderLabels(); return; }
                if (Math.Abs(_toneSlider.Value) < 0.06)
                {
                    _syncingUi = true;
                    _toneSlider.Value = 0.0;
                    _syncingUi = false;
                }
                _model.Tone = _toneSlider.Value;
                UpdateSliderLabels();
            };
            _toneSlider.MouseDoubleClick += delegate
            {
                _syncingUi = true;
                _toneSlider.Value = 0.0;
                _syncingUi = false;
                _model.Tone = 0.0;
                UpdateSliderLabels();
                _model.Reload(true);
            };
            _toneSlider.PreviewMouseLeftButtonUp += delegate { _model.Reload(true); };
            _toneSlider.KeyUp += delegate { _model.Reload(true); };
            toneHost.Children.Add(_toneSlider);
            Grid.SetColumn(toneHost, 1);
            toneGrid.Children.Add(toneHost);

            var bright = new TextBlock
            {
                Text = "Bright",
                FontSize = 10.5,
                Foreground = _palette.TextSecondary,
                HorizontalAlignment = WpfHorizontalAlignment.Right,
                VerticalAlignment = WpfVerticalAlignment.Center
            };
            Grid.SetColumn(bright, 2);
            toneGrid.Children.Add(bright);

            stack.Children.Add(toneGrid);
            return stack;
        }

        private UIElement BuildToggles()
        {
            var stack = new StackPanel { Orientation = WpfOrientation.Vertical };

            _spatialToggle = new ToggleSwitchControl(_palette, true);
            _spatialToggle.Toggled += delegate(bool v) { if (!_syncingUi) _model.Spatial = v; };
            stack.Children.Add(MakeToggleRow("Spatial audio", _spatialToggle));

            _releaseToggle = new ToggleSwitchControl(_palette, true);
            _releaseToggle.Toggled += delegate(bool v) { if (!_syncingUi) _model.KeyRelease = v; };
            stack.Children.Add(MakeToggleRow("Key release sound", _releaseToggle));

            _mouseToggle = new ToggleSwitchControl(_palette, true);
            _mouseToggle.Toggled += delegate(bool v) { if (!_syncingUi) _model.MouseClicks = v; };
            stack.Children.Add(MakeToggleRow("Mouse clicks", _mouseToggle));

            _mediaToggle = new ToggleSwitchControl(_palette, true);
            _mediaToggle.Toggled += delegate(bool v) { if (!_syncingUi) _model.MediaAware = v; };
            stack.Children.Add(MakeToggleRow("Softer for media & fullscreen", _mediaToggle));

            _loginToggle = new ToggleSwitchControl(_palette, true);
            _loginToggle.Toggled += delegate(bool v) { if (!_syncingUi) _model.LaunchAtLogin = v; };
            stack.Children.Add(MakeToggleRow("Launch at login", _loginToggle));

            var callGrid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            callGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            callGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            callGrid.Children.Add(new TextBlock
            {
                Text = "Mic in use",
                FontSize = 11.8,
                Foreground = _palette.TextPrimary,
                VerticalAlignment = WpfVerticalAlignment.Center
            });

            var segHost = new Border
            {
                Background = _palette.SegmentBg,
                BorderBrush = _palette.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(2),
                Width = 154
            };
            var segGrid = new UniformGrid { Columns = 3 };
            for (int i = 0; i < CallModeInfo.All.Length; i++)
            {
                CallMode mode = CallModeInfo.All[i];
                var btn = new SegmentButton(CallModeInfo.Title(mode), _palette, delegate
                {
                    _model.CallMode = mode;
                });
                _callButtons[mode] = btn;
                segGrid.Children.Add(btn);
            }
            segHost.Child = segGrid;
            Grid.SetColumn(segHost, 1);
            callGrid.Children.Add(segHost);
            stack.Children.Add(callGrid);

            return stack;
        }

        private UIElement BuildFooter()
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var kbdRow = new StackPanel
            {
                Orientation = WpfOrientation.Horizontal,
                VerticalAlignment = WpfVerticalAlignment.Center
            };
            string[] keys = new string[] { "Ctrl", "Alt", "Shift", "K" };
            for (int i = 0; i < keys.Length; i++)
            {
                kbdRow.Children.Add(MakeKbdBadge(keys[i]));
            }
            kbdRow.Children.Add(new TextBlock
            {
                Text = "to toggle sound",
                FontSize = 10.8,
                Foreground = _palette.TextSecondary,
                VerticalAlignment = WpfVerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0)
            });
            grid.Children.Add(kbdRow);

            var quitBorder = MakePillButton("Quit", delegate
            {
                if (_onQuit != null) _onQuit();
            });
            Grid.SetColumn(quitBorder, 1);
            grid.Children.Add(quitBorder);

            return grid;
        }

        private Border MakeKbdBadge(string keyText)
        {
            return new Border
            {
                Background = _palette.CardBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1, 1, 1, 2),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(0, 0, 3, 0),
                Child = new TextBlock
                {
                    Text = keyText,
                    FontSize = 9.8,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.TextPrimary
                }
            };
        }

        private Border MakePillButton(string text, Action onClick)
        {
            var border = new Border
            {
                Background = _palette.ButtonBg,
                BorderBrush = _palette.WindowBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 4, 10, 4),
                Cursor = WpfCursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = _palette.TextPrimary
                }
            };
            border.MouseEnter += delegate { border.Background = _palette.ButtonHoverBg; };
            border.MouseLeave += delegate { border.Background = _palette.ButtonBg; };
            border.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            border.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return border;
        }

        private UIElement MakeToggleRow(string title, ToggleSwitchControl toggle)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 11.8,
                Foreground = _palette.TextPrimary,
                VerticalAlignment = WpfVerticalAlignment.Center
            });

            toggle.VerticalAlignment = WpfVerticalAlignment.Center;
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);
            return grid;
        }

        private Slider MakeSlider(double min, double max, double step, bool fillAccent)
        {
            return new Slider
            {
                Minimum = min,
                Maximum = max,
                SmallChange = step,
                LargeChange = step * 5,
                IsMoveToPointEnabled = true,
                VerticalAlignment = WpfVerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0),
                Template = BuildSliderTemplate(fillAccent)
            };
        }

        private ControlTemplate BuildSliderTemplate(bool fillAccent)
        {
            WpfColor trackC = _palette.TrackBg.Color;
            string trackHex = string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", trackC.A, trackC.R, trackC.G, trackC.B);

            string decVisual = fillAccent
                ? "<RepeatButton Command='Slider.DecreaseLarge' Focusable='False' Cursor='Hand'>" +
                  "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>" +
                  "<Grid Background='Transparent'><Border Height='4' CornerRadius='2' Background='#FFFFFF' VerticalAlignment='Center'/></Grid>" +
                  "</ControlTemplate></RepeatButton.Template></RepeatButton>"
                : "<RepeatButton Command='Slider.DecreaseLarge' Opacity='0' Background='Transparent' Focusable='False'/>";

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>" +
                "<Grid VerticalAlignment='Center' Height='18'>" +
                "<Border Height='4' CornerRadius='2' Background='" + trackHex + "' VerticalAlignment='Center'/>" +
                "<Track x:Name='PART_Track'>" +
                "<Track.DecreaseRepeatButton>" + decVisual + "</Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton>" +
                "<RepeatButton Command='Slider.IncreaseLarge' Opacity='0' Background='Transparent' Focusable='False'/>" +
                "</Track.IncreaseRepeatButton>" +
                "<Track.Thumb>" +
                "<Thumb Width='14' Height='14' Cursor='Hand'>" +
                "<Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Ellipse Fill='#FFFFFF' Stroke='#000000' StrokeThickness='2'/>" +
                "</ControlTemplate></Thumb.Template>" +
                "</Thumb>" +
                "</Track.Thumb>" +
                "</Track>" +
                "</Grid>" +
                "</ControlTemplate>";
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private UIElement MakeSpeakerIcon(bool waves)
        {
            var canvas = new Canvas
            {
                Width = 16,
                Height = 14,
                HorizontalAlignment = WpfHorizontalAlignment.Left,
                VerticalAlignment = WpfVerticalAlignment.Center
            };
            var body = new Polygon
            {
                Points = new PointCollection(new System.Windows.Point[]
                {
                    new System.Windows.Point(1, 5),
                    new System.Windows.Point(4, 5),
                    new System.Windows.Point(8, 1.5),
                    new System.Windows.Point(8, 12.5),
                    new System.Windows.Point(4, 9),
                    new System.Windows.Point(1, 9)
                }),
                Fill = _palette.TextSecondary
            };
            canvas.Children.Add(body);

            if (waves)
            {
                canvas.Children.Add(new Path
                {
                    Data = Geometry.Parse("M 10,4.5 Q 12.2,7 10,9.5"),
                    Stroke = _palette.TextSecondary,
                    StrokeThickness = 1.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                canvas.Children.Add(new Path
                {
                    Data = Geometry.Parse("M 12,2.5 Q 15.2,7 12,11.5"),
                    Stroke = _palette.TextSecondary,
                    StrokeThickness = 1.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }
            return canvas;
        }

        private void UpdateSliderLabels()
        {
            if (_volumeValueText != null && _volumeSlider != null)
            {
                _volumeValueText.Text = string.Format("{0}%", (int)Math.Round(_volumeSlider.Value * 100.0));
            }
            if (_toneReadoutText != null && _toneSlider != null)
            {
                double t = _toneSlider.Value;
                if (Math.Abs(t) < 0.05) _toneReadoutText.Text = "Neutral";
                else if (t < 0) _toneReadoutText.Text = string.Format("Warm ({0:0.0})", t);
                else _toneReadoutText.Text = string.Format("Bright (+{0:0.0})", t);
            }
        }

        private void OnKeyActivity(int code, bool down)
        {
            if (!IsVisible) return;
            if (_miniKeyboard != null) _miniKeyboard.TriggerKey(code, down);
            if (down && _pulseEq != null) _pulseEq.Pulse();
        }

        private void OnModelChanged(object sender, PropertyChangedEventArgs e)
        {
            SyncFromModel();
        }

        private void SyncFromModel()
        {
            _syncingUi = true;
            try
            {
                if (_badgeNameText != null && _badgeFamText != null)
                {
                    SwitchProfile active = SwitchProfile.ById(_model.ProfileId);
                    _badgeNameText.Text = active.Name;
                    _badgeFamText.Text = "· " + FamilyInfo.Title(active.Family);
                }
                if (_wpmBadgeText != null)
                {
                    _wpmBadgeText.Text = string.Format("{0} wpm", _model.Wpm);
                    _wpmBadgeText.Foreground = _palette.TextPrimary;
                }
                if (_keysCountText != null)
                {
                    _keysCountText.Text = string.Format("{0:N0} keys today", _model.TodayCount);
                }
                if (_contextBadge != null && _contextBadgeText != null)
                {
                    string ctx = null;
                    if (_model.OnCall && _model.CallMode != CallMode.Keep)
                    {
                        ctx = _model.CallMode == CallMode.Mute ? "Muted · Call" : "Softer · Call";
                    }
                    else if (_model.MediaAware && _model.OnFullscreen)
                    {
                        ctx = "Softer · Fullscreen";
                    }
                    else if (_model.MediaAware && _model.OnMedia)
                    {
                        ctx = "Softer · Media";
                    }
                    _contextBadge.Visibility = ctx != null ? Visibility.Visible : Visibility.Collapsed;
                    if (ctx != null) _contextBadgeText.Text = ctx;
                }

                if (_enabledToggle != null) _enabledToggle.IsOn = _model.Enabled;
                if (_volumeSlider != null && !_volumeSlider.IsMouseCaptureWithin) _volumeSlider.Value = _model.Volume;
                if (_toneSlider != null && !_toneSlider.IsMouseCaptureWithin) _toneSlider.Value = _model.Tone;
                UpdateSliderLabels();
                if (_spatialToggle != null) _spatialToggle.IsOn = _model.Spatial;
                if (_releaseToggle != null) _releaseToggle.IsOn = _model.KeyRelease;
                if (_mouseToggle != null) _mouseToggle.IsOn = _model.MouseClicks;
                if (_mediaToggle != null) _mediaToggle.IsOn = _model.MediaAware;
                if (_loginToggle != null) _loginToggle.IsOn = _model.LaunchAtLogin;

                foreach (KeyValuePair<string, SwitchCard> kv in _switchCards)
                {
                    kv.Value.Selected = (kv.Key == _model.ProfileId);
                }
                foreach (KeyValuePair<CallMode, SegmentButton> kv in _callButtons)
                {
                    kv.Value.Selected = (kv.Key == _model.CallMode);
                }
            }
            finally
            {
                _syncingUi = false;
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            _model.PropertyChanged -= OnModelChanged;
            _model.KeyActivity -= OnKeyActivity;
            base.OnClosing(e);
        }

        private sealed class PulseEqualizerControl : StackPanel
        {
            private readonly Border[] _bars = new Border[5];
            private readonly double[] _levels = new double[5];
            private readonly DispatcherTimer _timer;
            private readonly Random _rng = new Random();

            public PulseEqualizerControl(ThemePalette p)
            {
                Orientation = WpfOrientation.Horizontal;
                Height = 16;
                VerticalAlignment = WpfVerticalAlignment.Center;

                for (int i = 0; i < 5; i++)
                {
                    _bars[i] = new Border
                    {
                        Width = 2.5,
                        Height = 3,
                        CornerRadius = new CornerRadius(1.2),
                        Margin = new Thickness(0, 0, 2, 0),
                        VerticalAlignment = WpfVerticalAlignment.Bottom,
                        Background = p.AccentBrush,
                        Opacity = 0.25
                    };
                    Children.Add(_bars[i]);
                }

                _timer = new DispatcherTimer(DispatcherPriority.Render, Dispatcher);
                _timer.Interval = TimeSpan.FromMilliseconds(33);
                _timer.Tick += delegate { Step(); };
            }

            public void Pulse()
            {
                for (int i = 0; i < 5; i++)
                {
                    double target = 0.35 + _rng.NextDouble() * 0.65;
                    if (target > _levels[i]) _levels[i] = target;
                }
                if (!_timer.IsEnabled) _timer.Start();
            }

            private void Step()
            {
                bool any = false;
                for (int i = 0; i < 5; i++)
                {
                    _levels[i] *= 0.80;
                    if (_levels[i] < 0.04) _levels[i] = 0.0;
                    else any = true;
                    _bars[i].Height = 3.0 + _levels[i] * 12.0;
                    _bars[i].Opacity = 0.25 + _levels[i] * 0.75;
                }
                if (!any) _timer.Stop();
            }
        }

        private sealed class MiniKeyboardControl : StackPanel
        {
            private const int ExtBit = 0x100;
            private readonly ThemePalette _p;
            private readonly Dictionary<int, Border> _keys = new Dictionary<int, Border>();
            private readonly Dictionary<int, double> _heat = new Dictionary<int, double>();
            private readonly HashSet<int> _held = new HashSet<int>();
            private readonly DispatcherTimer _animTimer;

            public MiniKeyboardControl(ThemePalette p)
            {
                _p = p;
                Orientation = WpfOrientation.Vertical;

                int[][] rows = new int[][]
                {
                    new int[] { 0xC0, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30, 0xBD, 0xBB, 0x08 },
                    new int[] { 0x09, 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x4F, 0x50, 0xDB, 0xDD, 0xDC },
                    new int[] { 0x14, 0x41, 0x53, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4B, 0x4C, 0xBA, 0xDE, 0x0D },
                    new int[] { 0xA0, 0x5A, 0x58, 0x43, 0x56, 0x42, 0x4E, 0x4D, 0xBC, 0xBE, 0xBF, 0xA1 },
                    new int[] { 0xA2, 0x5B | ExtBit, 0xA4, 0x20, 0xA5 | ExtBit, 0xA3 | ExtBit, 0x25 | ExtBit, 0x26 | ExtBit, 0x27 | ExtBit }
                };

                double[][] widths = new double[][]
                {
                    new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2 },
                    new double[] { 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5 },
                    new double[] { 1.75, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25 },
                    new double[] { 2.25, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.75 },
                    new double[] { 1.3, 1.2, 1.2, 5.8, 1.2, 1.3, 1, 1, 1 }
                };

                for (int r = 0; r < rows.Length; r++)
                {
                    var rowGrid = new Grid { Margin = new Thickness(0, 0, 0, r == rows.Length - 1 ? 0 : 2.5) };
                    for (int c = 0; c < rows[r].Length; c++)
                    {
                        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[r][c], GridUnitType.Star) });
                        int vk = rows[r][c];
                        var cap = new Border
                        {
                            Height = 11.5,
                            Margin = new Thickness(1, 0, 1, 0),
                            CornerRadius = new CornerRadius(2.4),
                            Background = p.ButtonBg,
                            BorderBrush = p.Divider,
                            BorderThickness = new Thickness(0.9)
                        };
                        Grid.SetColumn(cap, c);
                        rowGrid.Children.Add(cap);
                        _keys[vk] = cap;
                    }
                    Children.Add(rowGrid);
                }

                if (_keys.ContainsKey(0x26 | ExtBit)) _keys[0x28 | ExtBit] = _keys[0x26 | ExtBit];
                if (_keys.ContainsKey(0x0D)) _keys[0x0D | ExtBit] = _keys[0x0D];

                _animTimer = new DispatcherTimer(DispatcherPriority.Render, Dispatcher);
                _animTimer.Interval = TimeSpan.FromMilliseconds(33);
                _animTimer.Tick += delegate { FadeStep(); };
            }

            public void TriggerKey(int code, bool down)
            {
                int key = _keys.ContainsKey(code) ? code : (code & 0xFF);
                if (!_keys.ContainsKey(key)) return;

                if (down)
                {
                    _held.Add(key);
                    _heat[key] = 1.0;
                    ApplyColor(key, 1.0);
                    if (!_animTimer.IsEnabled) _animTimer.Start();
                }
                else
                {
                    _held.Remove(key);
                }
            }

            private void FadeStep()
            {
                var toRemove = new List<int>();
                var keys = new List<int>(_heat.Keys);
                for (int i = 0; i < keys.Count; i++)
                {
                    int k = keys[i];
                    if (_held.Contains(k)) continue;
                    double v = _heat[k] * 0.78;
                    if (v < 0.04)
                    {
                        toRemove.Add(k);
                        ApplyColor(k, 0.0);
                    }
                    else
                    {
                        _heat[k] = v;
                        ApplyColor(k, v);
                    }
                }
                for (int i = 0; i < toRemove.Count; i++) _heat.Remove(toRemove[i]);
                if (_heat.Count == 0 && _held.Count == 0) _animTimer.Stop();
            }

            private void ApplyColor(int key, double intensity)
            {
                Border cap = _keys[key];
                if (intensity <= 0.0)
                {
                    cap.Background = _p.ButtonBg;
                    cap.BorderBrush = _p.Divider;
                }
                else
                {
                    WpfColor baseC = _p.ButtonBg.Color;
                    byte r = (byte)(baseC.R + (255 - baseC.R) * intensity);
                    byte g = (byte)(baseC.G + (255 - baseC.G) * intensity);
                    byte b = (byte)(baseC.B + (255 - baseC.B) * intensity);
                    cap.Background = new SolidColorBrush(WpfColor.FromRgb(r, g, b));
                    cap.BorderBrush = _p.AccentBrush;
                }
            }
        }

        private sealed class FilterPill : Border
        {
            private readonly ThemePalette _p;
            private readonly TextBlock _label;
            public readonly Family? FamilyFilter;
            private bool _selected;
            private bool _hovered;

            public FilterPill(string text, Family? familyFilter, ThemePalette p, Action<Family?> onClick)
            {
                FamilyFilter = familyFilter;
                _p = p;
                CornerRadius = new CornerRadius(5);
                Padding = new Thickness(2, 4, 2, 4);
                Cursor = WpfCursors.Hand;

                _label = new TextBlock
                {
                    Text = text,
                    FontSize = 10.2,
                    HorizontalAlignment = WpfHorizontalAlignment.Center,
                    VerticalAlignment = WpfVerticalAlignment.Center
                };
                Child = _label;

                MouseEnter += delegate { _hovered = true; Refresh(); };
                MouseLeave += delegate { _hovered = false; Refresh(); };
                MouseLeftButtonUp += delegate { onClick(FamilyFilter); };
                Refresh();
            }

            public bool Selected
            {
                get { return _selected; }
                set { _selected = value; Refresh(); }
            }

            private void Refresh()
            {
                if (_selected)
                {
                    Background = _p.AccentBrush;
                    _label.Foreground = new SolidColorBrush(Colors.Black);
                    _label.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    Background = _hovered ? _p.CardHoverBg : WpfBrushes.Transparent;
                    _label.Foreground = _p.TextSecondary;
                    _label.FontWeight = FontWeights.Medium;
                }
            }
        }

        /// <summary>Clean monochrome 3D mechanical keycap card without colored dots.</summary>
        private sealed class SwitchCard : Border
        {
            private readonly ThemePalette _p;
            private readonly Border _capFace;
            private readonly Border _accentBar;
            private readonly TextBlock _nameText;
            private readonly TextBlock _blurbText;
            private bool _selected;
            private bool _hovered;
            private bool _pressed;

            public SwitchCard(SwitchProfile profile, ThemePalette p, Action<string> onClick)
            {
                _p = p;
                Margin = new Thickness(1.5);
                CornerRadius = new CornerRadius(7);
                Background = p.KeycapLipBg;
                Padding = new Thickness(1, 1, 1, 2.5);
                Cursor = WpfCursors.Hand;
                ToolTip = profile.Name + " (" + profile.Blurb + ") — click to select & hear";

                _capFace = new Border
                {
                    CornerRadius = new CornerRadius(6.5),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(7, 4.5, 6, 4.5)
                };

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                _accentBar = new Border
                {
                    Width = 3,
                    CornerRadius = new CornerRadius(1.5),
                    Margin = new Thickness(0, 1, 6, 1),
                    Background = p.AccentBrush,
                    Visibility = Visibility.Collapsed
                };
                Grid.SetColumn(_accentBar, 0);
                row.Children.Add(_accentBar);

                var stack = new StackPanel
                {
                    Orientation = WpfOrientation.Vertical,
                    HorizontalAlignment = WpfHorizontalAlignment.Left
                };
                _nameText = new TextBlock
                {
                    Text = profile.Name,
                    FontSize = 11.2,
                    FontWeight = FontWeights.Medium,
                    Foreground = p.TextPrimary
                };
                stack.Children.Add(_nameText);
                _blurbText = new TextBlock
                {
                    Text = profile.Blurb,
                    FontSize = 8.8,
                    Foreground = p.TextSecondary,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                stack.Children.Add(_blurbText);
                Grid.SetColumn(stack, 1);
                row.Children.Add(stack);

                _capFace.Child = row;
                Child = _capFace;

                MouseEnter += delegate { _hovered = true; Refresh(); };
                MouseLeave += delegate { _hovered = false; _pressed = false; Refresh(); };
                MouseLeftButtonDown += delegate { _pressed = true; Refresh(); };
                MouseLeftButtonUp += delegate { _pressed = false; Refresh(); onClick(profile.Id); };
                Refresh();
            }

            public bool Selected
            {
                get { return _selected; }
                set { _selected = value; Refresh(); }
            }

            private void Refresh()
            {
                Padding = _pressed ? new Thickness(1, 2.2, 1, 1.3) : new Thickness(1, 1, 1, 2.5);
                if (_selected)
                {
                    _capFace.Background = _p.KeycapActiveBg;
                    _capFace.BorderBrush = _p.AccentBrush;
                    _accentBar.Visibility = Visibility.Visible;
                    _nameText.FontWeight = FontWeights.SemiBold;
                    _blurbText.Foreground = _p.TextPrimary;
                }
                else
                {
                    _capFace.Background = _hovered ? _p.CardHoverBg : _p.CardBg;
                    _capFace.BorderBrush = _hovered ? _p.WindowBorder : _p.Divider;
                    _accentBar.Visibility = Visibility.Collapsed;
                    _nameText.FontWeight = FontWeights.Medium;
                    _blurbText.Foreground = _p.TextSecondary;
                }
            }
        }

        private sealed class SegmentButton : Border
        {
            private readonly ThemePalette _p;
            private readonly TextBlock _label;
            private bool _selected;
            private bool _hovered;

            public SegmentButton(string text, ThemePalette p, Action onClick)
            {
                _p = p;
                CornerRadius = new CornerRadius(5);
                Padding = new Thickness(4, 3, 4, 3);
                Cursor = WpfCursors.Hand;

                _label = new TextBlock
                {
                    Text = text,
                    FontSize = 10.6,
                    HorizontalAlignment = WpfHorizontalAlignment.Center,
                    VerticalAlignment = WpfVerticalAlignment.Center
                };
                Child = _label;

                MouseEnter += delegate { _hovered = true; Refresh(); };
                MouseLeave += delegate { _hovered = false; Refresh(); };
                MouseLeftButtonUp += delegate { onClick(); };
                Refresh();
            }

            public bool Selected
            {
                get { return _selected; }
                set { _selected = value; Refresh(); }
            }

            private void Refresh()
            {
                if (_selected)
                {
                    Background = _p.AccentBrush;
                    _label.Foreground = new SolidColorBrush(Colors.Black);
                    _label.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    Background = _hovered ? _p.CardHoverBg : WpfBrushes.Transparent;
                    _label.Foreground = _p.TextPrimary;
                    _label.FontWeight = FontWeights.Normal;
                }
            }
        }

        private sealed class ToggleSwitchControl : Border
        {
            private readonly ThemePalette _p;
            private readonly Border _pill;
            private readonly Ellipse _knob;
            private bool _isOn;

            public event Action<bool> Toggled;

            public ToggleSwitchControl(ThemePalette p, bool compact)
            {
                _p = p;
                double w = compact ? 32 : 38;
                double h = compact ? 18 : 21;
                double k = compact ? 12 : 15;

                Background = WpfBrushes.Transparent;
                Cursor = WpfCursors.Hand;

                _pill = new Border
                {
                    Width = w,
                    Height = h,
                    CornerRadius = new CornerRadius(h / 2.0),
                    Padding = new Thickness(3)
                };

                _knob = new Ellipse
                {
                    Width = k,
                    Height = k,
                    VerticalAlignment = WpfVerticalAlignment.Center
                };
                _pill.Child = _knob;
                Child = _pill;

                MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
                MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    IsOn = !_isOn;
                    Action<bool> handler = Toggled;
                    if (handler != null) handler(_isOn);
                };
                Refresh();
            }

            public bool IsOn
            {
                get { return _isOn; }
                set
                {
                    if (_isOn == value) return;
                    _isOn = value;
                    Refresh();
                }
            }

            private void Refresh()
            {
                _pill.Background = _isOn ? _p.AccentBrush : _p.ToggleOffBg;
                _knob.Fill = _isOn
                    ? new SolidColorBrush(Colors.Black)
                    : new SolidColorBrush(WpfColor.FromRgb(186, 186, 198));
                _knob.HorizontalAlignment = _isOn ? WpfHorizontalAlignment.Right : WpfHorizontalAlignment.Left;
            }
        }
    }
}
