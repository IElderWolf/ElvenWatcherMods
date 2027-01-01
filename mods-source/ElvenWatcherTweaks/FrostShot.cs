using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.Player;
using BattlefieldPanel;
using HarmonyLib;
using Nekoko;
using Playscript.Command;
using SpellSystem;
using SpellSystem.Definition;
using SpellSystem.Node;

namespace ElvenWatcherTweaks
{
    // Frost Shot, a passive skill of the bow: arrows slow whom they hit, a critical hit twice as much, and hit harder whoever is
    // slowed already. Nothing in the arrows themselves changes: the rule is applied where the game settles the damage.
    internal static class FrostShot
    {
        internal const string Key = "EW_FrostShot";
        internal const int Id = 990125, Frost = 990240;
        private const int GameSlow = 23;
        internal const float Lasts = 2f, PerLayer = 0.05f;
        internal static readonly int[] Layers = { 4, 5, 6 }; // 5% each
        internal static readonly float[] Bonus = { 0.12f, 0.18f, 0.25f };
        // Slowed, freezing (also from Ice Arrow), and by this skill.
        private static readonly HashSet<int> Slowed = new HashSet<int> { GameSlow, 52, 269, 270, Frost };
        private static readonly HashSet<int> Ground = new HashSet<int> { 187, 188, 189 }; // burning ground is not an arrow
        // Blasts of the arrows that explode count.
        private static readonly HashSet<int> Arrows = new HashSet<int>(Reach.Flying.Concat(new[] { Reach.OwnFork, FlurryArrow.Number, MoreArrows.Crystal, MoreArrows.Falling, MoreArrows.Landing, 171, 172, 173, 354 }));

        internal static void Change(AbilityDefinition a, int i, Dictionary<int, ModifierDefinition> modifiers)
        {
            MakePassive(a);
            if (modifiers.ContainsKey(Frost)) { return; }
            ModifierDefinition m = NewSkills.Copy(modifiers[GameSlow]);
            m.modifierNumber = Frost;
            m.modifierTitle = "Frost Shot";
            m.spriteName = "BUFF ICON_59";
            m.modifierDuration = Lasts;
            modifiers[Frost] = m;
        }

        // Only a mark that the skill is learned: it does nothing by itself.
        internal static void MakePassive(AbilityDefinition a)
        {
            a.sensorDefinitions.Clear();
            a.validator.Clear();
            a.impliedSymbols.Clear();
            a.abilityAgentTag = AbilityAgentTag.Passive;
            a.abilityCoolDown = 0f;
        }

        internal static int Level(SpellContextContainerCmpt who, int first)
        {
            if (who == null || who.abilityContexts == null) { return 0; }
            foreach (SpellContext c in who.abilityContexts) { if (c.spellNumber >= first && c.spellNumber < first + 3) { return c.spellNumber - first + 1; } }
            return 0;
        }

        // 0 when this hit is not an arrow of the heroine or the skill is not learned.
        internal static int Level(SpellSensorRunData data) { return Level(data, Id); }

        internal static int Level(SpellSensorRunData data, int first)
        {
            if (!NewSkills.Ready || data == null || data.owner == null || data.spellContext == null) { return 0; }
            GladiatorCmpt owner = data.owner.GetCmpt<GladiatorCmpt>();
            if (owner == null || !owner.isPlayer) { return 0; }
            int shot = data.spellrequest == null ? 0 : data.spellrequest.projectileNumber;
            bool arrow = !Ground.Contains(shot) && ((data.spellContext.agentTag & AbilityAgentTag.BasicAttack) != 0 || Arrows.Contains(shot));
            return arrow ? Level(data.owner.GetCmpt<SpellContextContainerCmpt>(), first) : 0;
        }

        // Asked for every hit in a battle, so without making garbage.
        internal static bool Has(SpellContextContainerCmpt on, HashSet<int> any)
        {
            if (on == null || on.modifierContexts == null) { return false; }
            foreach (SpellContext c in on.modifierContexts) { if (any.Contains(c.spellNumber)) { return true; } }
            return false;
        }

