using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UI.NekokoUI.Workshop;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Thirty levels of proficiency instead of ten for the four benches that process materials. The game keeps the whole experience
    // in the save even past its last level and works the level out anew, so experience gathered at level 10 counts at once, and
    // without the mod the benches simply show level 10 again.
    internal static class Workbenches
    {
        internal const int Levels = 30;
        private const int GameLevels = 10;
        private const float Step = 4000f;
        private static readonly float[] Best = { 100f, 90f, 75f, 60f }; // chance at the last level, from the simplest material to the rarest

        internal static ConfigEntry<bool> Enabled;
        private static MaterialProcessingHandle _page;
        private static bool _done, _failed;
        private static List<float> _steps;
        private static List<List<float>> _chances;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Workshop", "ThirtyLevels", false, Lang.T("Мастерство обработки материалов растёт до 30 уровня вместо 10."));
        }

        // true: the numbers changed and the levels have to be worked out again
        internal static bool Apply(MaterialProcessingHandle page)
        {
            if (_failed || page == null) { return false; }
            if (_page != page)
            {
                if (page.levelUpExpThresholds == null || page.levelUpExpThresholds.Count != GameLevels || page.materialGradeDatas.Count != Best.Length || page.materialGradeDatas.Any(g => g.successRatesPerLevel.Count != GameLevels))
                {
                    _failed = true;
                    Plugin.Log.LogWarning("Мастерство обработки устроено иначе, остаётся 10 уровней.");
                    return false;
                }
                _page = page;
                _done = false;
                _steps = page.levelUpExpThresholds;
                _chances = page.materialGradeDatas.Select(g => g.successRatesPerLevel).ToList();
            }
            if (_done == Enabled.Value) { return false; }
            _done = Enabled.Value;
            List<MaterialGradeData> order = page.materialGradeDatas.OrderBy(g => g.expPerUnit).ToList();
            page.levelUpExpThresholds = _done ? Longer(_steps) : _steps;
            for (int i = 0; i < page.materialGradeDatas.Count; i++) { page.materialGradeDatas[i].successRatesPerLevel = _done ? Higher(_chances[i], Best[order.IndexOf(page.materialGradeDatas[i])]) : _chances[i]; }
            return true;
        }

        internal static List<float> Longer(List<float> steps)
        {
            var all = new List<float>(steps);
            while (all.Count < Levels) { all.Add(Step); }
            return all;
        }

        internal static List<float> Higher(List<float> chances, float best)
        {
            var all = new List<float>(chances);
            float from = chances[chances.Count - 1];
            for (int i = 1; all.Count < Levels; i++) { all.Add((float)Math.Round(from + (best - from) * i / (Levels - chances.Count), 1)); }
            return all;
        }
    }

    [HarmonyPatch(typeof(MaterialProcessingControllerSub), "SessionRefresh")]
    internal static class WorkbenchLevels
    {
        private static readonly System.Reflection.MethodInfo Count = AccessTools.Method(typeof(MaterialProcessingControllerSub), "ReCountWorkbenchLevel");

        private static void Prefix(MaterialProcessingControllerSub __instance, MaterialProcessingHandle handle)
        {
            if (!Workbenches.Apply(handle)) { return; }
            foreach (WorkbenchContext bench in handle.benchContext.Values) { Count.Invoke(__instance, new object[] { handle, bench }); }
            handle.CallAllHandleRenew();
        }
    }
}
