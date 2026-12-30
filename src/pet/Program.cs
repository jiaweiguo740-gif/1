using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;

namespace StarPrismPet
{
    public sealed class PetConfig
    {
        public int Width = 220;
        public double Opacity = 1.0;
        public double WallpaperOpacity = 0.90;
        public bool SyncChatWallpaper = true;
        public bool Topmost = true;
        public bool Floating = true;
        public bool PerchEnabled = true;
        public bool AutoTalk = true;
        public bool SplashOnStart = true;
        public bool Flipped = false;
        public string Language = "zh-CN";
        public string ActiveSeries = "star-prism";
        public string ActiveLayer = "dynamic";
        public string ActiveThemeId = "star-prism-dark";
        public double? Left = null;
        public double? Top = null;

        public static PetConfig Load(string path)
        {
            PetConfig cfg = new PetConfig();
            if (!File.Exists(path)) return cfg;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> d = ser.Deserialize<Dictionary<string, object>>(
                    File.ReadAllText(path, Encoding.UTF8));
                if (d == null) return cfg;

                cfg.Width = Math.Max(140, Math.Min(400, GetInt(d, "width", cfg.Width)));
                cfg.Opacity = Clamp(GetDouble(d, "opacity", cfg.Opacity), 0.35, 1.0);
                cfg.WallpaperOpacity = Clamp(GetDouble(d, "wallpaperOpacity", cfg.WallpaperOpacity), 0.20, 1.0);
                cfg.SyncChatWallpaper = GetBool(d, "syncChatWallpaper", cfg.SyncChatWallpaper);
                cfg.Topmost = GetBool(d, "topmost", cfg.Topmost);
                cfg.Floating = GetBool(d, "floating", cfg.Floating);
                cfg.PerchEnabled = GetBool(d, "perchEnabled", cfg.PerchEnabled);
                cfg.AutoTalk = GetBool(d, "autoTalk", cfg.AutoTalk);
                cfg.SplashOnStart = GetBool(d, "splashOnStart", cfg.SplashOnStart);
                cfg.Flipped = GetBool(d, "flipped", cfg.Flipped);
                cfg.Language = I18n.NormalizeLanguage(GetStr(d, "language", cfg.Language));
                cfg.ActiveSeries = GetStr(d, "activeSeries", cfg.ActiveSeries);
                cfg.ActiveLayer = GetStr(d, "activeLayer", cfg.ActiveLayer);
                cfg.ActiveThemeId = GetStr(d, "activeThemeId", cfg.ActiveThemeId);
                if (d.ContainsKey("left") && d["left"] != null)
                    cfg.Left = GetDouble(d, "left", 0);
                if (d.ContainsKey("top") && d["top"] != null)
                    cfg.Top = GetDouble(d, "top", 0);
            }
            catch { }
            return cfg;
        }

