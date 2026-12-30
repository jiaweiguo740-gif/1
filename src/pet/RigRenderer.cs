using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace StarPrismPet
{
    public sealed class RigRenderer
    {
        private sealed class Particle
        {
            public UIElement Element;
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Age;
            public double Life;
            public double Gravity;
            public double StartScale;
        }

        private readonly string _suiteRoot;
        private readonly ActionCatalog _catalog;
        private readonly Random _rng = new Random();

        private readonly Grid _stageGrid;
        private readonly ScaleTransform _petScale;
        private readonly RotateTransform _petRotate;
        private readonly TranslateTransform _petTranslate;

        private readonly Grid _rigHost;
        private readonly ScaleTransform _flipTransform;
        private readonly Image _layerTail;
        private readonly RotateTransform _tailRotate;
        private readonly Image _layerBody;
        private readonly Image _layerMouthClosed;
        private readonly Image _layerBlush;
        private readonly Image _layerBlink;
        private readonly Image _layerWink;
        private readonly Image _layerAhoge;
        private readonly RotateTransform _ahogeRotate;

        private readonly Image _spriteImage;
        private readonly Canvas _particleCanvas;
        private readonly List<Particle> _particles = new List<Particle>();

        private readonly double _spriteAspect;
        private double _phase;
        private double _bounceTime = -1.0;
        private double _bounceStrength = 1.0;
        private double _dragTilt;
        private bool _floating = true;

        private double _nextBlinkIn = 2.4;
        private double _blinkRemain;
        private double _happyEyesRemain;
        private double _winkRemain;
        private double _blushLevel;
        private double _blushTarget;
        private double _tailExcite;
        private double _ahogeKick;
        private double _talkRemain;
        private double _particleEmitAccum;

        private ActionSlot _currentSlot;
        private string _activePreset = "idle";
        private double _actionRemain;

        private readonly Dictionary<string, BitmapSource[]> _spriteCache =
            new Dictionary<string, BitmapSource[]>(StringComparer.OrdinalIgnoreCase);
        private BitmapSource[] _activeFrames;
        private double _spriteFrameClock;
        private int _spriteFrameIndex;

        public RigRenderer(string suiteRoot, ActionCatalog catalog)
        {
            _suiteRoot = suiteRoot;
            _catalog = catalog;

            string rigDir = Path.Combine(suiteRoot, "assets", "default-rig");
            BitmapImage bmpBody = LoadPng(Path.Combine(rigDir, "layer_body.png"));
            BitmapImage bmpTail = LoadPng(Path.Combine(rigDir, "layer_tail.png"));
            BitmapImage bmpAhoge = LoadPng(Path.Combine(rigDir, "layer_ahoge.png"));
            BitmapImage bmpBlink = LoadPng(Path.Combine(rigDir, "layer_blink.png"));
            BitmapImage bmpWink = LoadPng(Path.Combine(rigDir, "layer_wink.png"));
            BitmapImage bmpMouth = LoadPng(Path.Combine(rigDir, "layer_mouth_closed.png"));
            BitmapImage bmpBlush = LoadPng(Path.Combine(rigDir, "layer_blush.png"));

            _spriteAspect = (double)bmpBody.PixelHeight / Math.Max(1.0, (double)bmpBody.PixelWidth);

            _stageGrid = new Grid();
            _stageGrid.Background = Brushes.Transparent;
            _stageGrid.HorizontalAlignment = HorizontalAlignment.Center;
            _stageGrid.RenderTransformOrigin = new Point(0.5, 0.90);

            _petScale = new ScaleTransform(1.0, 1.0);
            _petRotate = new RotateTransform(0.0);
            _petTranslate = new TranslateTransform(0.0, 0.0);
            TransformGroup stageTg = new TransformGroup();
            stageTg.Children.Add(_petScale);
            stageTg.Children.Add(_petRotate);
            stageTg.Children.Add(_petTranslate);
            _stageGrid.RenderTransform = stageTg;

            _rigHost = new Grid();
            _rigHost.RenderTransformOrigin = new Point(0.5, 0.5);
            _flipTransform = new ScaleTransform(1.0, 1.0);
            _rigHost.RenderTransform = _flipTransform;

            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Color.FromArgb(110, 52, 34, 110);
            shadow.BlurRadius = 14;
            shadow.ShadowDepth = 4;
            shadow.Direction = 270;
            shadow.Opacity = 0.5;
            _rigHost.Effect = shadow;

            _layerTail = MakeLayerImage(bmpTail);
            _layerTail.RenderTransformOrigin = new Point(0.6194, 0.7744);
            _tailRotate = new RotateTransform(0.0);
            _layerTail.RenderTransform = _tailRotate;

            _layerBody = MakeLayerImage(bmpBody);
            _layerMouthClosed = MakeLayerImage(bmpMouth);
            _layerMouthClosed.Opacity = 0.0;
            _layerMouthClosed.IsHitTestVisible = false;

            _layerBlush = MakeLayerImage(bmpBlush);
            _layerBlush.Opacity = 0.0;
            _layerBlush.IsHitTestVisible = false;

            _layerBlink = MakeLayerImage(bmpBlink);
            _layerBlink.Opacity = 0.0;
            _layerBlink.IsHitTestVisible = false;

            _layerWink = MakeLayerImage(bmpWink);
            _layerWink.Opacity = 0.0;
            _layerWink.IsHitTestVisible = false;

            _layerAhoge = MakeLayerImage(bmpAhoge);
            _layerAhoge.RenderTransformOrigin = new Point(0.3945, 0.0976);
            _ahogeRotate = new RotateTransform(0.0);
            _layerAhoge.RenderTransform = _ahogeRotate;

            _rigHost.Children.Add(_layerTail);
            _rigHost.Children.Add(_layerBody);
            _rigHost.Children.Add(_layerMouthClosed);
            _rigHost.Children.Add(_layerBlush);
            _rigHost.Children.Add(_layerBlink);
            _rigHost.Children.Add(_layerWink);
            _rigHost.Children.Add(_layerAhoge);

            _spriteImage = new Image();
            _spriteImage.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(_spriteImage, BitmapScalingMode.HighQuality);
            _spriteImage.Visibility = Visibility.Collapsed;
            _spriteImage.RenderTransformOrigin = new Point(0.5, 0.5);
            _spriteImage.RenderTransform = _flipTransform;

            _particleCanvas = new Canvas();
            _particleCanvas.IsHitTestVisible = false;
            _particleCanvas.ClipToBounds = false;

            _stageGrid.Children.Add(_rigHost);
            _stageGrid.Children.Add(_spriteImage);
            _stageGrid.Children.Add(_particleCanvas);

            SetSize(220);
            PlayAction(_catalog.GetEffectiveSlot("idle"), 0);
        }

        public FrameworkElement RootElement { get { return _stageGrid; } }
        public double AspectRatio { get { return _spriteAspect; } }
        public string CurrentActionKey { get { return _currentSlot != null ? _currentSlot.Key : "idle"; } }
        public bool IsSpriteModeActive { get { return _activeFrames != null && _activeFrames.Length > 0; } }

        public void SetSize(double width)
        {
            double w = Math.Max(140.0, Math.Min(400.0, width));
            double h = Math.Round(w * _spriteAspect);
            _rigHost.Width = w;
            _rigHost.Height = h;
            _spriteImage.Width = w;
            _spriteImage.Height = h;
            _particleCanvas.Width = w;
            _particleCanvas.Height = h;
        }

        public void SetFlipped(bool flipped)
        {
            _flipTransform.ScaleX = flipped ? -1.0 : 1.0;
        }

        public void SetFloating(bool floating)
        {
            _floating = floating;
            if (!floating)
            {
                _petTranslate.X = 0;
                _petTranslate.Y = 0;
                _petRotate.Angle = 0;
                _petScale.ScaleX = 1;
                _petScale.ScaleY = 1;
            }
        }

        public void SetDragTilt(double tiltDegrees)
        {
            _dragTilt = Math.Max(-18.0, Math.Min(18.0, tiltDegrees));
        }

        public void NotifyTalking(double durationSec)
        {
            _talkRemain = Math.Max(_talkRemain, durationSec);
        }

        public void TriggerBounce(double strength)
        {
            _bounceTime = 0.0;
            _bounceStrength = strength;
            _tailExcite = Math.Min(1.4, _tailExcite + 0.8 * strength);
            _ahogeKick = 1.0 * strength;
        }

        public void TriggerPat()
        {
            _happyEyesRemain = 1.6;
            _winkRemain = 0.0;
            _blushTarget = 1.0;
            TriggerBounce(1.25);
            SpawnBurst("heart", 6);
        }

        public void PlayAction(ActionSlot slot, double durationSec)
        {
            if (slot == null)
                slot = _catalog.GetEffectiveSlot("idle");

            ActionSlot effective = _catalog.GetEffectiveSlot(slot.Key);
            // Allow transient synthetic slots passed directly in tests if SpriteSheetPath exists
            if (string.Equals(slot.Mode, "spritesheet", StringComparison.OrdinalIgnoreCase))
            {
                string directPath = _catalog.ResolveSpriteFullPath(slot);
                if (!string.IsNullOrEmpty(directPath) && File.Exists(directPath))
                    effective = slot;
            }

            _currentSlot = effective;
            _actionRemain = durationSec;

            if (string.Equals(effective.Mode, "spritesheet", StringComparison.OrdinalIgnoreCase))
            {
                BitmapSource[] frames = LoadSpriteFrames(effective);
                if (frames != null && frames.Length > 0)
                {
                    _activeFrames = frames;
                    _spriteFrameIndex = 0;
                    _spriteFrameClock = 0;
                    _spriteImage.Source = frames[0];
                    _spriteImage.Visibility = Visibility.Visible;
                    _rigHost.Visibility = Visibility.Hidden;
                    return;
                }
            }

            // Layered rig + procedural preset mode
            _activeFrames = null;
            _spriteImage.Visibility = Visibility.Collapsed;
            _rigHost.Visibility = Visibility.Visible;
            _activePreset = string.IsNullOrEmpty(effective.ProceduralPreset) ? "idle" : effective.ProceduralPreset;

            if (_activePreset == "celebrate" || _activePreset == "greet")
            {
                _happyEyesRemain = 1.4;
                _blushTarget = 0.75;
                TriggerBounce(1.2);
                SpawnBurst("star", 7);
            }
            else if (_activePreset == "wink_heart")
            {
                _winkRemain = 1.4;
                _blushTarget = 0.85;
                TriggerBounce(0.85);
                SpawnBurst("heart", 5);
            }
            else if (_activePreset == "fireworks")
            {
                TriggerBounce(1.0);
                SpawnBurst("firework", 10);
            }
            else if (_activePreset == "oops")
            {
                TriggerBounce(1.1);
                SpawnBurst("spark", 6);
            }
            else if (_activePreset == "coding" || _activePreset == "terminal")
            {
                TriggerBounce(0.65);
            }
        }

        public void Tick(double dt)
        {
            if (dt <= 0) dt = 0.016;
            if (dt > 0.05) dt = 0.05;
            _phase += dt;

            if (_actionRemain > 0)
            {
                _actionRemain -= dt;
                if (_actionRemain <= 0)
                {
                    _actionRemain = 0;
                    PlayAction(_catalog.GetEffectiveSlot("idle"), 0);
                }
            }

            if (_activeFrames != null && _activeFrames.Length > 0)
            {
                double frameDur = 1.0 / Math.Max(1, _currentSlot.Fps);
                _spriteFrameClock += dt;
                while (_spriteFrameClock >= frameDur)
                {
                    _spriteFrameClock -= frameDur;
                    _spriteFrameIndex++;
                    if (_spriteFrameIndex >= _activeFrames.Length)
                    {
                        if (_currentSlot.Loop)
                        {
                            _spriteFrameIndex = 0;
                        }
                        else
                        {
                            PlayAction(_catalog.GetEffectiveSlot("idle"), 0);
                            break;
                        }
                    }
                }
                if (_activeFrames != null && _spriteFrameIndex < _activeFrames.Length)
                    _spriteImage.Source = _activeFrames[_spriteFrameIndex];
            }
            else
            {
                TickLayeredRig(dt);
            }

            TickParticles(dt);
        }

        private void TickLayeredRig(double dt)
        {
            double floatX = 0.0;
            double floatY = 0.0;
            double rot = 0.0;
            double sx = 1.0;
            double sy = 1.0;

            if (_floating)
            {
                floatY = Math.Sin(_phase * 2.0) * 5.6;
                rot = Math.Sin(_phase * 1.1) * 1.6;
                double breath = Math.Sin(_phase * 2.0 + 0.5) * 0.017;
                sy = 1.0 + breath;
                sx = 1.0 - breath * 0.55;
            }

            // Procedural preset motion overlays
            switch (_activePreset)
            {
                case "coding":
                case "terminal":
                    floatY += Math.Sin(_phase * 18.0) * 2.6;
                    rot += Math.Sin(_phase * 14.0) * 1.4;
                    EmitPeriodic(dt, 0.16, _activePreset == "terminal" ? "spark" : "code");
                    break;
                case "thinking":
                case "reading":
                    rot += Math.Sin(_phase * 2.4) * 3.2;
                    EmitPeriodic(dt, 0.30, "star");
                    break;
                case "dancing":
                case "music_hum":
                case "violin":
                    floatX += Math.Sin(_phase * 5.2) * 8.0;
                    floatY -= Math.Abs(Math.Sin(_phase * 5.2)) * 7.5;
                    rot += Math.Sin(_phase * 5.2) * 5.5;
                    EmitPeriodic(dt, 0.28, "note");
                    break;
                case "fireworks":
                case "crystal_cast":
                    EmitPeriodic(dt, 0.22, "firework");
                    break;
                case "hotpot":
                case "coffee":
                    _blushTarget = Math.Max(_blushTarget, 0.55);
                    EmitPeriodic(dt, 0.25, "steam");
                    break;
                case "oops":
                    floatX += Math.Sin(_phase * 34.0) * 4.0;
                    break;
                case "sleepy":
                    _blinkRemain = Math.Max(_blinkRemain, 0.12);
                    floatY = Math.Sin(_phase * 1.1) * 3.0;
                    EmitPeriodic(dt, 0.65, "sleep");
                    break;
                case "stretch":
                    sy += Math.Sin(_phase * 2.5) * 0.045;
                    sx -= Math.Sin(_phase * 2.5) * 0.025;
                    break;
            }

            if (_bounceTime >= 0.0)
            {
                _bounceTime += dt;
                if (_bounceTime <= 0.54)
                {
                    double env = Math.Exp(-_bounceTime * 4.0) * _bounceStrength;
                    floatY += -Math.Abs(Math.Sin(_bounceTime * 11.5)) * 22.0 * env;
                    double sq = Math.Sin(_bounceTime * 18.0) * 0.09 * env;
                    sy += sq;
                    sx -= sq * 0.82;
                }
                else
                {
                    _bounceTime = -1.0;
                }
            }

            _dragTilt += (0.0 - _dragTilt) * Math.Min(1.0, dt * 8.0);
            _petTranslate.X = floatX;
            _petTranslate.Y = floatY;
            _petRotate.Angle = rot + _dragTilt;
            _petScale.ScaleX = sx;
            _petScale.ScaleY = sy;

            // Tail & Ahoge secondary motion
            _tailExcite = Math.Max(0.0, _tailExcite - dt * 0.7);
            double tailFreq = 2.6 + _tailExcite * 6.5;
            double tailAmp = 7.5 + _tailExcite * 11.0;
            _tailRotate.Angle = Math.Sin(_phase * tailFreq) * tailAmp;

            _ahogeKick = Math.Max(0.0, _ahogeKick - dt * 1.8);
            _ahogeRotate.Angle = Math.Sin(_phase * 3.2) * 4.5 + Math.Sin(_phase * 14.0) * (10.0 * _ahogeKick);

            // 0.25s zero-ghosting crisp blink + expressions
            if (_happyEyesRemain > 0)
            {
                _happyEyesRemain -= dt;
                _layerBlink.Opacity = 1.0;
                _layerWink.Opacity = 0.0;
            }
            else if (_winkRemain > 0)
            {
                _winkRemain -= dt;
                _layerWink.Opacity = 1.0;
                _layerBlink.Opacity = 0.0;
            }
            else
            {
                _layerWink.Opacity = 0.0;
                if (_blinkRemain > 0)
                {
                    _blinkRemain -= dt;
                    _layerBlink.Opacity = _blinkRemain > 0 ? 1.0 : 0.0;
                }
                else
                {
                    _layerBlink.Opacity = 0.0;
                    _nextBlinkIn -= dt;
                    if (_nextBlinkIn <= 0)
                    {
                        _blinkRemain = 0.22; // crisp ~0.22-0.25s blink
                        _nextBlinkIn = 2.4 + _rng.NextDouble() * 3.4;
                    }
                }
            }

            // Blush decay & talking mouth
            _blushTarget = Math.Max(0.0, _blushTarget - dt * 0.22);
            _blushLevel += (_blushTarget - _blushLevel) * Math.Min(1.0, dt * 6.0);
            _layerBlush.Opacity = Math.Max(0.0, Math.Min(1.0, _blushLevel));

            if (_talkRemain > 0)
            {
                _talkRemain -= dt;
                _layerMouthClosed.Opacity = (Math.Sin(_phase * 22.0) > 0) ? 0.0 : 1.0;
            }
            else
            {
                _layerMouthClosed.Opacity = (_activePreset == "idle" || _activePreset == "sleepy") ? 0.85 : 0.0;
            }
        }

        private void EmitPeriodic(double dt, double interval, string kind)
        {
            _particleEmitAccum += dt;
            if (_particleEmitAccum >= interval)
            {
                _particleEmitAccum = 0;
                SpawnBurst(kind, 1);
            }
        }

        public void SpawnBurst(string kind, int count)
        {
            double w = _particleCanvas.Width > 0 ? _particleCanvas.Width : 220;
            double h = _particleCanvas.Height > 0 ? _particleCanvas.Height : 340;

            for (int i = 0; i < count; i++)
            {
                if (_particles.Count > 48) break;
                TextBlock tb = new TextBlock();
                tb.FontWeight = FontWeights.Bold;
                tb.FontSize = 15 + _rng.Next(0, 7);

                if (kind == "heart")
                {
                    tb.Text = "♥";
                    tb.Foreground = new SolidColorBrush(Color.FromRgb(255, 138, 184));
                }
                else if (kind == "code")
                {
                    string[] glyphs = new string[] { "</>", "{ }", "★", "01", "λ" };
                    tb.Text = glyphs[_rng.Next(glyphs.Length)];
                    tb.FontSize = 12;
                    tb.Foreground = new SolidColorBrush(Color.FromRgb(124, 224, 255));
                }
                else if (kind == "note")
                {
                    tb.Text = (_rng.Next(2) == 0) ? "♪" : "♫";
                    tb.Foreground = new SolidColorBrush(Color.FromRgb(255, 213, 128));
                }
                else if (kind == "firework")
                {
                    tb.Text = "✦";
                    Color[] palette = new Color[]
                    {
                        Color.FromRgb(255, 158, 196),
                        Color.FromRgb(255, 213, 128),
                        Color.FromRgb(124, 224, 255),
                        Color.FromRgb(210, 168, 255)
                    };
                    tb.Foreground = new SolidColorBrush(palette[_rng.Next(palette.Length)]);
                }
                else if (kind == "steam")
                {
                    tb.Text = "☁";
                    tb.Foreground = new SolidColorBrush(Color.FromArgb(180, 255, 236, 210));
                }
                else if (kind == "sleep")
                {
                    tb.Text = "Z";
                    tb.Foreground = new SolidColorBrush(Color.FromRgb(190, 198, 255));
                }
                else
                {
                    tb.Text = "✧";
                    tb.Foreground = new SolidColorBrush(Color.FromRgb(255, 213, 128));
                }

                Particle p = new Particle();
                p.Element = tb;
                p.X = w * (0.25 + _rng.NextDouble() * 0.5);
                p.Y = h * (0.18 + _rng.NextDouble() * 0.36);
                p.Vx = (_rng.NextDouble() - 0.5) * 68.0;
                p.Vy = -32.0 - _rng.NextDouble() * 52.0;
                p.Gravity = (kind == "steam" || kind == "sleep") ? -10.0 : 48.0;
                p.Life = 0.75 + _rng.NextDouble() * 0.45;
                p.StartScale = 1.0;

                Canvas.SetLeft(tb, p.X);
                Canvas.SetTop(tb, p.Y);
                _particleCanvas.Children.Add(tb);
                _particles.Add(p);
            }
        }

        private void TickParticles(double dt)
        {
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    _particleCanvas.Children.Remove(p.Element);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.Vy += p.Gravity * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                Canvas.SetLeft(p.Element, p.X);
                Canvas.SetTop(p.Element, p.Y);
                p.Element.Opacity = Math.Max(0.0, 1.0 - (p.Age / p.Life));
            }
        }

        private BitmapSource[] LoadSpriteFrames(ActionSlot slot)
        {
            string fullPath = _catalog.ResolveSpriteFullPath(slot);
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                return null;

            string cacheKey = string.Format("{0}|{1}x{2}|{3}", fullPath, slot.Cols, slot.Rows, slot.FrameCount);
            BitmapSource[] cached;
            if (_spriteCache.TryGetValue(cacheKey, out cached))
                return cached;

            try
            {
                BitmapImage sheet = LoadPng(fullPath);
                int cols = Math.Max(1, slot.Cols);
                int rows = Math.Max(1, slot.Rows);
                int fw = Math.Max(1, sheet.PixelWidth / cols);
                int fh = Math.Max(1, sheet.PixelHeight / rows);
                int total = Math.Min(cols * rows, Math.Max(1, slot.FrameCount));

                BitmapSource[] frames = new BitmapSource[total];
                for (int idx = 0; idx < total; idx++)
                {
                    int col = idx % cols;
                    int row = idx / cols;
                    CroppedBitmap crop = new CroppedBitmap(sheet, new Int32Rect(col * fw, row * fh, fw, fh));
                    crop.Freeze();
                    frames[idx] = crop;
                }
                _spriteCache[cacheKey] = frames;
                return frames;
            }
            catch
            {
                return null;
            }
        }

        private static Image MakeLayerImage(BitmapSource src)
        {
            Image img = new Image();
            img.Source = src;
            img.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        private static BitmapImage LoadPng(string fullPath)
        {
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Missing rig layer asset", fullPath);
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(fullPath, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
    }
}
