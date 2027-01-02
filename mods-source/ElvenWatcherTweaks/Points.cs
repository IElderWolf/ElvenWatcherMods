using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Battlefield;
using BepInEx.Configuration;
using HarmonyLib;
using Nekoko;
using Nekoko.RedDot;
using SaveLoad;
using UI.NekokoUI.Inventory;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Attribute, skill and talent points in a multiple of the game's own number.
    //
    // Attribute and skill points the game counts from the level every time, so a multiple of that count is at once true for all past levels, in any
    // save. Talent points it only keeps as a number that grows; there the save itself remembers how many of them came from here
    // (BonusKey). What the game has given = everything owned, free and spent, less that bonus. So the bonus can be made right again at
    // any time: for points earned without the mod, and back down when the multiple is lowered.
    //
    // When after lowering more is spent than there is, the skills of that class (or the talents) are reset and the rest is free again.
    internal static class Points
    {
        internal const string Unspent = "Player.Ability.UnspentTalentPoints", BonusKey = "ElvenWatcherTweaks.TalentBonus", RateKey = "ElvenWatcherTweaks.SkillRatePercent";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Jobs = { "", "меч", "лук", "посох" };

        internal static ConfigEntry<float> Skill, Talent;
        internal static InventoryControllerSub Page;
        private static bool _own; // our own change of the counter

        internal static void Bind(ConfigFile config)
        {
            Skill = config.Bind("Experience", "SkillPointMultiplier", 1f, new ConfigDescription(Lang.T("Очки навыков: во сколько раз больше, чем в игре (2 за уровень), в том числе за уже полученные уровни. Меняйте в меню F8: при уменьшении лишние очки отзываются."), new AcceptableValueRange<float>(1f, 10f)));
            Talent = config.Bind("Experience", "TalentPointMultiplier", 1f, new ConfigDescription(Lang.T("Очки талантов: во сколько раз больше, чем в игре, в том числе за уже полученные. Меняйте в меню F8: при уменьшении лишние очки отзываются."), new AcceptableValueRange<float>(1f, 10f)));
        }

        internal static int Times(int points, float rate) { return points <= 0 ? points : Mathf.FloorToInt(points * rate + 0.001f); }

        // What the patches put in place of the game's count.
        internal static int Scale(int points) { return Times(points, Skill.Value); }

        // --- skills ---

        private static int SkillTotal(PlayerProfileCmpt p, float rate) { return Times(Mathf.Max(0, (Mathf.RoundToInt(p.playerProperty.GetStableValue(StablePropertyKey.Level)) - 1) * 2), rate); }

        internal static int SkillSpent(PlayerProfileCmpt p, int job)
        {
            Dictionary<string, AbilityProgressionDefinition> defs = ExtraSkills.Defs(p, job);
            List<AbilityProgressionContext> learned = ExtraSkills.Learned(p, job);
            int spent = 0;
            if (defs == null || learned == null) { return 0; }
            foreach (AbilityProgressionContext c in learned)
            {
                AbilityProgressionDefinition d;
                if (c != null && c.level > 0 && !string.IsNullOrEmpty(c.abilityName) && defs.TryGetValue(c.abilityName, out d)) { spent += d.GetTotalUpgradeCostUpTo(c.level); }
            }
            return spent;
        }

        // The classes that have more spent than there would be.
        internal static List<int> Over(PlayerProfileCmpt p, float rate)
        {
            int total = SkillTotal(p, rate);
            return new[] { 1, 2, 3 }.Where(job => SkillSpent(p, job) > total).ToList();
        }

        private static void ResetSkills(PlayerProfileCmpt p, int job)
        {
            foreach (AbilityProgressionContext c in ExtraSkills.Learned(p, job)) { if (c != null) { c.level = 0; } }
            if (Page == null) { return; }
            // the page keeps a picture of its own; these are the steps of its reset button
            foreach (string step in new[] { "ResetSkillTreePage", "EnforceTierGates", "SyncAndRefreshSkillTree", "LoadBindingsForPage", "RebuildBindingOptionsForPage" })
            {
                try { AccessTools.Method(typeof(InventoryControllerSub), step, new[] { typeof(int) }).Invoke(Page, new object[] { job }); }
                catch (Exception e) { Plugin.Log.LogInfo("Страница навыков обновится при открытии (" + step + "): " + (e.InnerException ?? e).Message); }
            }
        }

        // --- attributes ---

        internal const string FreeKey = "Player.Ability.UnspentStatPoints", AttributeKey = "ElvenWatcherTweaks.AttributeRatePercent";
        // Command decides how many partners fit into a party, so it is the last to lose its points
        private static readonly StablePropertyKey[] Stats = { StablePropertyKey.StrengthPoint, StablePropertyKey.VitalityPoint, StablePropertyKey.DexterityPoint, StablePropertyKey.IntelligencePoint };

        private static int Of(PlayerProfileCmpt p, StablePropertyKey k) { return Mathf.RoundToInt(p.playerProperty.GetStableValue(k)); }

        internal static int AttributeSpent(PlayerProfileCmpt p) { return Stats.Sum(k => Of(p, k)) + Of(p, StablePropertyKey.DomesticationPoint); }

        internal static int AttributeTotal(PlayerProfileCmpt p, float rate) { return LevelPoints.Total(Of(p, StablePropertyKey.Level), rate); }

        // Returns what was reset.
        private static string SetAttributes(PlayerProfileCmpt p, GlobalParameterCmpt g)
        {
            string reset = "";
            int now = Mathf.RoundToInt(LevelPoints.Rate.Value * 100f), total = AttributeTotal(p, LevelPoints.Rate.Value), spent = AttributeSpent(p);
            if (spent > total && now < g.GetInt(AttributeKey, 125)) // 125: saves from before the slider had five points for four
            {
                foreach (StablePropertyKey k in Stats) { p.playerProperty.SetStableValue(k, 0f); }
                int command = Of(p, StablePropertyKey.DomesticationPoint);
                reset = command > total ? Lang.T("характеристики") : Lang.T("характеристики (кроме Command)");
                if (command > total) { p.playerProperty.SetStableValue(StablePropertyKey.DomesticationPoint, total); }
                spent = AttributeSpent(p);
            }
            g.SetInt(AttributeKey, now);
            g.SetInt(FreeKey, Mathf.Max(0, total - spent));
            Plugin.Log.LogInfo("Очки характеристик: x" + LevelPoints.Rate.Value.ToString("0.##") + ", всего " + total + ", распределено " + spent + ", свободно " + Mathf.Max(0, total - spent) + (reset.Length > 0 ? ", сброшены" : ""));
            return reset;
        }

        // In the running game the figures that follow from the attributes and the page have to be made anew; after loading the game does it.
        private static void ShowAttributes(PlayerProfileCmpt p)
        {
            try
            {
                var defs = UnityEngine.Object.FindObjectOfType<GlobalDefinitionContainerCmpt>(true);
                if (defs != null) { NekokoGameFormula.ReCountUsingBaseTemplateAndFivePointsInPlace(p.playerProperty, defs); }
                var handle = UnityEngine.Object.FindObjectOfType<InventoryHandle>(true);
                if (Page == null || handle == null || handle.playerLoadoutPanelContext == null) { return; }
                if (handle.playerLoadoutPanelHandle != null) { Page.SyncContextFromPlayer(handle.playerLoadoutPanelContext, handle.playerLoadoutPanelHandle); }
                if (handle.loadoutPanelHandle != null) { Page.SyncContextFromPlayer(handle.playerLoadoutPanelContext, handle.loadoutPanelHandle); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Страница характеристик обновится при открытии: " + e.Message); }
        }

        // --- talents ---

        private static IEnumerable<TalentPropertyKey> Keys { get { return Enum.GetValues(typeof(TalentPropertyKey)).Cast<TalentPropertyKey>().Where(k => k != 0); } }

        // -1 when the prices are not known yet.
        internal static int TalentSpent(PlayerProfileCmpt p)
        {
            p.EnsureTalentPropertyDefinitionsInjected();
            if (p.talentProperties == null || p.talentPropertyDefinitions == null) { return -1; }
            int spent = 0;
            foreach (TalentPropertyKey k in Keys)
            {
                int level = p.talentProperties.GetTalentLevel(k);
                if (level <= 0) { continue; }
                int cost = p.talentPropertyDefinitions.GetTotalCostUpToLevel(k, level);
                if (cost <= 0) { return -1; }
                spent += cost;
            }
            return spent;
        }

        internal struct Count { internal int Free, Spent, Bonus, Own, Total; internal bool Over { get { return Spent > Total; } } }

        // Own: what the game itself has given so far. Total: what there should be with this multiple.
        internal static bool Talents(PlayerProfileCmpt p, GlobalParameterCmpt g, float rate, out Count c)
        {
            c = new Count { Free = g.GetInt(Unspent), Spent = TalentSpent(p), Bonus = Mathf.Max(0, g.GetInt(BonusKey)) };
            if (c.Spent < 0) { return false; }
            if (c.Bonus > c.Free + c.Spent) { c.Bonus = 0; } // a new game has begun in this save
            c.Own = c.Free + c.Spent - c.Bonus;
            c.Total = Times(c.Own, rate);
            return true;
        }

        private static bool SetTalents(PlayerProfileCmpt p, GlobalParameterCmpt g, out bool reset)
        {
            Count c;
            reset = false;
            if (!Talents(p, g, Talent.Value, out c)) { return false; }
            if (c.Over)
            {
                reset = true;
                foreach (TalentPropertyKey k in Keys) { if (p.talentProperties.GetTalentLevel(k) > 0) { p.talentProperties.SetTalentLevel(k, 0); } }
                c.Spent = 0;
                try { TalentPage(); }
                catch (Exception e) { Plugin.Log.LogInfo("Страница талантов обновится при открытии: " + e.Message); }
            }
            _own = true;
            g.SetInt(Unspent, c.Total - c.Spent);
            _own = false;
            g.SetInt(BonusKey, c.Total - c.Own);
            if (reset || c.Total - c.Own != c.Bonus) { Plugin.Log.LogInfo("Очки талантов: от игры " + c.Own + ", с множителем x" + Talent.Value.ToString("0.#") + " - " + c.Total + ", свободно " + (c.Total - c.Spent) + (reset ? ", таланты сброшены" : "")); }
            return true;
        }

        // The talent page shows its own copy of the levels.
        private static void TalentPage()
        {
            var handle = UnityEngine.Object.FindObjectOfType<InventoryHandle>(true);
            if (handle == null || handle.talentInventoryPanelHandle == null || handle.talentInventoryPanelHandle.abilityNodeContexts == null) { return; }
            foreach (AbilityNodeContext n in handle.talentInventoryPanelHandle.abilityNodeContexts)
            {
                n.level = n.committedLevel = 0;
                n.active = false;
            }
            handle.talentInventoryPanelHandle.renew = true;
        }

        // --- when ---

        // After loading a save, and after the slider has been applied. Returns what was reset.
        internal static string Settle(PlayerProfileCmpt p, GlobalParameterCmpt g, bool live = false)
        {
            if (p == null || g == null || p.playerProperty == null) { return ""; }
            var reset = new List<string>();
            string stats = SetAttributes(p, g);
            if (stats.Length > 0) { reset.Add(stats); }
            if (live) { ShowAttributes(p); }
            int now = Mathf.RoundToInt(Skill.Value * 100f);
            if (now < g.GetInt(RateKey, 100)) // only a lowered multiple takes skills away, never a change of prices
            {
                foreach (int job in Over(p, Skill.Value)) { ResetSkills(p, job); reset.Add(Lang.T("навыки (") + Lang.T(Jobs[job]) + ")"); }
            }
            g.SetInt(RateKey, now);
            bool talents;
            if (SetTalents(p, g, out talents)) { if (talents) { reset.Add(Lang.T("таланты")); } }
            else { Plugin.Log.LogWarning("Очки талантов не пересчитаны: таблица цен ещё не загружена."); }
            Refresh();
            return string.Join(", ", reset.ToArray());
        }

        private static void Refresh()
        {
            if (Page == null) { return; }
            for (int job = 1; job <= 3; job++)
            {
                try { AccessTools.Method(typeof(InventoryControllerSub), "SyncAndRefreshSkillTree", new[] { typeof(int) }).Invoke(Page, new object[] { job }); }
                catch (Exception) { return; } // the page has not been built yet and will count by itself
            }
        }

        internal static void Earned(GlobalParameterCmpt g, string key)
        {
            if (_own || key != Unspent || Talent == null) { return; }
            PlayerProfileCmpt p = Profile;
            bool reset;
            if (p != null) { SetTalents(p, g, out reset); }
        }

        private static PlayerProfileCmpt _profile;

        internal static PlayerProfileCmpt Profile { get { return _profile != null ? _profile : _profile = UnityEngine.Object.FindObjectOfType<PlayerProfileCmpt>(true); } }

        // --- the sliders: nothing changes until the button is pressed ---

        private static float _stat, _skill = -1f, _talent = -1f, _nextText;
        private static string _text = "";
        private static bool _can;

        internal static void Draw(GlobalParameterCmpt g, Action<string> say)
        {
            if (_skill < 0f) { _stat = LevelPoints.Rate.Value; _skill = Skill.Value; _talent = Talent.Value; }
            GUILayout.Label(Lang.T("Очки характеристик: x") + _stat.ToString("0.##") + (_stat == 1f ? Lang.T(" (как в игре, 4 за уровень)") : ", " + (_stat * 4f).ToString("0.#") + Lang.T(" за уровень")));
            float stat = Mathf.Round(GUILayout.HorizontalSlider(_stat, 1f, 10f) * 4f) / 4f;
            GUILayout.Label(Lang.T("Очки навыков: x") + _skill.ToString("0.#") + (_skill == 1f ? Lang.T(" (как в игре, 2 за уровень)") : ", " + (_skill * 2f).ToString("0.#") + Lang.T(" за уровень")));
            float skill = Mathf.Round(GUILayout.HorizontalSlider(_skill, 1f, 10f) * 2f) / 2f;
            GUILayout.Label(Lang.T("Очки талантов: x") + _talent.ToString("0.#") + (_talent == 1f ? Lang.T(" (как в игре)") : ""));
            float talent = Mathf.Round(GUILayout.HorizontalSlider(_talent, 1f, 10f) * 2f) / 2f;
            bool moved = stat != _stat || skill != _skill || talent != _talent;
            if (Event.current.type == EventType.Layout && Time.unscaledTime >= _nextText) { _nextText = Time.unscaledTime + 0.5f; _text = Explain(g, out _can); }
            _stat = stat;
            _skill = skill;
            _talent = talent;
            if (moved) { _nextText = 0f; }
            if (_text.Length > 0) { GUILayout.Label(_text); }
            if (!_can) { return; }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Lang.T("Применить")))
            {
                LevelPoints.Rate.Value = _stat;
                Skill.Value = _skill;
                Talent.Value = _talent;
                string reset = Settle(Profile, g, true);
                _nextText = 0f;
                say(reset.Length == 0 ? Lang.T("Очки пересчитаны") : Lang.T("Сброшены ") + reset + Lang.T(", очки свободны"));
            }
            if (GUILayout.Button(Lang.T("Отмена"))) { _stat = LevelPoints.Rate.Value; _skill = Skill.Value; _talent = Talent.Value; _nextText = 0f; }
            GUILayout.EndHorizontal();
        }

        private static string Explain(GlobalParameterCmpt g, out bool can)
        {
            can = false;
            if (_stat == LevelPoints.Rate.Value && _skill == Skill.Value && _talent == Talent.Value) { return ""; }
            PlayerProfileCmpt p = Profile;
            if (p == null || g == null || p.playerProperty == null || p.playerProperty.Count == 0 || p.playerProperty.GetStableValue(StablePropertyKey.Level) < 1f) { return Lang.T("Сначала загрузите сохранение"); }
            if (Companions.Battle != null && Companions.Battle.isOpen) { return Lang.T("Во время боя менять нельзя"); }
            Count c;
            if (!Talents(p, g, _talent, out c)) { return Lang.T("Таланты ещё не загружены"); }
            can = true;
            var changes = new List<string>();
            if (_stat != LevelPoints.Rate.Value) { changes.Add(Lang.T("Характеристики: было ") + AttributeTotal(p, LevelPoints.Rate.Value) + Lang.T(", станет ") + AttributeTotal(p, _stat)); }
            if (_skill != Skill.Value) { changes.Add(Lang.T("Навыки на класс: было ") + SkillTotal(p, Skill.Value) + Lang.T(", станет ") + SkillTotal(p, _skill)); }
            if (_talent != Talent.Value) { changes.Add(Lang.T("Таланты: было ") + (c.Free + c.Spent) + Lang.T(", станет ") + c.Total); }
            string text = string.Join("\n", changes.ToArray());
            List<string> reset = _skill < Skill.Value ? Over(p, _skill).Select(job => Lang.T("навыки (") + Lang.T(Jobs[job]) + ")").ToList() : new List<string>();
            if (c.Over) { reset.Add(Lang.T("таланты")); }
            if (_stat < LevelPoints.Rate.Value && AttributeSpent(p) > AttributeTotal(p, _stat))
            {
                bool command = Of(p, StablePropertyKey.DomesticationPoint) > AttributeTotal(p, _stat);
                reset.Insert(0, command ? Lang.T("характеристики") : Lang.T("характеристики (кроме Command)"));
                if (command) { text += Lang.T("\nCommand тоже уменьшится: проверьте, помещается ли отряд"); }
            }
            return reset.Count == 0 ? text : text + Lang.T("\nПотрачено больше, чем останется. Будут сброшены: ") + string.Join(", ", reset.ToArray());
        }
    }

    [HarmonyPatch(typeof(SaveLoadControllerSub), "ReconcileUnspentStatPointsAfterLoad")]
    internal static class BonusPointsOnLoad
    {
        internal static string Note; // for the window to show

        private static void Postfix(PlayerProfileCmpt ____playerProfile, GlobalParameterCmpt ____globalParameter)
        {
            try
            {
                string reset = Points.Settle(____playerProfile, ____globalParameter);
                if (reset.Length > 0) { Note = Lang.T("Множитель очков стал меньше. Сброшены ") + reset; }
            }
            catch (Exception e) { Plugin.Log.LogError("Очки навыков и талантов не пересчитаны: " + e); }
        }
    }

    [HarmonyPatch(typeof(GlobalParameterCmpt), "AddInt")]
    internal static class TalentPointEarned
    {
        private static bool _failed;

        private static void Postfix(GlobalParameterCmpt __instance, string key, int delta)
        {
            if (_failed || delta <= 0) { return; }
            try { Points.Earned(__instance, key); }
            catch (Exception e) { _failed = true; Plugin.Log.LogError("Очки талантов: " + e); }
        }
    }

    // (level - 1) * 2 in the count of free points and in the red dot of the skill page.
    [HarmonyPatch]
    internal static class SkillPointsByLevel
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(InventoryControllerSub), "GetSkillPointsForPage");
            yield return AccessTools.DeclaredMethod(typeof(RedDotPointUtility), "HasUpgradableSkill");
            yield return AccessTools.DeclaredMethod(typeof(RedDotPointUtility), "HasStatPoints");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            List<CodeInstruction> all = code.ToList();
            int at = all.FindIndex(1, c => c.opcode == OpCodes.Mul);
            bool stats = original.Name == "HasStatPoints"; // (level - 1) * 4
            if (at < 1 || all[at - 1].opcode != (stats ? OpCodes.Ldc_I4_4 : OpCodes.Ldc_I4_2)) { throw new InvalidOperationException("подсчёт очков навыков изменился: " + original.Name); }
            all.Insert(at + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(stats ? typeof(LevelPoints) : typeof(Points), "Scale")));
            return all;
        }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "GetSkillPointsForPage")]
    internal static class SkillPageFound
    {
        private static void Prefix(InventoryControllerSub __instance) { Points.Page = __instance; }
    }

    // The counter that runs up while a battle is being summed up.
    [HarmonyPatch(typeof(BattleExpPerformanceApi), "GetDisplaySkillPoints")]
    internal static class SkillPointsShown
    {
        private static void Postfix(int realUnspent, ref int __result) { __result = realUnspent + Points.Scale(__result - realUnspent); }
    }
}
