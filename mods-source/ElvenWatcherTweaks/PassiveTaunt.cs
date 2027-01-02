using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.Aggro;
using Battlefield.Player;
using BattlefieldPanel;
using BepInEx.Configuration;
using HarmonyLib;
using Nekoko;
using Playscript.Command;
using SpellSystem.Condition;
using SpellSystem.Definition;
using SpellSystem.Node;

namespace ElvenWatcherTweaks
{
    // The warrior's Taunt as a skill that needs no button: once learned, it taunts everyone in range again every second.
    // Built the way the game builds its own passives; the definitions are replaced in memory only.
    internal static class PassiveTaunt
    {
        internal const string Skill = "嘲諷";
        internal const float Every = 1f;
        private const int First = 305, Levels = 3, Sample = 317; // 317: the game's own passive half of Flame Armor

        internal static ConfigEntry<bool> Enabled;
        internal static bool Ready;
        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>();

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("NewSkills", "PassiveTaunt", false, Lang.T("Таунт воина работает всегда, без кнопки. Вступает в силу после перезапуска игры."));
        }

        internal static bool Is(int ability) { return ability >= First && ability < First + Levels; }

        internal static void Install(Dictionary<int, AbilityDefinition> abilities)
        {
            if (Ready || !Enabled.Value) { return; }
            var done = new List<AbilityDefinition>();
            Texts.Clear();
            for (int i = 0; i < Levels; i++)
            {
                AbilityDefinition a = NewSkills.Copy(abilities[First + i]);
                TauntHateNode taunt = NewSkills.Nodes<TauntHateNode>(a).Single();
                taunt.maxTauntCount = 64;
                AbilitySensorDefinition always = NewSkills.Copy(abilities[Sample]).sensorDefinitions.Single(s => s.eventCondition is OnUpdateRequestCondition);
                always.conditions.RemoveAll(c => c is ExistModifierCondition);
                if (!always.conditions.Any(c => c is ModifierCooldownCondition)) { throw new InvalidOperationException("нет условия перезарядки"); }
                ResetPassiveSpellCooldownNode pause = always.behaviourNodes.OfType<ResetPassiveSpellCooldownNode>().Single();
                pause.duration = Every;
                always.behaviourNodes.Clear();
                always.behaviourNodes.Add(pause);
                always.behaviourNodes.Add(taunt);
                a.sensorDefinitions.Clear();
                a.sensorDefinitions.Add(always);
                a.validator.Clear();
                a.abilityAgentTag = AbilityAgentTag.Passive;
                a.abilityCoolDown = 0f;
                done.Add(a);
                string tiles = taunt.tauntRadius.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), seconds = taunt.tauntLockDuration.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                Texts[a.abilityUiDescribeKey] = new[]
                {
                    "C[5]Passive.C[E] You are always the target for enemies within C[6]" + tiles + " tilesC[E]. They keep attacking you for C[6]" + seconds + "sC[E] after leaving the range.",
                    "C[5]被動C[E]，C[6]" + tiles + "格C[E]內的目標始終會攻擊自己，離開範圍後持續C[6]" + seconds + "秒C[E]"
                };
            }
            foreach (AbilityDefinition a in done) { abilities[a.abilityNumber] = a; }
            Ready = true;
        }

        // No button, no cost, no cooldown on the skill page.
        internal static void Change(Dictionary<string, AbilityProgressionDefinition> warrior)
        {
            AbilityProgressionDefinition d;
            if (!Ready || warrior == null || !warrior.TryGetValue(Skill, out d)) { return; }
            d.noBinding = true;
            d.spellGuiKind = SpellGuiKind.None;
            for (int i = 0; i < d.levels.Count; i++)
            {
                AbilityLevelRow row = d.levels[i];
                row.cooldownSec = 0f;
                row.spCost = 0;
                d.levels[i] = row;
            }
        }

        internal static void AddTexts(LocalizationContainerCmpt loc)
        {
            if (!Ready || loc == null) { return; }
            foreach (KeyValuePair<string, Dictionary<string, string>> language in loc.dictionary)
            {
                foreach (KeyValuePair<string, string[]> t in Texts) { if (language.Value.ContainsKey(t.Key)) { language.Value[t.Key] = t.Value[language.Key == "TW" ? 1 : 0]; } }
            }
        }

        // The learned level joins the player's abilities whether or not a button is still saved for it.
        internal static void Grant(List<PlayerAbilityContextDefinition> result, List<AbilityProgressionContext> skills, Dictionary<string, AbilityProgressionDefinition> defs)
        {
            AbilityProgressionDefinition d;
            if (!Ready || result == null || skills == null || defs == null || !defs.TryGetValue(Skill, out d) || !Is(d.GetAbilityIdAtLevel(1))) { return; }
            result.RemoveAll(r => r != null && Is(r.number));
            AbilityProgressionContext learned = skills.Find(s => s != null && s.abilityName == Skill);
            int number = learned == null ? 0 : d.GetAbilityIdAtLevel(Math.Min(learned.level, d.MaxLevel));
            if (number <= 0) { return; }
            result.Add(new PlayerAbilityContextDefinition { number = number, abilityType = PlayerAbilityType.Other, correspondButton = AbilityCorrespondButton.LeftMouse, spellGuiKind = SpellGuiKind.None });
        }
    }

    [HarmonyPatch(typeof(PlayerAbilityRuntimeBuilder), "BuildLearnedAbilityContexts")]
    internal static class PassiveTauntBinding
    {
        private static void Postfix(List<AbilityProgressionContext> playerSkills, Dictionary<string, AbilityProgressionDefinition> skillDef, List<PlayerAbilityContextDefinition> __result)
        {
            try { PassiveTaunt.Grant(__result, playerSkills, skillDef); }
            catch (Exception e) { Plugin.Log.LogError("Пассивный таунт не добавлен: " + e); }
        }
    }
}