        public void Save(string path)
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["width"] = Width;
                d["opacity"] = Math.Round(Opacity, 2);
                d["wallpaperOpacity"] = Math.Round(WallpaperOpacity, 2);
                d["syncChatWallpaper"] = SyncChatWallpaper;
                d["topmost"] = Topmost;
                d["floating"] = Floating;
                d["perchEnabled"] = PerchEnabled;
                d["autoTalk"] = AutoTalk;
                d["splashOnStart"] = SplashOnStart;
                d["flipped"] = Flipped;
                d["language"] = Language;
                d["activeSeries"] = ActiveSeries;
                d["activeLayer"] = ActiveLayer;
                d["activeThemeId"] = ActiveThemeId;
                d["left"] = Left.HasValue ? (object)Math.Round(Left.Value) : null;
                d["top"] = Top.HasValue ? (object)Math.Round(Top.Value) : null;
                ThemeSync.WriteTextAtomic(path, ThemeSync.FormatJson(d, 0) + Environment.NewLine);
            }
            catch { }
        }

        private static double Clamp(double v, double lo, double hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        private static string GetStr(Dictionary<string, object> d, string k, string defVal)
        {
            object v;
            if (d.TryGetValue(k, out v) && v != null) return v.ToString();
            return defVal;
        }

        private static int GetInt(Dictionary<string, object> d, string k, int defVal)
        {
            object v;
            int r;
            if (d.TryGetValue(k, out v) && v != null && int.TryParse(v.ToString(), out r)) return r;
            return defVal;
        }

        private static double GetDouble(Dictionary<string, object> d, string k, double defVal)
        {
            object v;
            double r;
            if (d.TryGetValue(k, out v) && v != null &&
                double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out r))
                return r;
            return defVal;
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool defVal)
        {
            object v;
            bool r;
            if (d.TryGetValue(k, out v) && v != null && bool.TryParse(v.ToString(), out r)) return r;
            return defVal;
        }
    }

    public static class Program
    {
        public static string ResolveSuiteRoot()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string parent = Path.GetFullPath(Path.Combine(exeDir, ".."));
            if (File.Exists(Path.Combine(parent, "actions", "catalog.json")))
                return parent;
            return Path.GetFullPath(exeDir);
        }

        public static string ResolveDefaultPluginDir()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, ".gemini", "config", "plugins", "star-prism-theme");
        }

        public static string ResolveDefaultRuntimePath()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "StarPrismSuite", "runtime.json");
        }

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length >= 2 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunSelfTest(args[1]);
            }

            if (args != null && args.Length >= 3 && string.Equals(args[0], "--smoke-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunUiSmokeTest(args[1], args[2]);
            }

            if (args != null && args.Length >= 2 && string.Equals(args[0], "--smoke-test-orbs", StringComparison.OrdinalIgnoreCase))
            {
                return RunOrbsSmokeTest(args[1]);
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\StarPrismSuitePet_v2", out createdNew))
            {
                if (!createdNew)
                {
                    System.Windows.Forms.MessageBox.Show(
                        "Gemini 娘 · 碎镜星穹 桌宠已经在运行啦喵～（看看桌面右下角或系统托盘图标）",
                        "碎镜星穹 2.0",
                        System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Information);
                    return 0;
                }

                string suiteRoot = ResolveSuiteRoot();
                string configPath = Path.Combine(suiteRoot, "config.json");
                PetConfig cfg = PetConfig.Load(configPath);
                ActionCatalog catalog = ActionCatalog.Load(Path.Combine(suiteRoot, "actions", "catalog.json"), suiteRoot);

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;

                using (LoopbackServer server = new LoopbackServer())
                {
                    PetWindow win = new PetWindow(suiteRoot, configPath, cfg, catalog);
                    win.InitSystemTray();
                    server.EventReceived += win.HandleHookEvent;
                    server.Start(18765, ResolveDefaultRuntimePath());

                    app.MainWindow = win;
                    win.Show();
                    if (cfg.SplashOnStart)
                        SplashWindow.ShowSplash(1.8, cfg.Language, null);
                    win.ShowBubble(I18n.T("bubble.greet", cfg.Language), 4.2);

                    app.Run(win);
                }
            }

            return 0;
        }

        private static int RunOrbsSmokeTest(string reportPath)
        {
            string suiteRoot = ResolveSuiteRoot();
            string tempDir = Path.GetDirectoryName(reportPath);
            Directory.CreateDirectory(tempDir);

            PetConfig cfg = new PetConfig();
            cfg.SplashOnStart = false;
            ActionCatalog catalog = ActionCatalog.Load(Path.Combine(suiteRoot, "actions", "catalog.json"), suiteRoot);

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            PetWindow win = new PetWindow(suiteRoot, Path.Combine(tempDir, "orbs-cfg.json"), cfg, catalog);
            win.Show();
            win.Orbs.SetOrbsVisible(true);

            int panelsOpened = 0;
            for (int i = 0; i < win.Orbs.OrbCount; i++)
            {
                win.Orbs.OpenPanel(i);
                panelsOpened++;
            }

            win.SetLanguage("ja");
            bool jaOk = win.Orbs.GetOrbTooltip(0).Contains("壁紙");
            win.SetLanguage("en");
            bool enOk = win.Orbs.GetOrbTooltip(2).Contains("106");

            win.Orbs.SelectActionByKey("violin");
            string selectedAction = win.Rig.CurrentActionKey;

            HookEvent mockEvt = new HookEvent();
            mockEvt.EventName = "PreInvocation";
            mockEvt.ModelName = "Gemini Neon";
            mockEvt.EstimatedTokens = 64000;
            mockEvt.TranscriptBytes = 204800;
            win.HandleHookEvent(mockEvt);

            win.Orbs.OpenPanel(3);
            string readout = win.Orbs.GetContextReadoutText();

            win.Orbs.ClosePanel();
            win.Close();

            Dictionary<string, object> rep = new Dictionary<string, object>();
            rep["ok"] = true;
            rep["orbCount"] = win.Orbs.OrbCount;
            rep["panelsOpenedCount"] = panelsOpened;
            rep["jaLangApplied"] = jaOk;
            rep["enLangApplied"] = enOk;
            rep["selectedActionKey"] = selectedAction;
            rep["contextReadout"] = readout;
            ThemeSync.WriteTextAtomic(reportPath, ThemeSync.FormatJson(rep, 0) + Environment.NewLine);

            app.Shutdown(0);
            return 0;
        }

        private static int RunUiSmokeTest(string reportPath, string runtimePath)
        {
            string suiteRoot = ResolveSuiteRoot();
            string tempDir = Path.GetDirectoryName(reportPath);
            Directory.CreateDirectory(tempDir);

            // Generate a tiny 4x1 transparent PNG sprite sheet to prove sprite-sheet mode
            string spritePng = Path.Combine(tempDir, "smoke-sheet.png");
            using (Bitmap bmp = new Bitmap(128, 32, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                for (int f = 0; f < 4; f++)
                {
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(220, 244, 143 + f * 20, 177)))
                    {
                        g.FillEllipse(br, f * 32 + 4, 4, 24, 24);
                    }
                }
                bmp.Save(spritePng, ImageFormat.Png);
            }

            PetConfig cfg = new PetConfig();
            cfg.SplashOnStart = false;
            ActionCatalog catalog = ActionCatalog.Load(Path.Combine(suiteRoot, "actions", "catalog.json"), suiteRoot);

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            LoopbackServer server = new LoopbackServer();
            PetWindow win = new PetWindow(suiteRoot, Path.Combine(tempDir, "cfg.json"), cfg, catalog);
            server.EventReceived += win.HandleHookEvent;

            bool splashClosed = false;
            bool spriteSheetTested = false;
            bool receivedCelebrate = false;

            win.ContextUpdated += delegate
            {
                if (string.Equals(win.Rig.CurrentActionKey, "celebrate", StringComparison.OrdinalIgnoreCase))
                    receivedCelebrate = true;
            };

            server.Start(0, runtimePath);
            win.Show();

            SplashWindow.ShowSplash(0.28, cfg.Language, delegate { splashClosed = true; });

            // Exercise procedural actions + synthetic sprite-sheet slot
            win.Rig.PlayAction(catalog.GetEffectiveSlot("thinking"), 2.0);
            win.Rig.Tick(0.02);
            win.Rig.PlayAction(catalog.GetEffectiveSlot("coding"), 2.0);
            win.Rig.Tick(0.02);
            win.Rig.PlayAction(catalog.GetEffectiveSlot("fireworks"), 2.0);
            win.Rig.Tick(0.02);

            ActionSlot synthSprite = new ActionSlot();
            synthSprite.Id = 999;
            synthSprite.Key = "smoke_sprite";
            synthSprite.Mode = "spritesheet";
            synthSprite.SpriteSheetPath = spritePng;
            synthSprite.Cols = 4;
            synthSprite.Rows = 1;
            synthSprite.FrameCount = 4;
            synthSprite.Fps = 24;
            synthSprite.Loop = true;
            win.Rig.PlayAction(synthSprite, 1.5);
            win.Rig.Tick(0.05);
            spriteSheetTested = win.Rig.IsSpriteModeActive;

            Stopwatch sw = Stopwatch.StartNew();
            DispatcherTimer poll = new DispatcherTimer();
            poll.Interval = TimeSpan.FromMilliseconds(35);
            poll.Tick += delegate
            {
                if ((receivedCelebrate && splashClosed && win.FramesRendered >= 12) || sw.Elapsed.TotalSeconds > 6.0)
                {
                    poll.Stop();
                    string finalAction = win.Rig.CurrentActionKey;
                    long frames = win.FramesRendered;
                    win.Close();
                    server.Stop();

                    Dictionary<string, object> rep = new Dictionary<string, object>();
                    rep["ok"] = true;
                    rep["framesRendered"] = frames;
                    rep["spriteSheetTested"] = spriteSheetTested;
                    rep["splashShown"] = splashClosed;
                    rep["lastAction"] = finalAction;
                    ThemeSync.WriteTextAtomic(reportPath, ThemeSync.FormatJson(rep, 0) + Environment.NewLine);
                    app.Shutdown(0);
                }
            };
            poll.Start();
            app.Run();
            return 0;
        }

        private static int RunSelfTest(string tempDir)
        {
            Directory.CreateDirectory(tempDir);
            string suiteRoot = ResolveSuiteRoot();
            string catalogPath = Path.Combine(suiteRoot, "actions", "catalog.json");
            ActionCatalog catalog = ActionCatalog.Load(catalogPath, suiteRoot);

            string tempCatalogPath = Path.Combine(tempDir, "catalog-missing.json");
            File.WriteAllText(tempCatalogPath,
                "{\"slots\":[{\"id\":1,\"key\":\"idle\",\"category\":\"daily\",\"mode\":\"procedural\",\"builtinActive\":true,\"proceduralPreset\":\"idle\",\"names\":{\"zh-CN\":\"待机\"}},{\"id\":99,\"key\":\"broken_sprite\",\"category\":\"custom\",\"mode\":\"spritesheet\",\"spriteSheet\":\"actions/custom/nonexistent.png\",\"names\":{\"zh-CN\":\"损坏\"}}]}",
                new UTF8Encoding(false));
            ActionCatalog brokenCat = ActionCatalog.Load(tempCatalogPath, suiteRoot);
            ActionSlot fallbackSlot = brokenCat.GetEffectiveSlot("broken_sprite");

            File.WriteAllText(tempCatalogPath,
                "{\"slots\":[{\"id\":1,\"key\":\"idle\",\"category\":\"daily\",\"mode\":\"procedural\",\"builtinActive\":true,\"proceduralPreset\":\"idle\",\"names\":{\"zh-CN\":\"待机\"}},{\"id\":2,\"key\":\"hot_added\",\"category\":\"custom\",\"mode\":\"procedural\",\"builtinActive\":true,\"proceduralPreset\":\"dancing\",\"names\":{\"zh-CN\":\"热加载\"}}]}",
                new UTF8Encoding(false));
            brokenCat.Reload(tempCatalogPath);
            bool hotReloadOk = string.Equals(brokenCat.GetEffectiveSlot("hot_added").Key, "hot_added", StringComparison.Ordinal);

            string runtimePath = Path.Combine(tempDir, "runtime.json");
            long receivedTokens = -1;
            int badTokenStatus;
            int oversizeStatus;
            int validStatus;

            using (LoopbackServer server = new LoopbackServer())
            {
                ManualResetEvent gotEvent = new ManualResetEvent(false);
                server.EventReceived += delegate(HookEvent evt)
                {
                    receivedTokens = evt.EstimatedTokens;
                    gotEvent.Set();
                };
                server.Start(0, runtimePath);

                badTokenStatus = SendRawPost(server.Port, "wrong-token", "{\"event\":\"PreInvocation\"}", 25);
                oversizeStatus = SendRawPost(server.Port, server.Token, "{}", 70000);
                validStatus = SendRawPost(server.Port, server.Token,
                    "{\"event\":\"PreToolUse\",\"toolName\":\"edit_file\",\"estimatedTokens\":12345}", -1);
                gotEvent.WaitOne(1500);
            }

            string mockPluginDir = Path.Combine(tempDir, "mock-plugin");
            Directory.CreateDirectory(Path.Combine(mockPluginDir, "themes"));
            Directory.CreateDirectory(Path.Combine(mockPluginDir, "assets"));
            File.Copy(
                Path.Combine(suiteRoot, "plugin-template", "themes", "star-prism-dark.json"),
                Path.Combine(mockPluginDir, "themes", "star-prism-dark.json"),
                true);

            ThemeSync.ApplyWallpaper(suiteRoot, mockPluginDir, "star-prism", "dynamic", 0.84, true);
            string updatedThemeText = File.ReadAllText(Path.Combine(mockPluginDir, "themes", "star-prism-dark.json"), Encoding.UTF8);
            bool themeSyncOk = updatedThemeText.Contains("active-star-prism-dynamic-home") && updatedThemeText.Contains("#f48fb1");

            bool traversalBlocked = false;
            try
            {
                ThemeSync.EnsureSafeInsideRoot(suiteRoot, "..\\outside.svg");
            }
            catch (InvalidOperationException)
            {
                traversalBlocked = true;
            }

            bool langsOk = true;
            for (int i = 0; i < I18n.Languages.Length; i++)
            {
                string val = I18n.T("orb.context.compact", I18n.Languages[i]);
                if (string.IsNullOrEmpty(val) || val == "orb.context.compact")
                    langsOk = false;
            }

            Dictionary<string, object> report = new Dictionary<string, object>();
            report["ok"] = true;
            report["slotCount"] = catalog.Slots.Count;
            report["builtinActiveCount"] = catalog.BuiltinActiveCount;
            report["mapThinking"] = catalog.ResolveForHook(new HookEvent { EventName = "PreInvocation" }).Key;
            report["mapCoding"] = catalog.ResolveForHook(new HookEvent { EventName = "PreToolUse", ToolName = "edit_file" }).Key;
            report["mapTerminal"] = catalog.ResolveForHook(new HookEvent { EventName = "PreToolUse", ToolName = "run_command" }).Key;
            report["mapError"] = catalog.ResolveForHook(new HookEvent { EventName = "PostToolUse", HasError = true }).Key;
            report["mapStop"] = catalog.ResolveForHook(new HookEvent { EventName = "Stop" }).Key;
            report["missingSpriteFallback"] = fallbackSlot.Key;
            report["badTokenStatus"] = badTokenStatus;
            report["oversizeStatus"] = oversizeStatus;
            report["validEventStatus"] = validStatus;
            report["receivedTokens"] = receivedTokens;
            report["themeSyncOk"] = themeSyncOk;
            report["traversalBlocked"] = traversalBlocked;
            report["langsOk"] = langsOk;
            report["hotReloadOk"] = hotReloadOk;

            ThemeSync.WriteTextAtomic(
                Path.Combine(tempDir, "self-test-report.json"),
                ThemeSync.FormatJson(report, 0) + Environment.NewLine);
            return 0;
        }

        private static int SendRawPost(int port, string token, string body, int explicitContentLength)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            int declaredLen = explicitContentLength >= 0 ? explicitContentLength : bodyBytes.Length;
            using (TcpClient client = new TcpClient("127.0.0.1", port))
            using (NetworkStream ns = client.GetStream())
            {
                string req = string.Format(
                    CultureInfo.InvariantCulture,
                    "POST /event HTTP/1.1\r\nHost: 127.0.0.1:{0}\r\nX-StarPrism-Token: {1}\r\nContent-Type: application/json\r\nContent-Length: {2}\r\nConnection: close\r\n\r\n",
                    port, token, declaredLen);
                byte[] reqBytes = Encoding.ASCII.GetBytes(req);
                ns.Write(reqBytes, 0, reqBytes.Length);
                if (explicitContentLength < 0 || explicitContentLength <= LoopbackServer.MaxPayloadBytes)
                    ns.Write(bodyBytes, 0, bodyBytes.Length);
                ns.Flush();

                using (StreamReader sr = new StreamReader(ns, Encoding.ASCII))
                {
                    string statusLine = sr.ReadLine() ?? "";
                    string[] parts = statusLine.Split(' ');
                    int status;
                    if (parts.Length >= 2 && int.TryParse(parts[1], out status))
                        return status;
                }
            }
            return -1;
        }
    }
}
