using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Battlefield.AI;
using Battlefield.Projectile;
using SpellSystem.Definition;
using UI.NekokoUI.Inventory;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Writes the game's skill tables once into the "export" folder next to the mod, so that new skill levels can be worked
    // out from the real numbers. Reads only; nothing in the game or the save changes.
    internal static class DataExport
    {
        private const string Version = "1";
        private static float _next;
        private static int _seen;
        private static bool _done;

        internal static void Tick(string folder)
        {
            if (_done || Time.unscaledTime < _next) { return; }
            _next = Time.unscaledTime + 2f;
            string dir = Path.Combine(folder, "export"), mark = Path.Combine(dir, "done.txt");
            if (File.Exists(mark) && File.ReadAllText(mark) == Version) { _done = true; return; }
            var defs = UnityEngine.Object.FindObjectOfType<GlobalDefinitionContainerCmpt>(true);
            var loc = UnityEngine.Object.FindObjectOfType<LocalizationContainerCmpt>(true);
            if (defs == null || loc == null || loc.dictionary.Count == 0) { return; }
            int count = defs.abilityDict.Count + defs.modifierDict.Count + defs.projectileDict.Count + defs.golemDefinitions.Count;
            bool ready = count == _seen && defs.abilityDict.Count > 0 && defs.modifierDict.Count > 0 && defs.projectileDict.Count > 0 && defs.golemDefinitions.Count > 0;
            _seen = count;
            if (!ready) { return; } // still loading
            _done = true;
            try
            {
                Directory.CreateDirectory(dir);
                Write(dir, "abilities.bin", defs.abilityDict.Values.ToList());
                Write(dir, "modifiers.bin", defs.modifierDict.Values.ToList());
                Write(dir, "projectiles.bin", defs.projectileDict.Values.ToList());
                Write(dir, "golems.bin", defs.golemDefinitions.Values.ToList());
                foreach (string language in new[] { "EN", loc.language }.Distinct())
                {
                    Dictionary<string, string> words;
                    if (loc.dictionary.TryGetValue(language, out words)) { File.WriteAllLines(Path.Combine(dir, "text_" + language + ".txt"), words.Select(w => w.Key + "\t" + (w.Value ?? "").Replace("\r", "").Replace("\n", "\\n")).ToArray(), Encoding.UTF8); }
                }
                File.WriteAllText(Path.Combine(dir, "tree.txt"), Tree(), Encoding.UTF8);
                File.WriteAllText(mark, Version);
                Plugin.Log.LogInfo("Таблицы навыков сохранены: " + defs.abilityDict.Count + " умений → " + dir);
            }
            catch (Exception e) { Plugin.Log.LogError("Таблицы навыков не сохранились: " + e); }
        }

        internal static void Write<T>(string dir, string name, List<T> list)
        {
            File.WriteAllBytes(Path.Combine(dir, name), Convert.FromBase64String(new Orz.IO.ProtobufSerializer().Serialize(list)));
        }

        // Where the nodes of the skill page stand, and what lies around them.
        private static string Tree()
        {
            var text = new StringBuilder();
            foreach (SkillTreePadHandle pad in Resources.FindObjectsOfTypeAll<SkillTreePadHandle>())
            {
                text.AppendLine("PAD\t" + pad.skillTreeType + "\t" + pad.skillHandles.Count);
                Walk(pad.transform, 0, text);
            }
            return text.ToString();
        }

        private static void Walk(Transform t, int depth, StringBuilder text)
        {
            var r = t as RectTransform;
            var node = t.GetComponent<AbilityNodeHandle>();
            text.Append(' ', depth).Append(t.name);
            if (r != null) { text.Append("\t" + r.anchoredPosition + "\t" + r.sizeDelta + "\t" + r.anchorMin + r.anchorMax + r.pivot); }
            text.Append("\t" + string.Join(",", t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).ToArray()));
            if (node != null) { text.Append("\tNODE " + node.abilityKey); }
            text.AppendLine(t.gameObject.activeSelf ? "" : "\toff");
            if (depth < 8) { foreach (Transform child in t) { Walk(child, depth + 1, text); } }
        }
    }
}
