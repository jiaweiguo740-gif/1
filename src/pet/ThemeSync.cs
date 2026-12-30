using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace StarPrismPet
{
    public sealed class WallpaperSeriesInfo
    {
        public string Id;
        public Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Preview;
        public string DynamicPath;
        public string StaticPath;
        public string FallbackHomeSvg;
        public string FallbackChatSvg;

        public string GetDisplayName(string lang)
        {
            string norm = I18n.NormalizeLanguage(lang);
            string v;
            if (Names.TryGetValue(norm, out v) && !string.IsNullOrEmpty(v)) return v;
            if (Names.TryGetValue("zh-CN", out v) && !string.IsNullOrEmpty(v)) return v;
            return Id;
        }
    }

    public static class ThemeSync
    {
        public static List<WallpaperSeriesInfo> LoadRegistry(string suiteRoot)
        {
            string regPath = Path.Combine(suiteRoot, "wallpapers", "registry.json");
            List<WallpaperSeriesInfo> result = new List<WallpaperSeriesInfo>();
            if (!File.Exists(regPath)) return result;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(
                File.ReadAllText(regPath, Encoding.UTF8));
            ArrayList arr = root != null && root.ContainsKey("series") ? root["series"] as ArrayList : null;
            if (arr == null) return result;

            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> d = arr[i] as Dictionary<string, object>;
                if (d == null) continue;
                WallpaperSeriesInfo info = new WallpaperSeriesInfo();
                info.Id = GetStr(d, "id", "star-prism");
                info.Preview = GetStr(d, "preview", "");
                info.DynamicPath = GetStr(d, "dynamic", "");
                info.StaticPath = GetStr(d, "static", "");
                info.FallbackHomeSvg = GetStr(d, "fallbackHomeSvg", "plugin-template/assets/home-star-prism.svg");
                info.FallbackChatSvg = GetStr(d, "fallbackChatSvg", "plugin-template/assets/chat-star-prism.svg");

                Dictionary<string, object> names = d.ContainsKey("names") ? d["names"] as Dictionary<string, object> : null;
                if (names != null)
                {
                    foreach (KeyValuePair<string, object> kv in names)
                    {
                        if (kv.Value != null) info.Names[kv.Key] = kv.Value.ToString();
                    }
                }
                result.Add(info);
            }
            return result;
        }

        public static string EnsureSafeInsideRoot(string rootDir, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
                throw new InvalidOperationException("Empty asset path");
            if (Path.IsPathRooted(relativePath) || relativePath.Contains(".."))
                throw new InvalidOperationException("Path traversal or rooted path rejected: " + relativePath);

            string fullRoot = EnsureTrailingSlash(Path.GetFullPath(rootDir));
            string resolved = Path.GetFullPath(Path.Combine(fullRoot, relativePath));
            if (!resolved.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Resolved path escapes root: " + relativePath);

            return resolved;
        }

        public static void ApplyWallpaper(
            string suiteRoot,
            string pluginDir,
            string seriesId,
            string layerMode,
            double opacity,
            bool syncChat)
        {
            if (string.IsNullOrEmpty(seriesId) || seriesId.Contains("..") || seriesId.Contains("/") || seriesId.Contains("\\"))
                throw new InvalidOperationException("Invalid seriesId: " + seriesId);

            double clampedOpacity = Math.Max(0.15, Math.Min(1.0, opacity));
            double chatOpacity = Math.Max(0.12, Math.Min(1.0, Math.Round(clampedOpacity * 0.72, 2)));

            List<WallpaperSeriesInfo> list = LoadRegistry(suiteRoot);
            WallpaperSeriesInfo chosen = null;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Id, seriesId, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = list[i];
                    break;
                }
            }
            if (chosen == null)
                throw new InvalidOperationException("Unknown wallpaper series: " + seriesId);

            bool wantStatic = string.Equals(layerMode, "static", StringComparison.OrdinalIgnoreCase);
            string preferredRel = wantStatic ? chosen.StaticPath : chosen.DynamicPath;
            string homeSourceFull = null;
            string chatSourceFull = null;

            if (!string.IsNullOrEmpty(preferredRel))
            {
                string candidate = EnsureSafeInsideRoot(suiteRoot, preferredRel);
                if (File.Exists(candidate))
                {
                    long len = new FileInfo(candidate).Length;
                    if (len <= 4194304L)
                    {
                        homeSourceFull = candidate;
                        chatSourceFull = candidate;
                    }
                }
            }

            if (homeSourceFull == null)
            {
                homeSourceFull = EnsureSafeInsideRoot(suiteRoot, chosen.FallbackHomeSvg);
                chatSourceFull = EnsureSafeInsideRoot(suiteRoot,
                    !string.IsNullOrEmpty(chosen.FallbackChatSvg) ? chosen.FallbackChatSvg : chosen.FallbackHomeSvg);
            }

            if (!File.Exists(homeSourceFull))
                throw new FileNotFoundException("Wallpaper source missing", homeSourceFull);

            string pluginAssetsDir = Path.Combine(pluginDir, "assets");
            Directory.CreateDirectory(pluginAssetsDir);

            string extHome = Path.GetExtension(homeSourceFull).ToLowerInvariant();
            string destHomeName = string.Format("active-{0}-{1}-home{2}", seriesId, wantStatic ? "static" : "dynamic", extHome);
            string destHomeFull = EnsureSafeInsideRoot(pluginDir, Path.Combine("assets", destHomeName));
            CopyFileAtomic(homeSourceFull, destHomeFull);

            string destChatRel = "assets/" + destHomeName;
            if (chatSourceFull != null && !string.Equals(chatSourceFull, homeSourceFull, StringComparison.OrdinalIgnoreCase) && File.Exists(chatSourceFull))
            {
                string extChat = Path.GetExtension(chatSourceFull).ToLowerInvariant();
                string destChatName = string.Format("active-{0}-{1}-chat{2}", seriesId, wantStatic ? "static" : "dynamic", extChat);
                string destChatFull = EnsureSafeInsideRoot(pluginDir, Path.Combine("assets", destChatName));
                CopyFileAtomic(chatSourceFull, destChatFull);
                destChatRel = "assets/" + destChatName;
            }

            string themesDir = Path.Combine(pluginDir, "themes");
            if (!Directory.Exists(themesDir)) return;

            string[] themeFiles = Directory.GetFiles(themesDir, "*.json");
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 2 * 1024 * 1024;

            for (int i = 0; i < themeFiles.Length; i++)
            {
                string tf = themeFiles[i];
                Dictionary<string, object> themeObj = ser.Deserialize<Dictionary<string, object>>(
                    File.ReadAllText(tf, Encoding.UTF8));
                if (themeObj == null) continue;

                Dictionary<string, object> wp = new Dictionary<string, object>();
                Dictionary<string, object> homeEntry = new Dictionary<string, object>();
                homeEntry["src"] = "assets/" + destHomeName;
                homeEntry["rendering"] = "auto";
                homeEntry["opacity"] = Math.Round(clampedOpacity, 2);
                wp["home"] = homeEntry;

                if (syncChat)
                {
                    Dictionary<string, object> chatEntry = new Dictionary<string, object>();
                    chatEntry["src"] = destChatRel;
                    chatEntry["rendering"] = "auto";
                    chatEntry["opacity"] = chatOpacity;
                    wp["chat"] = chatEntry;
                }

                themeObj["wallpapers"] = wp;
                string pretty = FormatJson(themeObj, 0);
                WriteTextAtomic(tf, pretty + Environment.NewLine);
            }
        }

        private static void CopyFileAtomic(string src, string dst)
        {
            string tmp = dst + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.Copy(src, tmp, true);
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(tmp, dst);
        }

        public static void WriteTextAtomic(string targetPath, string content)
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(targetPath))
            {
                string bak = targetPath + ".bak.tmp";
                try
                {
                    File.Replace(tmp, targetPath, bak, true);
                    if (File.Exists(bak)) File.Delete(bak);
                    return;
                }
                catch
                {
                    if (File.Exists(targetPath)) File.Delete(targetPath);
                }
            }
            File.Move(tmp, targetPath);
        }

        public static string FormatJson(object val, int indent)
        {
            string pad = new string(' ', indent * 2);
            string childPad = new string(' ', (indent + 1) * 2);

            if (val == null) return "null";
            if (val is bool) return ((bool)val) ? "true" : "false";
            if (val is int || val is long) return Convert.ToString(val, CultureInfo.InvariantCulture);
            if (val is double || val is float || val is decimal)
                return Convert.ToDouble(val, CultureInfo.InvariantCulture).ToString("0.##", CultureInfo.InvariantCulture);
            if (val is string)
                return QuoteJsonString((string)val);

            IDictionary dict = val as IDictionary;
            if (dict != null)
            {
                if (dict.Count == 0) return "{}";
                StringBuilder sb = new StringBuilder();
                sb.Append("{\n");
                int idx = 0;
                foreach (DictionaryEntry de in dict)
                {
                    if (idx > 0) sb.Append(",\n");
                    sb.Append(childPad);
                    sb.Append(QuoteJsonString(de.Key.ToString()));
                    sb.Append(": ");
                    sb.Append(FormatJson(de.Value, indent + 1));
                    idx++;
                }
                sb.Append("\n");
                sb.Append(pad);
                sb.Append("}");
                return sb.ToString();
            }

            IEnumerable list = val as IEnumerable;
            if (list != null)
            {
                List<string> parts = new List<string>();
                foreach (object item in list)
                    parts.Add(childPad + FormatJson(item, indent + 1));
                if (parts.Count == 0) return "[]";
                return "[\n" + string.Join(",\n", parts.ToArray()) + "\n" + pad + "]";
            }

            return QuoteJsonString(val.ToString());
        }

        private static string QuoteJsonString(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length + 4);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32)
                            sb.AppendFormat("\\u{0:x4}", (int)c);
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static string EnsureTrailingSlash(string p)
        {
            if (p.EndsWith(Path.DirectorySeparatorChar.ToString()) || p.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
                return p;
            return p + Path.DirectorySeparatorChar;
        }

        private static string GetStr(Dictionary<string, object> d, string k, string defVal)
        {
            object v;
            if (d.TryGetValue(k, out v) && v != null) return v.ToString();
            return defVal;
        }
    }
}
