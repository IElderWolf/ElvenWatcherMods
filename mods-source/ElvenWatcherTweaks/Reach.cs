using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Battlefield;
using Battlefield.AI;
using Battlefield.Projectile;
using Battlefield.Projectile.Node;
using BepInEx.Configuration;
using HarmonyLib;
using Nekoko;
using Nekoko.Command;
using Playscript.Command;
using SaveLoad;
using SpellSystem.Definition;
using SpellSystem.Node;
using UI.NekokoUI.Inventory;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // How far the heroine's arrows fly and her sword reaches, and a longer Spirit Step+. As with the other skill changes, copies
    // replace the game's tables in memory before the game turns them into running rules, so a change needs a restart.
    internal static class Reach
    {
        internal static ConfigEntry<float> Arrows, Sword;
        internal static ConfigEntry<bool> LongStep, LongRevenge;
        internal static float ArrowsNow = 1f, SwordNow = 1f; // what is in force in this session
        internal static bool StepNow, RevengeNow;
        private static bool _arrowsDone, _skillsDone;

        private const float StepSeconds = 10f, RevengeSeconds = 30f;
        internal const int Fork = 169, OwnFork = 990300; // wall turrets shoot the forked arrow too, so the heroine gets her own

        // Every flying projectile of the bow: shots, skills, healing arrows. Traps and blasts do not fly.
        internal static readonly int[] Flying = { 9, Fork, 170, 174, 175, 176, 177, 178, 179, 180, 181, 182, 183, 184, 185, 186, 190, 191, 201, 355, 356 };
        internal static readonly int[] ForkSkills = { 374, 375, 376 };
        // Basic attack, its combos, both also with Giant Strength; Whirlwind, Crushing Chop and the mod's Blood Whirlwind.
        internal static readonly int[] Swings = { 282, 299, 300, 301, 356, 357, 358, 362, 363, 364, 564, 565, 566, 642, 643, 644, 645, 646, 647, 648, 649, 650, 990110, 990111, 990112, 990131, 990132, 990133 };
        private static readonly int[] Blades = { 8, 164, 288 };
        internal static readonly int[] Steps = { 418, 419, 420 }, Revenge = { 567, 568, 569 };

        internal static void Bind(ConfigFile config)
        {
            Arrows = config.Bind("Reach", "Arrows", 2f, new ConfigDescription("Во сколько раз дальше летят стрелы героини. 1 = как в игре. После перезапуска игры.", new AcceptableValueRange<float>(1f, 3f)));
            Sword = config.Bind("Reach", "Sword", 1.2f, new ConfigDescription("Во сколько раз дальше достаёт меч героини. 1 = как в игре. После перезапуска игры.", new AcceptableValueRange<float>(1f, 2f)));
            LongStep = config.Bind("NewSkills", "LongSpiritStep", true, "Spirit Step+: невидимость и усиление после неё по 10 секунд. После перезапуска игры.");
            LongRevenge = config.Bind("NewSkills", "LongRevengeArrow", true, "Revenge Arrow действует 30 секунд. После перезапуска игры.");
        }

        internal static bool Pending { get { return _skillsDone && (Arrows.Value != ArrowsNow || Sword.Value != SwordNow || LongStep.Value != StepNow || LongRevenge.Value != RevengeNow); } }

        // --- arrows: same speed, longer way ---

        internal static void InstallArrows(Dictionary<int, ProjectileDefinition> projectiles)
        {
            if (_arrowsDone) { return; }
            _arrowsDone = true;
            float k = Arrows.Value;
            if (k <= 1f) { return; }
            var done = new Dictionary<int, ProjectileDefinition>();
            foreach (int n in Flying)
            {
                ProjectileDefinition p = NewSkills.Copy(projectiles[n]);
                Lengthen(p, k);
                if (n == Fork) { p.number = OwnFork; }
                done[p.number] = p;
            }
            if (projectiles.ContainsKey(OwnFork)) { throw new InvalidOperationException("номер стрелы занят"); }
            foreach (KeyValuePair<int, ProjectileDefinition> p in done) { projectiles[p.Key] = p.Value; }
            ArrowsNow = k;
        }

        internal static void Lengthen(ProjectileDefinition p, float k)
        {
            List<BaseSpellAssemblyNode> nodes = p.sensorDefinitions.behaviourNodes;
            AppendProjectileMoveNode move = nodes.OfType<AppendProjectileMoveNode>().Single();
            if (move.projectileTweenType != ProjectileTweenType.Move) { throw new InvalidOperationException("снаряд " + p.number + " не летит прямо"); }
            float flight = move.duration;
            move.fDist *= k;
            move.duration *= k;
            // A blast at the end of the flight waits for the whole flight.
            foreach (ProjectileWaitNode w in nodes.OfType<ProjectileWaitNode>().Where(w => w.duration >= flight - 0.001f)) { w.duration *= k; }
            // A burning trail goes on to the new end, with fires twice as far apart so that there are not too many of them.
            List<ProjectileWaitNode> steps = nodes.OfType<ProjectileWaitNode>().Where(w => w.duration < 0.05f).ToList();
            if (steps.Count < 2) { return; }
            float gap = steps[0].duration * 2f;
            ProjectileInstantiateProjectileNode fire = nodes.OfType<ProjectileInstantiateProjectileNode>().Last();
            int at = nodes.IndexOf(fire) + 1, more = Mathf.RoundToInt(flight * (k - 1f) / gap);
            for (int i = 0; i < more; i++)
            {
                ProjectileWaitNode wait = NewSkills.Copy(steps[0]);
                wait.duration = gap;
                nodes.Insert(at++, wait);
                nodes.Insert(at++, NewSkills.Copy(fire));
            }
        }

        // --- sword and Spirit Step+ ---

        internal static void InstallSkills(Dictionary<int, AbilityDefinition> abilities, Dictionary<int, ModifierDefinition> modifiers)
        {
            if (_skillsDone) { return; }
            _skillsDone = true;
            var a = new Dictionary<int, AbilityDefinition>();
            var m = new Dictionary<int, ModifierDefinition>();
            if (ArrowsNow > 1f)
            {
                foreach (int n in ForkSkills)
                {
                    a[n] = NewSkills.Copy(abilities[n]);
                    foreach (InstantiateProjectileNode shot in NewSkills.Nodes<InstantiateProjectileNode>(a[n]).Where(x => x.ammoName == Fork)) { shot.ammoName = OwnFork; }
                }
            }
            float k = Sword.Value;
            if (k > 1f)
            {
                foreach (int n in Swings)
                {
                    AbilityDefinition source;
                    if (!abilities.TryGetValue(n, out source)) { if (n >= 990000) { continue; } throw new InvalidOperationException("нет удара " + n); }
                    a[n] = NewSkills.Copy(source);
                    int hits = 0;
                    // The hit area and its distance from the heroine grow together, so the far edge moves away by exactly this much.
                    foreach (InstantiateProjectileNode hit in NewSkills.Nodes<InstantiateProjectileNode>(a[n]).Where(x => Blades.Contains(x.ammoName))) { hit.scale *= k; hit.targetDist *= k; hits++; }
                    if (hits == 0) { throw new InvalidOperationException("в ударе " + n + " нет области попадания"); }
                    foreach (InstantiateEffectNode look in NewSkills.Nodes<InstantiateEffectNode>(a[n]).Where(x => x.effect == "Crushing Chop")) { look.scale *= k; }
                }
            }
            bool step = LongStep.Value;
            if (step)
            {
                foreach (int n in Steps)
                {
                    a[n] = NewSkills.Copy(abilities[n]);
                    AddModifierNode hide = NewSkills.Nodes<AddModifierNode>(a[n]).Single();
                    hide.duration = StepSeconds;
                    ModifierDefinition hidden = m[hide.modifierNumber] = NewSkills.Copy(modifiers[hide.modifierNumber]);
                    List<AddModifierNode> after = hidden.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<AddModifierNode>().ToList();
                    if (after.Count != 2) { throw new InvalidOperationException("не найдено усиление после невидимости"); }
                    foreach (AddModifierNode buff in after) { buff.duration = StepSeconds; }
                }
            }
            bool revenge = LongRevenge.Value;
            if (revenge)
            {
                foreach (int n in Revenge)
                {
                    a[n] = NewSkills.Copy(abilities[n]);
                    NewSkills.Nodes<AddModifierNode>(a[n]).Single().duration = RevengeSeconds;
                }
            }
            foreach (KeyValuePair<int, AbilityDefinition> x in a) { abilities[x.Key] = x.Value; }
            foreach (KeyValuePair<int, ModifierDefinition> x in m) { modifiers[x.Key] = x.Value; }
            SwordNow = Mathf.Max(1f, k);
            StepNow = step;
            RevengeNow = revenge;
        }

        internal static void AddTexts(LocalizationContainerCmpt loc)
        {
            if (loc == null) { return; }
            foreach (Dictionary<string, string> words in loc.dictionary.Values)
            {
                if (StepNow) { Seconds(words, new[] { "SK216", "SK218", "SK220" }, "7|5", StepSeconds); }
                if (RevengeNow) { Seconds(words, new[] { "SK268", "SK270", "SK272" }, "13|16|19", RevengeSeconds); }
            }
        }

        // Only whole highlighted numbers, not parts of a percentage or a fraction.
        private static void Seconds(Dictionary<string, string> words, string[] keys, string was, float now)
        {
            foreach (string key in keys)
            {
                string text;
                if (!words.TryGetValue(key, out text) || string.IsNullOrEmpty(text)) { continue; }
                words[key] = Regex.Replace(text, @"C\[6\](" + was + ")(?![0-9.%])", "C[6]" + now.ToString("0", CultureInfo.InvariantCulture));
            }
        }
    }

    [HarmonyPatch(typeof(ProjectileSub), "LoadSensor")]
    internal static class LongArrows
    {
        private static void Prefix(GlobalDefinitionContainerCmpt ____globalDefinitionContainer) { Install(____globalDefinitionContainer); }

        internal static void Install(GlobalDefinitionContainerCmpt defs)
        {
            try { Reach.InstallArrows(defs.projectileDict); }
            catch (Exception e) { Plugin.Log.LogError("Дальность стрел осталась обычной: " + e); }
            try { FlurryArrow.Make(defs.projectileDict); }
            catch (Exception e) { Plugin.Log.LogError("Синие стрелы Focused Flurry не добавлены: " + e); }
            try { MoreArrows.Make(defs.projectileDict); }
            catch (Exception e) { Plugin.Log.LogError("Снаряды новых навыков не добавлены: " + e); }
        }
    }

    // --- attribute points: 5 per level instead of 4 ---
    // The game derives the number from the level every time, so the points of past levels appear as soon as a save is loaded,
    // also one that never saw the mod. Without the mod it goes back to its own count; points already spent stay.

    internal static class LevelPoints
    {
        internal const int Game = 4;
        internal static ConfigEntry<bool> Enabled;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Experience", "ExtraAttributePoint", true, "На одно очко характеристик больше за каждый уровень, в том числе за уже полученные.");
        }

        internal static int Extra { get { return Enabled.Value ? 1 : 0; } }

        internal static int Total(int level) { return Mathf.Max(0, (level - 1) * (Game + Extra)); }
    }

    [HarmonyPatch(typeof(SaveLoadControllerSub), "ReconcileUnspentStatPointsAfterLoad")]
    internal static class PointsOnLoad
    {
        private const string Unspent = "Player.Ability.UnspentStatPoints";
        private static readonly StablePropertyKey[] Keys = { StablePropertyKey.StrengthPoint, StablePropertyKey.VitalityPoint, StablePropertyKey.DexterityPoint, StablePropertyKey.IntelligencePoint, StablePropertyKey.DomesticationPoint };

        private static void Postfix(PlayerProfileCmpt ____playerProfile, GlobalParameterCmpt ____globalParameter)
        {
            if (LevelPoints.Extra == 0 || ____playerProfile == null || ____playerProfile.playerProperty == null || ____globalParameter == null) { return; }
            List<PropertyDefinition> p = ____playerProfile.playerProperty;
            int level = Mathf.RoundToInt(p.GetStableValue(StablePropertyKey.Level)), spent = Keys.Sum(k => Mathf.RoundToInt(p.GetStableValue(k)));
            int free = Mathf.Max(0, LevelPoints.Total(level) - spent);
            ____globalParameter.SetInt(Unspent, free);
            Plugin.Log.LogInfo("Очки характеристик: уровень " + level + ", распределено " + spent + ", свободно " + free);
        }
    }

    [HarmonyPatch]
    internal static class PointsRecount
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            List<MethodInfo> found = AccessTools.GetDeclaredMethods(typeof(InventoryControllerSub)).Where(m => m.Name.Contains("TotalStatPointsByLevel")).ToList();
            if (found.Count != 1) { throw new InvalidOperationException("подсчёт очков не найден: " + found.Count); }
            return found.Cast<MethodBase>();
        }

        private static void Postfix(int __0, ref int __result) { __result = LevelPoints.Total(__0); }
    }

    [HarmonyPatch(typeof(ApplyBattleExpToLevelCommand), "Run")]
    internal static class PointsOnLevelUp
    {
        private const string Unspent = "Player.Ability.UnspentStatPoints";

        private static int Level(PlayscriptNodeData data) { return Mathf.RoundToInt(data._PlayerProfile.playerProperty.GetStableValue(StablePropertyKey.Level)); }

        private static void Prefix(PlayscriptNodeData data, out int __state) { __state = Level(data); }

        private static void Postfix(PlayscriptNodeData data, int __state)
        {
            int extra = (Level(data) - __state) * LevelPoints.Extra;
            if (extra > 0) { data._globalParameter.SetInt(Unspent, data._globalParameter.GetInt(Unspent) + extra); }
        }
    }

    [HarmonyPatch(typeof(BattleExpPerformanceApi), "GetDisplayStatPoints")]
    internal static class PointsShown
    {
        private static void Postfix(int realUnspent, ref int __result) { __result += (__result - realUnspent) / LevelPoints.Game * LevelPoints.Extra; }
    }
}