        internal static bool IsSlowed(PropertyContainerCmpt target)
        {
            SpellContextContainerCmpt on = target == null ? null : target.GetCmpt<SpellContextContainerCmpt>();
            return Has(on, Slowed);
        }

        private static readonly Dictionary<int, AddModifierNode> Nodes = new Dictionary<int, AddModifierNode>();

        internal static AddModifierNode Slow(int level, bool critical)
        {
            int layers = Layers[level - 1] * (critical ? 2 : 1);
            AddModifierNode node;
            if (!Nodes.TryGetValue(layers, out node))
            {
                node = Nodes[layers] = new AddModifierNode
                {
                    modifierNumber = Frost, target = SpellGladiatorTarget.Recipients, layer = layers, useCustomizeDuration = true, duration = Lasts,
                    // The stronger slow stays, and every hit starts the time again.
                    overrideModifierDefinitions = new List<OverrideModifierDefinition> { new OverrideModifierDefinition { overrideProperty = OverrideProperty.OverrideCaster | OverrideProperty.OverrideStartTime | OverrideProperty.HigherOverrideModifyLayer, modifyLayerAmount = layers } }
                };
            }
            return node;
        }

        internal static void Before(SpellSensorRunData data, PropertyContainerCmpt target, ref float value, out int level)
        {
            level = Level(data);
            if (level > 0 && IsSlowed(target)) { value *= 1f + Bonus[level - 1]; }
        }
    }

    [HarmonyPatch(typeof(SendDamageNode), "SendDamage")]
    internal static class FrostHit
    {
        private static void Prefix(SpellSensorRunData nodeData, PropertyContainerCmpt property, ref float value, out int __state) { FrostShot.Before(nodeData, property, ref value, out __state); }

        private static void Postfix(SpellSensorRunData nodeData, int __state) { if (__state > 0) { FrostShot.Slow(__state, false).Run(nodeData); } }
    }

    [HarmonyPatch(typeof(SendDamageNode), "SendCritDamage")]
    internal static class FrostCrit
    {
        private static void Prefix(SpellSensorRunData nodeData, PropertyContainerCmpt property, ref float value, out int __state) { FrostShot.Before(nodeData, property, ref value, out __state); }

        private static void Postfix(SpellSensorRunData nodeData, int __state) { if (__state > 0) { FrostShot.Slow(__state, true).Run(nodeData); } }
    }

    // The learned level of every new passive skill joins the abilities without a button.
    [HarmonyPatch(typeof(PlayerAbilityRuntimeBuilder), "BuildLearnedAbilityContexts")]
    internal static class PassiveBinding
    {
        private static void Postfix(List<AbilityProgressionContext> playerSkills, Dictionary<string, AbilityProgressionDefinition> skillDef, List<PlayerAbilityContextDefinition> __result)
        {
            try { Grant(__result, playerSkills, skillDef); }
            catch (Exception e) { Plugin.Log.LogError("Пассивные навыки не добавлены: " + e); }
        }

        internal static void Grant(List<PlayerAbilityContextDefinition> result, List<AbilityProgressionContext> skills, Dictionary<string, AbilityProgressionDefinition> defs)
        {
            if (!NewSkills.Ready || result == null || skills == null || defs == null) { return; }
            foreach (NewSkill skill in NewSkills.All)
            {
                AbilityProgressionDefinition d;
                if (!skill.Passive || !defs.TryGetValue(skill.Key, out d)) { continue; }
                result.RemoveAll(r => r != null && r.number >= skill.Id && r.number < skill.Id + 3);
                AbilityProgressionContext learned = skills.Find(s => s != null && s.abilityName == skill.Key);
                int number = learned == null ? 0 : d.GetAbilityIdAtLevel(Math.Min(learned.level, d.MaxLevel));
                if (number > 0) { result.Add(new PlayerAbilityContextDefinition { number = number, abilityType = PlayerAbilityType.Other, correspondButton = AbilityCorrespondButton.LeftMouse, spellGuiKind = SpellGuiKind.None }); }
            }
        }
    }
}
