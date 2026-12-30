using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace StarPrismPet
{
    public sealed class HoverOrbsController
    {
        private const long ReferenceContextCeiling = 512000L;

        private readonly PetWindow _pet;
        private readonly Border[] _orbButtons = new Border[4];
        private readonly DispatcherTimer _hoverShowTimer;
        private readonly DispatcherTimer _hoverHideTimer;

        private Window _popover;
        private int _activePanelIndex = -1;
        private TextBlock _liveContextReadout;
        private ProgressBar _liveContextBar;
        private TextBlock _liveModelReadout;
        private TextBlock _liveEventReadout;
        private int _selectedImportSlotId = 61;

        public HoverOrbsController(PetWindow pet)
        {
            _pet = pet;

            BuildRadialOrbs();

            _hoverShowTimer = new DispatcherTimer();
            _hoverShowTimer.Interval = TimeSpan.FromMilliseconds(180);
            _hoverShowTimer.Tick += delegate
            {
                _hoverShowTimer.Stop();
                SetOrbsVisible(true);
            };

            _hoverHideTimer = new DispatcherTimer();
            _hoverHideTimer.Interval = TimeSpan.FromMilliseconds(450);
            _hoverHideTimer.Tick += delegate
            {
                _hoverHideTimer.Stop();
                if (_popover == null && !_pet.IsMouseOver)
                    SetOrbsVisible(false);
            };

            _pet.MouseEnter += delegate
            {
                _hoverHideTimer.Stop();
                _hoverShowTimer.Start();
            };
            _pet.MouseLeave += delegate
            {
                _hoverShowTimer.Stop();
                _hoverHideTimer.Start();
            };

            _pet.LanguageChanged += OnLanguageChanged;
            _pet.ContextUpdated += RefreshLiveContextWidgets;
            _pet.LocationChanged += delegate { RepositionPopover(); };
            _pet.Closed += delegate { ClosePanel(); };
        }

        public int OrbCount { get { return _orbButtons.Length; } }

        public string GetOrbTooltip(int index)
        {
            if (index < 0 || index >= _orbButtons.Length) return "";
            object tt = _orbButtons[index].ToolTip;
            return tt != null ? tt.ToString() : "";
        }

        public string GetContextReadoutText()
        {
            long tokens = _pet.LastEstimatedTokens;
            double pct = Math.Min(100.0, (tokens * 100.0) / ReferenceContextCeiling);
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:N0} / {1:N0} tokens ({2:0.0}%)",
                tokens, ReferenceContextCeiling, pct);
        }

        public void SelectActionByKey(string key)
        {
            ActionSlot slot = _pet.Catalog.GetEffectiveSlot(key);
            if (slot != null)
            {
                _selectedImportSlotId = slot.Id;
                _pet.Rig.PlayAction(slot, 6.0);
            }
        }

        private void BuildRadialOrbs()
        {
            string[] glyphs = new string[] { "✦", "◈", "♪", "⚡" };
            Color[] accents = new Color[]
            {
                Color.FromRgb(244, 143, 177),
                Color.FromRgb(124, 224, 255),
                Color.FromRgb(255, 213, 128),
                Color.FromRgb(210, 168, 255)
            };

            // Arrange 4 orbs on left/right arcs around the character
            Thickness[] margins = new Thickness[]
            {
                new Thickness(-34, 26, 0, 0),
                new Thickness(-38, 92, 0, 0),
                new Thickness(0, 26, -34, 0),
                new Thickness(0, 92, -38, 0)
            };
            HorizontalAlignment[] hAligns = new HorizontalAlignment[]
            {
                HorizontalAlignment.Left,
                HorizontalAlignment.Left,
                HorizontalAlignment.Right,
                HorizontalAlignment.Right
            };

            for (int i = 0; i < 4; i++)
            {
                int capturedIndex = i;
                Color accent = accents[i];

                Border orb = new Border();
                orb.Width = 36;
                orb.Height = 36;
                orb.CornerRadius = new CornerRadius(18);
                orb.HorizontalAlignment = hAligns[i];
                orb.VerticalAlignment = VerticalAlignment.Top;
                orb.Margin = margins[i];
                orb.Background = new SolidColorBrush(Color.FromArgb(228, 20, 24, 48));
                orb.BorderBrush = new SolidColorBrush(accent);
                orb.BorderThickness = new Thickness(1.5);
                orb.Cursor = Cursors.Hand;
                orb.Visibility = Visibility.Hidden;

                DropShadowEffect glow = new DropShadowEffect();
                glow.Color = accent;
                glow.BlurRadius = 12;
                glow.ShadowDepth = 0;
                glow.Opacity = 0.75;
                orb.Effect = glow;

                TextBlock icon = new TextBlock();
                icon.Text = glyphs[i];
                icon.Foreground = new SolidColorBrush(accent);
                icon.FontSize = 15;
                icon.FontWeight = FontWeights.Bold;
                icon.HorizontalAlignment = HorizontalAlignment.Center;
                icon.VerticalAlignment = VerticalAlignment.Center;
                orb.Child = icon;

                orb.MouseEnter += delegate
                {
                    _hoverHideTimer.Stop();
                    orb.Background = new SolidColorBrush(Color.FromArgb(248, 34, 40, 78));
                };
                orb.MouseLeave += delegate
                {
                    orb.Background = new SolidColorBrush(Color.FromArgb(228, 20, 24, 48));
                    _hoverHideTimer.Start();
                };
                orb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (_activePanelIndex == capturedIndex && _popover != null)
                        ClosePanel();
                    else
                        OpenPanel(capturedIndex);
                };

                _orbButtons[i] = orb;
                _pet.OrbHostLayer.Children.Add(orb);
            }

            RefreshOrbTooltips();
        }

        private void RefreshOrbTooltips()
        {
            string lang = _pet.Config.Language;
            _orbButtons[0].ToolTip = I18n.T("orb.wallpaper.title", lang);
            _orbButtons[1].ToolTip = I18n.T("orb.visual.title", lang);
            _orbButtons[2].ToolTip = I18n.T("orb.actions.title", lang);
            _orbButtons[3].ToolTip = I18n.T("orb.context.title", lang);
        }

        public void SetOrbsVisible(bool visible)
        {
            Visibility v = visible ? Visibility.Visible : Visibility.Hidden;
            for (int i = 0; i < _orbButtons.Length; i++)
                _orbButtons[i].Visibility = v;
        }

        private void OnLanguageChanged()
        {
            RefreshOrbTooltips();
            if (_popover != null && _activePanelIndex >= 0)
            {
                int idx = _activePanelIndex;
                OpenPanel(idx);
            }
        }

        public void OpenPanel(int index)
        {
            ClosePanel();
            SetOrbsVisible(true);
            _activePanelIndex = index;

            Window pop = new Window();
            pop.WindowStyle = WindowStyle.None;
            pop.AllowsTransparency = true;
            pop.Background = Brushes.Transparent;
            pop.ShowInTaskbar = false;
            pop.Topmost = true;
            pop.SizeToContent = SizeToContent.Height;
            pop.Width = 336;
            pop.ResizeMode = ResizeMode.NoResize;

            Border card = new Border();
            card.Margin = new Thickness(10);
            card.CornerRadius = new CornerRadius(16);
            card.Padding = new Thickness(16, 14, 16, 16);
            card.Background = new SolidColorBrush(Color.FromArgb(242, 16, 20, 40));
            card.BorderBrush = new SolidColorBrush(Color.FromArgb(140, 124, 224, 255));
            card.BorderThickness = new Thickness(1.2);

            DropShadowEffect ds = new DropShadowEffect();
            ds.Color = Color.FromRgb(8, 10, 24);
            ds.BlurRadius = 18;
            ds.ShadowDepth = 4;
            ds.Opacity = 0.7;
            card.Effect = ds;

            StackPanel rootStack = new StackPanel();

            // Header row
            DockPanel header = new DockPanel();
            header.Margin = new Thickness(0, 0, 0, 10);

            Button closeBtn = MakeSmallButton("✕", false);
            closeBtn.Width = 26;
            closeBtn.Height = 26;
            closeBtn.Padding = new Thickness(0);
            closeBtn.Click += delegate { ClosePanel(); };
            DockPanel.SetDock(closeBtn, Dock.Right);

            string[] titleKeys = new string[]
            {
                "orb.wallpaper.title",
                "orb.visual.title",
                "orb.actions.title",
                "orb.context.title"
            };
            TextBlock hdrTitle = new TextBlock();
            hdrTitle.Text = I18n.T(titleKeys[index], _pet.Config.Language);
            hdrTitle.Foreground = new SolidColorBrush(Color.FromRgb(242, 245, 255));
            hdrTitle.FontSize = 14.5;
            hdrTitle.FontWeight = FontWeights.SemiBold;
            hdrTitle.VerticalAlignment = VerticalAlignment.Center;

            header.Children.Add(closeBtn);
            header.Children.Add(hdrTitle);
            rootStack.Children.Add(header);

            if (index == 0)
                BuildWallpaperPanel(rootStack);
            else if (index == 1)
                BuildVisualPanel(rootStack);
            else if (index == 2)
                BuildActionsPanel(rootStack);
            else
                BuildContextPanel(rootStack);

            card.Child = rootStack;
            pop.Content = card;
            pop.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) ClosePanel();
            };

            _popover = pop;
            pop.Show();
            RepositionPopover();
        }

        public void ClosePanel()
        {
            _activePanelIndex = -1;
            _liveContextReadout = null;
            _liveContextBar = null;
            _liveModelReadout = null;
            _liveEventReadout = null;
            if (_popover != null)
            {
                Window w = _popover;
                _popover = null;
                try { w.Close(); } catch { }
            }
        }

        private void RepositionPopover()
        {
            if (_popover == null) return;
            Rect wa = SystemParameters.WorkArea;
            double popW = _popover.ActualWidth > 0 ? _popover.ActualWidth : _popover.Width;
            double popH = _popover.ActualHeight > 0 ? _popover.ActualHeight : 360;

            double leftCandidate = _pet.Left - popW + 18;
            if (leftCandidate < wa.Left + 8)
                leftCandidate = _pet.Left + (_pet.ActualWidth > 0 ? _pet.ActualWidth : 280) - 18;

            double topCandidate = Math.Max(wa.Top + 12, Math.Min(wa.Bottom - popH - 12, _pet.Top + 20));
            _popover.Left = leftCandidate;
            _popover.Top = topCandidate;
        }

        private void BuildWallpaperPanel(StackPanel parent)
        {
            string lang = _pet.Config.Language;
            List<WallpaperSeriesInfo> seriesList = ThemeSync.LoadRegistry(_pet.SuiteRoot);

            StackPanel seriesBox = new StackPanel();
            seriesBox.Margin = new Thickness(0, 0, 0, 10);
            for (int i = 0; i < seriesList.Count; i++)
            {
                WallpaperSeriesInfo item = seriesList[i];
                bool isSel = string.Equals(item.Id, _pet.Config.ActiveSeries, StringComparison.OrdinalIgnoreCase);
                Button btn = MakeSmallButton("✦  " + item.GetDisplayName(lang), isSel);
                btn.HorizontalContentAlignment = HorizontalAlignment.Left;
                btn.Margin = new Thickness(0, 0, 0, 6);
                btn.Click += delegate
                {
                    _pet.Config.ActiveSeries = item.Id;
                    ApplyCurrentWallpaperAndNotify();
                    OpenPanel(0);
                };
                seriesBox.Children.Add(btn);
            }
            parent.Children.Add(seriesBox);

            // Dual-layer toggle: Dynamic vs Static
            UniformGrid layerGrid = new UniformGrid();
            layerGrid.Columns = 2;
            layerGrid.Margin = new Thickness(0, 0, 0, 10);

            bool isDyn = !string.Equals(_pet.Config.ActiveLayer, "static", StringComparison.OrdinalIgnoreCase);
            Button dynBtn = MakeSmallButton(I18n.T("orb.wallpaper.dynamic", lang), isDyn);
            dynBtn.Margin = new Thickness(0, 0, 4, 0);
            dynBtn.Click += delegate
            {
                _pet.Config.ActiveLayer = "dynamic";
                ApplyCurrentWallpaperAndNotify();
                OpenPanel(0);
            };

            Button staBtn = MakeSmallButton(I18n.T("orb.wallpaper.static", lang), !isDyn);
            staBtn.Margin = new Thickness(4, 0, 0, 0);
            staBtn.Click += delegate
            {
                _pet.Config.ActiveLayer = "static";
                ApplyCurrentWallpaperAndNotify();
                OpenPanel(0);
            };

            layerGrid.Children.Add(dynBtn);
            layerGrid.Children.Add(staBtn);
            parent.Children.Add(layerGrid);

            CheckBox syncCb = MakeCheckBox(I18n.T("orb.wallpaper.syncChat", lang), _pet.Config.SyncChatWallpaper);
            syncCb.Checked += delegate
            {
                _pet.Config.SyncChatWallpaper = true;
                ApplyCurrentWallpaperAndNotify();
            };
            syncCb.Unchecked += delegate
            {
                _pet.Config.SyncChatWallpaper = false;
                ApplyCurrentWallpaperAndNotify();
            };
            parent.Children.Add(syncCb);

            Button importBtn = MakeSmallButton("＋ " + I18n.T("orb.wallpaper.import", lang), false);
            importBtn.Margin = new Thickness(0, 10, 0, 0);
            importBtn.Click += delegate { RunImportWallpaperDialog(); };
            parent.Children.Add(importBtn);
        }

        private void BuildVisualPanel(StackPanel parent)
        {
            string lang = _pet.Config.Language;

            parent.Children.Add(MakeSliderRow(
                I18n.T("orb.visual.wpOpacity", lang),
                0.20, 1.00, _pet.Config.WallpaperOpacity,
                delegate(double v)
                {
                    _pet.Config.WallpaperOpacity = v;
                    ApplyCurrentWallpaperSilent();
                }));

            parent.Children.Add(MakeSliderRow(
                I18n.T("orb.visual.petSize", lang),
                150.0, 360.0, _pet.Config.Width,
                delegate(double v)
                {
                    _pet.Config.Width = (int)Math.Round(v);
                    _pet.ApplyConfigToVisuals();
                    _pet.Config.Save(_pet.ConfigPath);
                }));

            parent.Children.Add(MakeSliderRow(
                I18n.T("orb.visual.petOpacity", lang),
                0.35, 1.00, _pet.Config.Opacity,
                delegate(double v)
                {
                    _pet.Config.Opacity = v;
                    _pet.ApplyConfigToVisuals();
                    _pet.Config.Save(_pet.ConfigPath);
                }));

            CheckBox cbFloat = MakeCheckBox(I18n.T("orb.visual.floating", lang), _pet.Config.Floating);
            cbFloat.Checked += delegate { _pet.Config.Floating = true; _pet.ApplyConfigToVisuals(); _pet.Config.Save(_pet.ConfigPath); };
            cbFloat.Unchecked += delegate { _pet.Config.Floating = false; _pet.ApplyConfigToVisuals(); _pet.Config.Save(_pet.ConfigPath); };
            parent.Children.Add(cbFloat);

            CheckBox cbPerch = MakeCheckBox(I18n.T("orb.visual.perch", lang), _pet.Config.PerchEnabled);
            cbPerch.Checked += delegate { _pet.Config.PerchEnabled = true; _pet.ApplyConfigToVisuals(); _pet.Config.Save(_pet.ConfigPath); };
            cbPerch.Unchecked += delegate { _pet.Config.PerchEnabled = false; _pet.ApplyConfigToVisuals(); _pet.Config.Save(_pet.ConfigPath); };
            parent.Children.Add(cbPerch);

            CheckBox cbFlip = MakeCheckBox(I18n.T("orb.visual.flipped", lang), _pet.Config.Flipped);
            cbFlip.Checked += delegate { _pet.Config.Flipped = true; _pet.ApplyConfigToVisuals(); _pet.Config.Save(_pet.ConfigPath); };
            cbFlip.Unchecked += delegate { _pet.Config.Flipped = false; _pet.ApplyConfigToVisuals(); _pet.Config.Save(_pet.ConfigPath); };
            parent.Children.Add(cbFlip);

            CheckBox cbSplash = MakeCheckBox(I18n.T("orb.visual.splashOnStart", lang), _pet.Config.SplashOnStart);
            cbSplash.Checked += delegate { _pet.Config.SplashOnStart = true; _pet.Config.Save(_pet.ConfigPath); };
            cbSplash.Unchecked += delegate { _pet.Config.SplashOnStart = false; _pet.Config.Save(_pet.ConfigPath); };
            parent.Children.Add(cbSplash);

            // 5-Language Pill Bar
            UniformGrid langBar = new UniformGrid();
            langBar.Columns = 5;
            langBar.Margin = new Thickness(0, 10, 0, 0);
            string[] codes = new string[] { "zh-CN", "zh-TW", "en", "ja", "ko" };
            string[] labels = new string[] { "简", "繁", "EN", "日", "한" };
            for (int i = 0; i < codes.Length; i++)
            {
                string c = codes[i];
                bool active = string.Equals(c, _pet.Config.Language, StringComparison.OrdinalIgnoreCase);
                Button lb = MakeSmallButton(labels[i], active);
                lb.Margin = new Thickness(2, 0, 2, 0);
                lb.Click += delegate { _pet.SetLanguage(c); };
                langBar.Children.Add(lb);
            }
            parent.Children.Add(langBar);
        }

        private void BuildActionsPanel(StackPanel parent)
        {
            string lang = _pet.Config.Language;
            string currentCat = "all";

            TextBox searchBox = new TextBox();
            searchBox.Margin = new Thickness(0, 0, 0, 8);
            searchBox.Padding = new Thickness(8, 5, 8, 5);
            searchBox.Background = new SolidColorBrush(Color.FromArgb(200, 26, 31, 60));
            searchBox.Foreground = new SolidColorBrush(Color.FromRgb(238, 241, 255));
            searchBox.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 197, 209, 255));

            UniformGrid catRow = new UniformGrid();
            catRow.Columns = 5;
            catRow.Margin = new Thickness(0, 0, 0, 8);

            ScrollViewer scroller = new ScrollViewer();
            scroller.Height = 215;
            scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            StackPanel listStack = new StackPanel();
            scroller.Content = listStack;

            Action rebuildList = delegate
            {
                listStack.Children.Clear();
                string q = (searchBox.Text ?? "").Trim().ToLowerInvariant();
                IList<ActionSlot> slots = _pet.Catalog.Slots;
                for (int i = 0; i < slots.Count; i++)
                {
                    ActionSlot slot = slots[i];
                    if (currentCat != "all" && !string.Equals(slot.Category, currentCat, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string disp = slot.GetDisplayName(lang);
                    if (q.Length > 0 && !disp.ToLowerInvariant().Contains(q) && !slot.Key.ToLowerInvariant().Contains(q))
                        continue;

                    string badge = string.Equals(slot.Mode, "spritesheet", StringComparison.OrdinalIgnoreCase)
                        ? "[Custom]"
                        : (slot.BuiltinActive ? "[Live]" : "[Slot]");

                    string rowLabel = string.Format("#{0:000}  {1}  {2}", slot.Id, disp, badge);
                    ActionSlot captured = slot;
                    Button rowBtn = MakeSmallButton(rowLabel, string.Equals(_pet.Rig.CurrentActionKey, slot.Key, StringComparison.OrdinalIgnoreCase));
                    rowBtn.HorizontalContentAlignment = HorizontalAlignment.Left;
                    rowBtn.Margin = new Thickness(0, 0, 4, 4);
                    rowBtn.Click += delegate
                    {
                        _selectedImportSlotId = captured.Id;
                        _pet.Rig.PlayAction(captured, 6.0);
                    };
                    listStack.Children.Add(rowBtn);
                }
            };

            string[] cats = new string[] { "all", "work", "perform", "daily", "custom" };
            string[] catLabels = new string[] { "106", "Work", "Show", "Daily", "DIY" };
            for (int i = 0; i < cats.Length; i++)
            {
                string catKey = cats[i];
                Button cb = MakeSmallButton(catLabels[i], i == 0);
                cb.Margin = new Thickness(1, 0, 1, 0);
                cb.Click += delegate
                {
                    currentCat = catKey;
                    rebuildList();
                };
                catRow.Children.Add(cb);
            }

            searchBox.TextChanged += delegate { rebuildList(); };

            parent.Children.Add(searchBox);
            parent.Children.Add(catRow);
            parent.Children.Add(scroller);

            Button importActBtn = MakeSmallButton("＋ " + I18n.T("orb.actions.import", lang), false);
            importActBtn.Margin = new Thickness(0, 8, 0, 0);
            importActBtn.Click += delegate { RunImportActionDialog(); };
            parent.Children.Add(importActBtn);

            rebuildList();
        }

        private void BuildContextPanel(StackPanel parent)
        {
            string lang = _pet.Config.Language;

            _liveModelReadout = MakeMutedLabel("");
            _liveModelReadout.Foreground = new SolidColorBrush(Color.FromRgb(255, 213, 128));
            _liveModelReadout.FontWeight = FontWeights.SemiBold;
            parent.Children.Add(_liveModelReadout);

            _liveEventReadout = MakeMutedLabel("");
            _liveEventReadout.Margin = new Thickness(0, 2, 0, 10);
            parent.Children.Add(_liveEventReadout);

            parent.Children.Add(MakeMutedLabel(I18n.T("orb.context.estimate", lang)));

            _liveContextBar = new ProgressBar();
            _liveContextBar.Minimum = 0;
            _liveContextBar.Maximum = 100;
            _liveContextBar.Height = 10;
            _liveContextBar.Margin = new Thickness(0, 6, 0, 6);
            _liveContextBar.Background = new SolidColorBrush(Color.FromArgb(180, 26, 31, 60));
            _liveContextBar.Foreground = new SolidColorBrush(Color.FromRgb(244, 143, 177));
            parent.Children.Add(_liveContextBar);

            _liveContextReadout = MakeMutedLabel("");
            _liveContextReadout.Foreground = new SolidColorBrush(Color.FromRgb(238, 241, 255));
            _liveContextReadout.Margin = new Thickness(0, 0, 0, 12);
            parent.Children.Add(_liveContextReadout);

            Button compactBtn = MakeSmallButton("⚡  " + I18n.T("orb.context.compact", lang), true);
            compactBtn.Margin = new Thickness(0, 0, 0, 8);
            compactBtn.Click += delegate
            {
                try { Clipboard.SetText("/compact"); } catch { }
                _pet.ShowBubble(I18n.T("bubble.compactCopied", _pet.Config.Language), 3.6);
            };
            parent.Children.Add(compactBtn);

            Button splashBtn = MakeSmallButton("✦  " + I18n.T("orb.context.splash", lang), false);
            splashBtn.Click += delegate
            {
                SplashWindow.ShowSplash(1.8, _pet.Config.Language, null);
            };
            parent.Children.Add(splashBtn);

            RefreshLiveContextWidgets();
        }

        private void RefreshLiveContextWidgets()
        {
            if (_liveContextReadout == null) return;
            long tokens = _pet.LastEstimatedTokens;
            double pct = Math.Min(100.0, (tokens * 100.0) / ReferenceContextCeiling);
            _liveModelReadout.Text = "Model: " + _pet.LastModelName;
            _liveEventReadout.Text = "Status: " + _pet.LastHookEventName;
            _liveContextBar.Value = pct;
            _liveContextReadout.Text = GetContextReadoutText();
        }

        private void ApplyCurrentWallpaperSilent()
        {
            try
            {
                string targetPlugin = Program.ResolveDefaultPluginDir();
                if (!Directory.Exists(System.IO.Path.Combine(targetPlugin, "themes")))
                    targetPlugin = System.IO.Path.Combine(_pet.SuiteRoot, "plugin-template");

                ThemeSync.ApplyWallpaper(
                    _pet.SuiteRoot,
                    targetPlugin,
                    _pet.Config.ActiveSeries,
                    _pet.Config.ActiveLayer,
                    _pet.Config.WallpaperOpacity,
                    _pet.Config.SyncChatWallpaper);
                _pet.Config.Save(_pet.ConfigPath);
            }
            catch { }
        }

        private void ApplyCurrentWallpaperAndNotify()
        {
            ApplyCurrentWallpaperSilent();
            _pet.ShowBubble(I18n.T("bubble.wallpaperApplied", _pet.Config.Language), 3.2);
        }

        private void RunImportWallpaperDialog()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Video or Image|*.mp4;*.webm;*.mov;*.mkv;*.png;*.jpg;*.jpeg;*.webp";
            if (dlg.ShowDialog() != true) return;

            string script = System.IO.Path.Combine(_pet.SuiteRoot, "tools", "pack-wallpaper.ps1");
            if (!File.Exists(script)) return;

            string seriesId = "custom-" + DateTime.Now.ToString("MMddHHmm", CultureInfo.InvariantCulture);
            string title = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                string.Format("-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -InputPath \"{1}\" -SeriesId \"{2}\" -Title \"{3}\"",
                    script, dlg.FileName, seriesId, title));
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            Process proc = Process.Start(psi);
            if (proc != null)
            {
                proc.EnableRaisingEvents = true;
                proc.Exited += delegate
                {
                    _pet.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _pet.Config.ActiveSeries = seriesId;
                        ApplyCurrentWallpaperAndNotify();
                        if (_activePanelIndex == 0) OpenPanel(0);
                    }));
                };
            }
        }

        private void RunImportActionDialog()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Transparent Video or PNG|*.webm;*.mov;*.mp4;*.png";
            if (dlg.ShowDialog() != true) return;

            string script = System.IO.Path.Combine(_pet.SuiteRoot, "tools", "pack-action.ps1");
            if (!File.Exists(script)) return;

            int slotId = Math.Max(1, Math.Min(106, _selectedImportSlotId));
            string title = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                string.Format("-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -InputPath \"{1}\" -SlotId {2} -Name \"{3}\"",
                    script, dlg.FileName, slotId, title));
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            Process proc = Process.Start(psi);
            if (proc != null)
            {
                proc.EnableRaisingEvents = true;
                proc.Exited += delegate
                {
                    _pet.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        try
                        {
                            _pet.Catalog.Reload(System.IO.Path.Combine(_pet.SuiteRoot, "actions", "catalog.json"));
                            ActionSlot updated = _pet.Catalog.GetEffectiveSlot(slotId.ToString(CultureInfo.InvariantCulture));
                            if (updated != null)
                                _pet.Rig.PlayAction(updated, 6.0);
                            if (_activePanelIndex == 2)
                                OpenPanel(2);
                        }
                        catch { }
                    }));
                };
            }
        }

        private static FrameworkElement MakeSliderRow(string label, double min, double max, double initial, Action<double> onChanged)
        {
            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(0, 0, 0, 8);

            DockPanel top = new DockPanel();
            TextBlock valTb = MakeMutedLabel(initial > 2.0
                ? Math.Round(initial).ToString(CultureInfo.InvariantCulture)
                : Math.Round(initial * 100).ToString(CultureInfo.InvariantCulture) + "%");
            DockPanel.SetDock(valTb, Dock.Right);
            top.Children.Add(valTb);
            top.Children.Add(MakeMutedLabel(label));

            Slider sl = new Slider();
            sl.Minimum = min;
            sl.Maximum = max;
            sl.Value = initial;
            sl.Margin = new Thickness(0, 3, 0, 0);
            sl.ValueChanged += delegate(object s, RoutedPropertyChangedEventArgs<double> e)
            {
                valTb.Text = e.NewValue > 2.0
                    ? Math.Round(e.NewValue).ToString(CultureInfo.InvariantCulture)
                    : Math.Round(e.NewValue * 100).ToString(CultureInfo.InvariantCulture) + "%";
                onChanged(e.NewValue);
            };

            sp.Children.Add(top);
            sp.Children.Add(sl);
            return sp;
        }

        private static CheckBox MakeCheckBox(string label, bool isChecked)
        {
            CheckBox cb = new CheckBox();
            cb.Content = label;
            cb.IsChecked = isChecked;
            cb.Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 255));
            cb.Margin = new Thickness(0, 3, 0, 3);
            return cb;
        }

        private static TextBlock MakeMutedLabel(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Foreground = new SolidColorBrush(Color.FromRgb(184, 194, 235));
            tb.FontSize = 12;
            tb.TextWrapping = TextWrapping.Wrap;
            return tb;
        }

        private static Button MakeSmallButton(string text, bool highlighted)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Padding = new Thickness(10, 6, 10, 6);
            btn.Cursor = Cursors.Hand;
            btn.FontSize = 12;
            btn.Foreground = new SolidColorBrush(highlighted
                ? Color.FromRgb(255, 224, 148)
                : Color.FromRgb(234, 238, 255));
            btn.Background = new SolidColorBrush(highlighted
                ? Color.FromArgb(220, 56, 38, 86)
                : Color.FromArgb(185, 26, 31, 60));
            btn.BorderBrush = new SolidColorBrush(highlighted
                ? Color.FromArgb(210, 244, 143, 177)
                : Color.FromArgb(95, 197, 209, 255));
            btn.BorderThickness = new Thickness(1.0);
            return btn;
        }
    }
}
