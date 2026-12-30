using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace StarPrismPet
{
    public sealed class SplashWindow : Window
    {
        private sealed class Shard
        {
            public Polygon Poly;
            public double BaseX;
            public double BaseY;
            public double AngleSpeed;
            public double DriftX;
            public double DriftY;
            public RotateTransform Rot;
            public TranslateTransform Trans;
        }

        private readonly double _durationSec;
        private readonly Action _onClosed;
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Grid _root;
        private readonly Shard[] _shards;
        private bool _closingDone;

        private SplashWindow(double durationSec, string lang, Action onClosed)
        {
            _durationSec = Math.Max(0.25, durationSec);
            _onClosed = onClosed;

            Title = "Star Prism Crystal Splash";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            Rect wa = SystemParameters.WorkArea;
            Left = wa.Left;
            Top = wa.Top;
            Width = wa.Width;
            Height = wa.Height;

            _root = new Grid();
            _root.Background = new SolidColorBrush(Color.FromArgb(96, 9, 12, 28));

            Canvas canvas = new Canvas();
            canvas.IsHitTestVisible = false;
            double cx = wa.Width * 0.5;
            double cy = wa.Height * 0.46;

            Random rng = new Random(2026);
            _shards = new Shard[18];
            Color[] colors = new Color[]
            {
                Color.FromArgb(185, 244, 143, 177),
                Color.FromArgb(185, 124, 224, 255),
                Color.FromArgb(185, 255, 213, 128),
                Color.FromArgb(170, 201, 182, 255)
            };

            for (int i = 0; i < _shards.Length; i++)
            {
                double ang = (Math.PI * 2.0 * i) / _shards.Length;
                double radius = 64.0 + (i % 3) * 48.0;
                Polygon poly = new Polygon();
                double s = 22.0 + (i % 4) * 10.0;
                poly.Points = new PointCollection
                {
                    new Point(0, -s),
                    new Point(s * 0.72, s * 0.25),
                    new Point(-s * 0.35, s * 0.85)
                };
                poly.Fill = new SolidColorBrush(colors[i % colors.Length]);
                poly.Stroke = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255));
                poly.StrokeThickness = 1.1;

                Shard sh = new Shard();
                sh.Poly = poly;
                sh.BaseX = cx + Math.Cos(ang) * radius;
                sh.BaseY = cy + Math.Sin(ang) * radius * 0.68;
                sh.DriftX = Math.Cos(ang) * (95.0 + rng.NextDouble() * 85.0);
                sh.DriftY = Math.Sin(ang) * (75.0 + rng.NextDouble() * 65.0);
                sh.AngleSpeed = (rng.NextDouble() - 0.5) * 140.0;
                sh.Rot = new RotateTransform(i * 22.0);
                sh.Trans = new TranslateTransform(sh.BaseX, sh.BaseY);

                TransformGroup tg = new TransformGroup();
                tg.Children.Add(sh.Rot);
                tg.Children.Add(sh.Trans);
                poly.RenderTransform = tg;
                canvas.Children.Add(poly);
                _shards[i] = sh;
            }

            // Center four-point Gemini prism star + title pill
            StackPanel centerBox = new StackPanel();
            centerBox.HorizontalAlignment = HorizontalAlignment.Center;
            centerBox.VerticalAlignment = VerticalAlignment.Center;
            centerBox.IsHitTestVisible = false;

            Path star = new Path();
            star.Data = Geometry.Parse("M 0,-46 C 6,-12 12,-6 46,0 C 12,6 6,12 0,46 C -6,12 -12,6 -46,0 C -12,-6 -6,-12 0,-46 Z");
            LinearGradientBrush starBrush = new LinearGradientBrush();
            starBrush.StartPoint = new Point(0, 0);
            starBrush.EndPoint = new Point(1, 1);
            starBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 158, 196), 0.0));
            starBrush.GradientStops.Add(new GradientStop(Color.FromRgb(124, 224, 255), 0.5));
            starBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 213, 128), 1.0));
            star.Fill = starBrush;
            star.HorizontalAlignment = HorizontalAlignment.Center;
            star.Margin = new Thickness(0, 0, 0, 56);

            Border pill = new Border();
            pill.CornerRadius = new CornerRadius(20);
            pill.Padding = new Thickness(24, 10, 24, 10);
            pill.Background = new SolidColorBrush(Color.FromArgb(205, 19, 23, 46));
            pill.BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 213, 128));
            pill.BorderThickness = new Thickness(1.2);

            TextBlock titleText = new TextBlock();
            titleText.Text = "✦  " + I18n.T("app.title", lang) + " · 2.0  ✦";
            titleText.Foreground = new SolidColorBrush(Color.FromRgb(242, 245, 255));
            titleText.FontSize = 18;
            titleText.FontWeight = FontWeights.SemiBold;
            pill.Child = titleText;

            centerBox.Children.Add(star);
            centerBox.Children.Add(pill);

            _root.Children.Add(canvas);
            _root.Children.Add(centerBox);
            Content = _root;

            MouseLeftButtonDown += delegate { DismissNow(); };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape || e.Key == Key.Space) DismissNow();
            };
            Loaded += OnLoaded;
            Closed += OnWindowClosed;
        }

        public static SplashWindow ShowSplash(double durationSec, string lang, Action onClosed)
        {
            SplashWindow win = new SplashWindow(durationSec, lang, onClosed);
            win.Show();
            return win;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _clock.Start();
            CompositionTarget.Rendering += OnRendering;
        }

        private void OnRendering(object sender, EventArgs e)
        {
            double t = _clock.Elapsed.TotalSeconds;
            double p = Math.Min(1.0, t / _durationSec);

            double alpha;
            if (p < 0.18)
                alpha = p / 0.18;
            else if (p > 0.72)
                alpha = Math.Max(0.0, 1.0 - ((p - 0.72) / 0.28));
            else
                alpha = 1.0;

            _root.Opacity = alpha;

            for (int i = 0; i < _shards.Length; i++)
            {
                Shard sh = _shards[i];
                sh.Rot.Angle += sh.AngleSpeed * 0.016;
                sh.Trans.X = sh.BaseX + sh.DriftX * p;
                sh.Trans.Y = sh.BaseY + sh.DriftY * p;
            }

            if (t >= _durationSec)
                DismissNow();
        }

        private void DismissNow()
        {
            if (_closingDone) return;
            _closingDone = true;
            CompositionTarget.Rendering -= OnRendering;
            try { Close(); } catch { }
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            CompositionTarget.Rendering -= OnRendering;
            if (_onClosed != null)
            {
                try { _onClosed(); } catch { }
            }
        }
    }
}
