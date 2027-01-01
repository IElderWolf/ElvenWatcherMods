using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UI.NekokoUI.Cellar;
using UnityEngine;

[assembly: AssemblyVersion("1.0.0.0")]

namespace QueenQuizExport
{
    // Read-only: once the game has loaded its text tables, writes the Queen's quiz with the correct answers to a text file.
    [BepInPlugin("user.elvenwatcher.quizexport", "Elven Watcher Quiz Export", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static string OutputPath;

        private void Awake()
        {
            Log = Logger;
            OutputPath = Path.Combine(Path.GetDirectoryName(Info.Location), "QueenQuizAnswers.txt");
            new Harmony("user.elvenwatcher.quizexport").CreateClassProcessor(typeof(AfterTablesLoaded)).Patch();
            Log.LogInfo("Жду загрузки таблиц игры.");
        }

        internal static string Build(string csv, Dictionary<string, Dictionary<string, string>> tables, out int count)
        {
            List<CellarQuestionData> questions = CellarQuestionBankParser.Parse(csv);
            string[] langs = new[] { "EN", "RU" }.Where(tables.ContainsKey).ToArray();
            if (langs.Length == 0) { langs = tables.Keys.Take(1).ToArray(); }
            var sb = new StringBuilder();
            count = questions.Count;
            sb.AppendLine("Вопросов: " + count + ". Языки в таблицах: " + string.Join(", ", tables.Keys.ToArray()));
            foreach (CellarQuestionData q in questions)
            {
                sb.AppendLine();
                foreach (string lang in langs)
                {
                    sb.AppendLine(q.groupKey + " " + "[" + lang + "] " + Text(tables[lang], q.questionKey));
                    foreach (CellarQuestionOptionData o in q.options)
                    {
                        sb.AppendLine((o.isCorrect ? "  >>> " : "      ") + Text(tables[lang], o.localizationKey));
                    }
                }
            }
            return sb.ToString();
        }

        private static string Text(Dictionary<string, string> table, string key)
        {
            string v;
            return table.TryGetValue(key, out v) && !string.IsNullOrEmpty(v) ? v.Replace("\r", "").Replace("\n", " ") : key;
        }
    }

    [HarmonyPatch(typeof(LocalizationContainerCmpt), "ReadAll")]
    internal static class AfterTablesLoaded
    {
        private static void Postfix(LocalizationContainerCmpt __instance)
        {
            try
            {
                TextAsset asset = __instance.textAssets.FirstOrDefault(a => a != null && a.name == "女王題庫")
                    ?? __instance.textAssets.FirstOrDefault(a => a != null && a.text.Contains("QA1011"));
                if (asset == null) { Plugin.Log.LogWarning("Таблица викторины не найдена."); return; }
                int count;
                string text = Plugin.Build(asset.text, __instance.dictionary, out count);
                File.WriteAllText(Plugin.OutputPath, text, new UTF8Encoding(true));
                Plugin.Log.LogInfo("Вопросов сохранено: " + count + " → " + Plugin.OutputPath);
            }
            catch (Exception e) { Plugin.Log.LogError("Не удалось сохранить викторину: " + e); }
        }
    }
}
