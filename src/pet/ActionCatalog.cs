using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace StarPrismPet
{
    public sealed class HookEvent
    {
        public string EventName = "Unknown";
        public string ConversationId = "";
        public string ModelName = "auto";
        public string ToolName = "";
        public bool HasError = false;
        public string TerminationReason = "";
        public long TranscriptBytes = 0;
        public long EstimatedTokens = 0;
        public string Timestamp = "";
    }

    public sealed class ActionSlot
    {
        public int Id;
        public string Key;
        public string Category; // work | perform | daily | custom
        public Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Mode;     // procedural | spritesheet | slot
        public bool BuiltinActive;
        public string ProceduralPreset;
        public string SpriteSheetPath;
        public int Cols = 1;
        public int Rows = 1;
        public int FrameCount = 1;
        public int Fps = 24;
        public bool Loop = true;

        public string GetDisplayName(string lang)
        {
            string norm = I18n.NormalizeLanguage(lang);
            string val;
            if (Names.TryGetValue(norm, out val) && !string.IsNullOrEmpty(val))
                return val;
            if (Names.TryGetValue("zh-CN", out val) && !string.IsNullOrEmpty(val))
                return val;
            if (Names.TryGetValue("en", out val) && !string.IsNullOrEmpty(val))
                return val;
            return Key;
        }
    }

    public sealed class ActionCatalog
    {
        private readonly string _suiteRoot;
        private readonly List<ActionSlot> _slots = new List<ActionSlot>();
        private readonly Dictionary<string, ActionSlot> _byKey =
            new Dictionary<string, ActionSlot>(StringComparer.OrdinalIgnoreCase);

        private ActionCatalog(string suiteRoot)
        {
            _suiteRoot = suiteRoot;
        }

        public IList<ActionSlot> Slots
        {
            get { return _slots.AsReadOnly(); }
        }

        public int BuiltinActiveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].BuiltinActive) count++;
                }
                return count;
            }
        }

        public static ActionCatalog Load(string catalogPath, string suiteRoot)
        {
            ActionCatalog cat = new ActionCatalog(suiteRoot);
            cat.Reload(catalogPath);
            return cat;
        }

        public void Reload(string catalogPath)
        {
            if (!File.Exists(catalogPath))
                throw new FileNotFoundException("Missing action catalog", catalogPath);

            string json = File.ReadAllText(catalogPath, System.Text.Encoding.UTF8);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 4 * 1024 * 1024;
            Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(json);

            ArrayList list = root["slots"] as ArrayList;
            if (list == null)
                throw new InvalidDataException("catalog.json missing slots array");

            _slots.Clear();
            _byKey.Clear();

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;

                ActionSlot slot = new ActionSlot();
                slot.Id = GetInt(item, "id", i + 1);
                slot.Key = GetStr(item, "key", "slot_" + slot.Id);
                slot.Category = GetStr(item, "category", "custom");
                slot.Mode = GetStr(item, "mode", "slot");
                slot.BuiltinActive = GetBool(item, "builtinActive", false);
                slot.ProceduralPreset = GetStr(item, "proceduralPreset", "idle");
                slot.SpriteSheetPath = GetStr(item, "spriteSheet", "");
                slot.Cols = Math.Max(1, GetInt(item, "cols", 1));
                slot.Rows = Math.Max(1, GetInt(item, "rows", 1));
                slot.FrameCount = Math.Max(1, GetInt(item, "frameCount", 1));
                slot.Fps = Math.Max(1, GetInt(item, "fps", 24));
                slot.Loop = GetBool(item, "loop", true);

                Dictionary<string, object> namesObj = item.ContainsKey("names")
                    ? item["names"] as Dictionary<string, object>
                    : null;
                if (namesObj != null)
                {
                    foreach (KeyValuePair<string, object> kv in namesObj)
                    {
                        if (kv.Value != null)
                            slot.Names[kv.Key] = kv.Value.ToString();
                    }
                }

                _slots.Add(slot);
                _byKey[slot.Key] = slot;
            }
        }

        public string ResolveSpriteFullPath(ActionSlot slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.SpriteSheetPath))
                return null;
            string full = Path.IsPathRooted(slot.SpriteSheetPath)
                ? Path.GetFullPath(slot.SpriteSheetPath)
                : Path.GetFullPath(Path.Combine(_suiteRoot, slot.SpriteSheetPath));
            return full;
        }

        public ActionSlot GetEffectiveSlot(string keyOrId)
        {
            ActionSlot found = FindRaw(keyOrId);
            if (found == null)
                return FindRaw("idle") ?? _slots[0];

            if (string.Equals(found.Mode, "spritesheet", StringComparison.OrdinalIgnoreCase))
            {
                string full = ResolveSpriteFullPath(found);
                if (string.IsNullOrEmpty(full) || !File.Exists(full))
                {
                    // Review Focus #4: graceful fallback if custom sprite sheet was moved/deleted
                    return FindRaw("idle") ?? _slots[0];
                }
            }
            return found;
        }

        public ActionSlot ResolveForHook(HookEvent evt)
        {
            if (evt == null) return GetEffectiveSlot("idle");

            string e = evt.EventName ?? "";
            if (string.Equals(e, "SessionStart", StringComparison.OrdinalIgnoreCase))
                return GetEffectiveSlot("greet");

            if (string.Equals(e, "PreInvocation", StringComparison.OrdinalIgnoreCase))
                return GetEffectiveSlot("thinking");

            if (string.Equals(e, "PostToolUse", StringComparison.OrdinalIgnoreCase))
            {
                if (evt.HasError)
                    return GetEffectiveSlot("oops");
                return GetEffectiveSlot("working");
            }

            if (string.Equals(e, "PreToolUse", StringComparison.OrdinalIgnoreCase))
            {
                string tool = (evt.ToolName ?? "").ToLowerInvariant();
                if (tool.Contains("write") || tool.Contains("edit"))
                    return GetEffectiveSlot("coding");
                if (tool.Contains("command") || tool.Contains("bash") || tool.Contains("shell"))
                    return GetEffectiveSlot("terminal");
                if (tool.Contains("read") || tool.Contains("search") || tool.Contains("browser") || tool.Contains("doc"))
                    return GetEffectiveSlot("reading");
                return GetEffectiveSlot("working");
            }

            if (string.Equals(e, "Stop", StringComparison.OrdinalIgnoreCase))
            {
                if (evt.HasError || string.Equals(evt.TerminationReason, "ERROR", StringComparison.OrdinalIgnoreCase))
                    return GetEffectiveSlot("oops");
                return GetEffectiveSlot("celebrate");
            }

            return GetEffectiveSlot("idle");
        }

        private ActionSlot FindRaw(string keyOrId)
        {
            if (string.IsNullOrEmpty(keyOrId)) return null;
            ActionSlot slot;
            if (_byKey.TryGetValue(keyOrId, out slot))
                return slot;

            int id;
            if (int.TryParse(keyOrId, out id))
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].Id == id) return _slots[i];
                }
            }
            return null;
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
            if (d.TryGetValue(k, out v) && v != null)
            {
                int parsed;
                if (int.TryParse(v.ToString(), out parsed)) return parsed;
            }
            return defVal;
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool defVal)
        {
            object v;
            if (d.TryGetValue(k, out v) && v != null)
            {
                bool parsed;
                if (bool.TryParse(v.ToString(), out parsed)) return parsed;
            }
            return defVal;
        }
    }
}
