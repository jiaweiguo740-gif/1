using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace StarPrismPet
{
    public sealed class PetWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private readonly string _suiteRoot;
        private readonly string _configPath;
        private readonly PetConfig _config;
        private readonly ActionCatalog _catalog;
        private readonly RigRenderer _rig;

        private readonly Grid _rootGrid;
        private readonly Border _bubbleBorder;
        private readonly TextBlock _bubbleText;
        private readonly Grid _orbHostLayer;
        private readonly DispatcherTimer _bubbleTimer;

        private readonly Stopwatch _frameClock = new Stopwatch();
        private double _lastFrameSec;
        private long _framesRendered;

        private bool _isDragging;
        private bool _dragMoved;
        private Point _dragStartScreen;
        private Point _winStart;
        private double _lastDragScreenX;
        private DateTime _lastClickUtc = DateTime.MinValue;

        private int _escStreak;
        private DateTime _lastEscUtc = DateTime.MinValue;

        private IntPtr _perchedHwnd = IntPtr.Zero;
        private double _perchOffsetX;
        private bool _perchOnTopEdge = true;
        private double _perchPollAccum;

        private System.Windows.Forms.NotifyIcon _trayIcon;
        private System.Windows.Forms.ToolStripMenuItem _trayResetItem;
        private System.Windows.Forms.ToolStripMenuItem _traySplashItem;
        private System.Windows.Forms.ToolStripMenuItem _trayExitItem;

        private string _lastModelName = "auto";
        private long _lastEstimatedTokens;
        private long _lastTranscriptBytes;
        private string _lastHookEventName = "Idle";
        private readonly HoverOrbsController _orbs;

        public event Action LanguageChanged;
        public event Action ContextUpdated;

        public PetWindow(string suiteRoot, string configPath, PetConfig config, ActionCatalog catalog)
        {
            _suiteRoot = suiteRoot;
            _configPath = configPath;
            _config = config;
            _catalog = catalog;

            Title = I18n.T("app.title", _config.Language);
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = _config.Topmost;
            UseLayoutRounding = true;

            _rootGrid = new Grid();
            _rootGrid.Background = Brushes.Transparent;
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(84) });
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Frosted prism speech bubble
            _bubbleBorder = new Border();
            _bubbleBorder.CornerRadius = new CornerRadius(14);
            _bubbleBorder.Padding = new Thickness(14, 8, 14, 8);
            _bubbleBorder.Margin = new Thickness(10, 4, 10, 4);
            _bubbleBorder.MaxWidth = 280;
            _bubbleBorder.HorizontalAlignment = HorizontalAlignment.Center;
            _bubbleBorder.VerticalAlignment = VerticalAlignment.Bottom;
            _bubbleBorder.Background = new SolidColorBrush(Color.FromArgb(224, 19, 23, 46));
            _bubbleBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(150, 244, 143, 177));
            _bubbleBorder.BorderThickness = new Thickness(1.2);
            _bubbleBorder.Visibility = Visibility.Hidden;
            _bubbleBorder.IsHitTestVisible = false;

            _bubbleText = new TextBlock();
            _bubbleText.Foreground = new SolidColorBrush(Color.FromRgb(238, 241, 255));
            _bubbleText.FontSize = 12.5;
            _bubbleText.TextWrapping = TextWrapping.Wrap;
            _bubbleText.TextAlignment = TextAlignment.Center;
            _bubbleBorder.Child = _bubbleText;
            Grid.SetRow(_bubbleBorder, 0);

            // Stage container (holds RigRenderer + radial HoverOrbs layer)
            Grid stageWrap = new Grid();
            stageWrap.Margin = new Thickness(44, 6, 44, 20);
            stageWrap.Background = Brushes.Transparent;
            Grid.SetRow(stageWrap, 1);

            _rig = new RigRenderer(_suiteRoot, _catalog);
            _rig.RootElement.Cursor = Cursors.Hand;

            _orbHostLayer = new Grid();
            _orbHostLayer.Background = Brushes.Transparent;

            stageWrap.Children.Add(_rig.RootElement);
            stageWrap.Children.Add(_orbHostLayer);

            _rootGrid.Children.Add(_bubbleBorder);
            _rootGrid.Children.Add(stageWrap);
            Content = _rootGrid;

            _bubbleTimer = new DispatcherTimer();
            _bubbleTimer.Interval = TimeSpan.FromSeconds(3.8);
            _bubbleTimer.Tick += delegate
            {
                _bubbleTimer.Stop();
                _bubbleBorder.Visibility = Visibility.Hidden;
            };

            _rig.RootElement.MouseLeftButtonDown += OnPetMouseLeftButtonDown;
            _rig.RootElement.MouseMove += OnPetMouseMove;
            _rig.RootElement.MouseLeftButtonUp += OnPetMouseLeftButtonUp;
            KeyDown += OnWindowKeyDown;

            ApplyConfigToVisuals();
            _orbs = new HoverOrbsController(this);
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        public string SuiteRoot { get { return _suiteRoot; } }
        public string ConfigPath { get { return _configPath; } }
        public PetConfig Config { get { return _config; } }
        public ActionCatalog Catalog { get { return _catalog; } }
        public RigRenderer Rig { get { return _rig; } }
        public Grid OrbHostLayer { get { return _orbHostLayer; } }
        public FrameworkElement StageTarget { get { return _rig.RootElement; } }
        public long FramesRendered { get { return _framesRendered; } }
        public string LastModelName { get { return _lastModelName; } }
        public long LastEstimatedTokens { get { return _lastEstimatedTokens; } }
        public long LastTranscriptBytes { get { return _lastTranscriptBytes; } }
        public string LastHookEventName { get { return _lastHookEventName; } }
        public bool IsPerched { get { return _perchedHwnd != IntPtr.Zero; } }
        public HoverOrbsController Orbs { get { return _orbs; } }

        public void ApplyConfigToVisuals()
        {
            _rig.SetSize(_config.Width);
            _rig.SetFlipped(_config.Flipped);
            _rig.SetFloating(_config.Floating);
            Opacity = _config.Opacity;
            Topmost = _config.Topmost;
            Title = I18n.T("app.title", _config.Language);
            if (!_config.PerchEnabled)
                _perchedHwnd = IntPtr.Zero;
            RefreshTrayLabels();
        }

        public void SetLanguage(string lang)
        {
            _config.Language = I18n.NormalizeLanguage(lang);
            ApplyConfigToVisuals();
            _config.Save(_configPath);
            Action handler = LanguageChanged;
            if (handler != null) handler();
        }

        public void ShowBubble(string message, double seconds)
        {
            if (string.IsNullOrEmpty(message)) return;
            _bubbleText.Text = message;
            _bubbleBorder.Visibility = Visibility.Visible;
            _rig.NotifyTalking(Math.Min(2.4, Math.Max(0.9, message.Length * 0.08)));
            _bubbleTimer.Stop();
            _bubbleTimer.Interval = TimeSpan.FromSeconds(Math.Max(1.0, seconds));
            _bubbleTimer.Start();
        }

        public void HandleHookEvent(HookEvent evt)
        {
            if (evt == null) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<HookEvent>(HandleHookEvent), evt);
                return;
            }

            if (!string.IsNullOrEmpty(evt.ModelName))
                _lastModelName = evt.ModelName;
            if (evt.EstimatedTokens > 0)
                _lastEstimatedTokens = evt.EstimatedTokens;
            if (evt.TranscriptBytes > 0)
                _lastTranscriptBytes = evt.TranscriptBytes;
            _lastHookEventName = string.IsNullOrEmpty(evt.ToolName)
                ? evt.EventName
                : (evt.EventName + " · " + evt.ToolName);

            ActionSlot slot = _catalog.ResolveForHook(evt);
            double holdSec = string.Equals(evt.EventName, "Stop", StringComparison.OrdinalIgnoreCase) ? 3.5 : 8.0;
            _rig.PlayAction(slot, holdSec);

            if (_config.AutoTalk)
            {
                if (string.Equals(slot.Key, "thinking", StringComparison.OrdinalIgnoreCase))
                    ShowBubble(I18n.T("bubble.thinking", _config.Language), 2.8);
                else if (string.Equals(slot.Key, "coding", StringComparison.OrdinalIgnoreCase))
                    ShowBubble(I18n.T("bubble.coding", _config.Language), 2.8);
                else if (string.Equals(slot.Key, "celebrate", StringComparison.OrdinalIgnoreCase))
                    ShowBubble(I18n.T("bubble.celebrate", _config.Language), 3.4);
                else if (string.Equals(slot.Key, "oops", StringComparison.OrdinalIgnoreCase))
                    ShowBubble(I18n.T("bubble.oops", _config.Language), 3.6);
            }

            Action ctxHandler = ContextUpdated;
            if (ctxHandler != null) ctxHandler();
        }

        public void MoveToBottomRight()
        {
            _perchedHwnd = IntPtr.Zero;
            Rect wa = SystemParameters.WorkArea;
            UpdateLayout();
            double ww = ActualWidth > 0 ? ActualWidth : (_config.Width + 88);
            double wh = ActualHeight > 0 ? ActualHeight : (_config.Width * _rig.AspectRatio + 110);
            Left = Math.Max(wa.Left + 8, wa.Right - ww - 20);
            Top = Math.Max(wa.Top + 8, wa.Bottom - wh - 8);
            _config.Left = Left;
            _config.Top = Top;
            _config.Save(_configPath);
        }

        public void InitSystemTray()
        {
            if (_trayIcon != null) return;
            try
            {
                _trayIcon = new System.Windows.Forms.NotifyIcon();
                _trayIcon.Text = I18n.T("app.title", _config.Language);
                string iconPng = Path.Combine(_suiteRoot, "assets", "default-rig", "gemini_catgirl.png");
                if (File.Exists(iconPng))
                {
                    using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(iconPng))
                    using (System.Drawing.Bitmap thumb = new System.Drawing.Bitmap(bmp, new System.Drawing.Size(32, 32)))
                    {
                        IntPtr hIcon = thumb.GetHicon();
                        _trayIcon.Icon = System.Drawing.Icon.FromHandle(hIcon);
                    }
                }
                else
                {
                    _trayIcon.Icon = System.Drawing.SystemIcons.Application;
                }

                System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();
                _trayResetItem = new System.Windows.Forms.ToolStripMenuItem();
                _trayResetItem.Click += delegate { Dispatcher.BeginInvoke(new Action(MoveToBottomRight)); };

                _traySplashItem = new System.Windows.Forms.ToolStripMenuItem();
                _traySplashItem.Click += delegate
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        SplashWindow.ShowSplash(1.8, _config.Language, null);
                    }));
                };

                _trayExitItem = new System.Windows.Forms.ToolStripMenuItem();
                _trayExitItem.Click += delegate { Dispatcher.BeginInvoke(new Action(Close)); };

                menu.Items.Add(_trayResetItem);
                menu.Items.Add(_traySplashItem);
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add(_trayExitItem);

                _trayIcon.ContextMenuStrip = menu;
                _trayIcon.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(MoveToBottomRight)); };
                RefreshTrayLabels();
                _trayIcon.Visible = true;
            }
            catch { }
        }

        private void RefreshTrayLabels()
        {
            if (_trayIcon == null) return;
            _trayIcon.Text = I18n.T("app.title", _config.Language);
            if (_trayResetItem != null) _trayResetItem.Text = I18n.T("tray.reset", _config.Language);
            if (_traySplashItem != null) _traySplashItem.Text = I18n.T("orb.context.splash", _config.Language);
            if (_trayExitItem != null) _trayExitItem.Text = I18n.T("tray.exit", _config.Language);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_config.Left.HasValue && _config.Top.HasValue)
            {
                Left = _config.Left.Value;
                Top = _config.Top.Value;
                ClampToScreen();
            }
            else
            {
                MoveToBottomRight();
            }

            _frameClock.Start();
            _lastFrameSec = 0;
            CompositionTarget.Rendering += OnRendering;
        }

        private void OnClosed(object sender, EventArgs e)
        {
            CompositionTarget.Rendering -= OnRendering;
            if (_trayIcon != null)
            {
                try
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                catch { }
                _trayIcon = null;
            }
        }

        private void OnRendering(object sender, EventArgs e)
        {
            double now = _frameClock.Elapsed.TotalSeconds;
            double dt = now - _lastFrameSec;
            _lastFrameSec = now;

            _rig.Tick(dt);
            _framesRendered++;

            if (_perchedHwnd != IntPtr.Zero && !_isDragging)
            {
                _perchPollAccum += dt;
                if (_perchPollAccum >= 0.05)
                {
                    _perchPollAccum = 0;
                    UpdatePerchFollow();
                }
            }
        }

        private void OnPetMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            _isDragging = true;
            _dragMoved = false;
            _perchedHwnd = IntPtr.Zero;
            _dragStartScreen = PointToScreen(e.GetPosition(this));
            _lastDragScreenX = _dragStartScreen.X;
            _winStart = new Point(Left, Top);
            _rig.RootElement.CaptureMouse();
            e.Handled = true;
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;
            Point cur = PointToScreen(e.GetPosition(this));
            double dx = cur.X - _dragStartScreen.X;
            double dy = cur.Y - _dragStartScreen.Y;
            if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)
                _dragMoved = true;

            if (_dragMoved)
            {
                Left = _winStart.X + dx;
                Top = _winStart.Y + dy;
                double vx = cur.X - _lastDragScreenX;
                _rig.SetDragTilt(-vx * 0.65);
                _lastDragScreenX = cur.X;
            }
        }

        private void OnPetMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            _rig.RootElement.ReleaseMouseCapture();

            if (_dragMoved)
            {
                ClampToScreen();
                if (_config.PerchEnabled)
                    TrySnapToWindowEdge();
                _config.Left = Left;
                _config.Top = Top;
                _config.Save(_configPath);
                return;
            }

            DateTime now = DateTime.UtcNow;
            if ((now - _lastClickUtc).TotalMilliseconds <= 340)
            {
                _lastClickUtc = DateTime.MinValue;
                _rig.TriggerPat();
                ShowBubble(I18n.T("bubble.celebrate", _config.Language), 3.0);
            }
            else
            {
                _lastClickUtc = now;
                _rig.TriggerBounce(0.9);
                ShowBubble(I18n.T("bubble.greet", _config.Language), 3.4);
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DateTime now = DateTime.UtcNow;
                if ((now - _lastEscUtc).TotalMilliseconds <= 900)
                    _escStreak++;
                else
                    _escStreak = 1;
                _lastEscUtc = now;

                if (_escStreak >= 4)
                {
                    _escStreak = 0;
                    _config.Opacity = 1.0;
                    _config.Width = 220;
                    _config.Flipped = false;
                    ApplyConfigToVisuals();
                    MoveToBottomRight();
                }
            }
        }

        private void TrySnapToWindowEdge()
        {
            IntPtr myHwnd = new WindowInteropHelper(this).Handle;
            uint myPid = (uint)Process.GetCurrentProcess().Id;
            double petBottom = Top + ActualHeight - 18;
            double petCenterX = Left + ActualWidth * 0.5;

            IntPtr bestHwnd = IntPtr.Zero;
            double bestDist = 28.0;
            double bestTop = 0;
            double bestLeft = 0;
            bool onTop = true;

            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (hWnd == myHwnd || !IsWindowVisible(hWnd) || IsIconic(hWnd))
                    return true;
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid == myPid) return true;

                RECT r;
                if (!GetWindowRect(hWnd, out r)) return true;
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                if (w < 320 || h < 200) return true;
                if (petCenterX < r.Left + 20 || petCenterX > r.Right - 20) return true;

                double dTop = Math.Abs(petBottom - r.Top);
                if (dTop < bestDist)
                {
                    bestDist = dTop;
                    bestHwnd = hWnd;
                    bestTop = r.Top - ActualHeight + 18;
                    bestLeft = r.Left;
                    onTop = true;
                }

                double innerInputLine = r.Bottom - 88;
                double dInner = Math.Abs(petBottom - innerInputLine);
                if (dInner < bestDist)
                {
                    bestDist = dInner;
                    bestHwnd = hWnd;
                    bestTop = innerInputLine - ActualHeight + 18;
                    bestLeft = r.Left;
                    onTop = false;
                }
                return true;
            }, IntPtr.Zero);

            if (bestHwnd != IntPtr.Zero)
            {
                _perchedHwnd = bestHwnd;
                _perchOnTopEdge = onTop;
                Top = bestTop;
                _perchOffsetX = Left - bestLeft;
                ClampToScreen();
            }
        }

        private void UpdatePerchFollow()
        {
            if (_perchedHwnd == IntPtr.Zero) return;
            if (!IsWindow(_perchedHwnd) || !IsWindowVisible(_perchedHwnd) || IsIconic(_perchedHwnd))
            {
                // Review Focus #4: target window closed or minimized -> cleanly detach perch
                _perchedHwnd = IntPtr.Zero;
                ClampToScreen();
                return;
            }

            RECT r;
            if (!GetWindowRect(_perchedHwnd, out r))
            {
                _perchedHwnd = IntPtr.Zero;
                return;
            }

            Left = r.Left + _perchOffsetX;
            double anchorY = _perchOnTopEdge ? r.Top : (r.Bottom - 88);
            Top = anchorY - ActualHeight + 18;
            ClampToScreen();
        }

        public void ClampToScreen()
        {
            Rect wa = SystemParameters.WorkArea;
            double ww = ActualWidth > 0 ? ActualWidth : (_config.Width + 88);
            double wh = ActualHeight > 0 ? ActualHeight : 420;
            double minL = wa.Left - ww * 0.35;
            double maxL = wa.Right - ww * 0.65;
            double minT = wa.Top - 16;
            double maxT = wa.Bottom - wh * 0.65;
            if (Left < minL) Left = minL;
            if (Left > maxL) Left = maxL;
            if (Top < minT) Top = minT;
            if (Top > maxT) Top = maxT;
        }
    }
}
