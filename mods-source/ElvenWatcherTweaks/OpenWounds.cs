using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.AI.Node;
using HarmonyLib;
using Nekoko;
using SpellSystem;
using SpellSystem.Definition;
using SpellSystem.Node;

namespace ElvenWatcherTweaks
{
    // Open Wounds, a passive skill of the sword: hits make enemies bleed, up to five stacks. Five stacks on anyone give the heroine
    // Blood Might: more attack, and every hit opens all five wounds at once. Applied where the game settles the damage.
    internal static class OpenWounds
    {
        internal const string Key = "EW_OpenWounds";
        internal const int Id = 990128, Bleed = 990250, Might = 990251, Full = 5;
        private const int GameBleed = 12, Frenzy = 105, BossMark = 159;
        private const float Gap = 0.25f; // one wound per swing, also when the blade spins
        internal const float Lasts = 5f;
        internal static readonly float[] PerStack = { 0.06f, 0.08f, 0.1f }, Attack = { 0.15f, 0.22f, 0.3f };
        private static readonly HashSet<int> Sword = new HashSet<int> { 8, 164, 165, 166, 288 };

        internal static void Change(AbilityDefinition a, int i, Dictionary<int, ModifierDefinition> modifiers)
        {
            FrostShot.MakePassive(a);
            if (!modifiers.ContainsKey(Bleed))
            {
                ModifierDefinition bleed = NewSkills.Copy(modifiers[GameBleed]); // ticks every second, at most five stacks
                bleed.modifierNumber = Bleed;
                bleed.modifierTitle = "Open Wounds";
                bleed.modifierDuration = Lasts;
                // The game spares bosses, as its bleeding takes a share of their health; these wounds do not.
                bleed.includeLists.RemoveAll(x => x.modifierNumber == BossMark);
                modifiers[Bleed] = bleed;
            }
            ModifierDefinition might = NewSkills.Copy(modifiers[Frenzy]);
            might.modifierNumber = Might + i;
            might.modifierTitle = "Blood Might " + (i + 1);
            might.spriteName = "BUFF ICON_26";
            might.modifierDuration = Lasts;
            InstantiateLoopEffectNode look = might.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<InstantiateLoopEffectNode>().Single();
            foreach (ModifierSensorDefinition s in might.sensorDefinitions) { s.behaviourNodes.RemoveAll(n => n is ModifyStablePropertyNode); }
            NewSkills.InsertAfter(might, look, NewSkills.AttackShare(modifiers, Attack[i]));
            modifiers[might.modifierNumber] = might;
        }

        private static int Level(SpellSensorRunData data) { return Level(data, Id); }

        internal static int Level(SpellSensorRunData data, int first)
        {
            if (!NewSkills.Ready || data == null || data.owner == null || data.spellContext == null) { return 0; }
            GladiatorCmpt owner = data.owner.GetCmpt<GladiatorCmpt>();
            if (owner == null || !owner.isPlayer) { return 0; }
            bool sword = (data.spellContext.agentTag & AbilityAgentTag.BasicAttack) != 0 || (data.spellrequest != null && (Sword.Contains(data.spellrequest.projectileNumber) || MoreSkills.IsLeap(data.spellContext.spellNumber)));
            return sword ? FrostShot.Level(data.owner.GetCmpt<SpellContextContainerCmpt>(), first) : 0;
        }

        private static AddModifierNode Node(int number, int layers, bool add, SpellGladiatorTarget target)
        {
            return new AddModifierNode
            {
                modifierNumber = number, target = target, layer = layers, useCustomizeDuration = true, duration = Lasts,
                overrideModifierDefinitions = new List<OverrideModifierDefinition> { new OverrideModifierDefinition { overrideProperty = OverrideProperty.OverrideCaster | OverrideProperty.OverrideStartTime | OverrideProperty.ModifyLayer, modifyLayerType = add ? ModifyLayerType.Add : ModifyLayerType.Override, modifyLayerAmount = layers } }
            };
        }

        private static readonly AddModifierNode One = Node(Bleed, 1, true, SpellGladiatorTarget.Recipients), All = Node(Bleed, Full, false, SpellGladiatorTarget.Recipients);
        private static readonly AddModifierNode[] Gift = { Node(Might, 1, false, SpellGladiatorTarget.Owner), Node(Might + 1, 1, false, SpellGladiatorTarget.Owner), Node(Might + 2, 1, false, SpellGladiatorTarget.Owner) };

        internal static SpellContext On(SpellContextContainerCmpt who, int number)
        {
            if (who == null || who.modifierContexts == null) { return null; }
            foreach (SpellContext c in who.modifierContexts) { if (c.spellNumber == number) { return c; } }
            return null;
        }

        // Trees, ore and other things that only yield materials do not bleed.
        internal static bool CanBleed(PropertyContainerCmpt target)
        {
            GladiatorCmpt who = target == null ? null : target.GetCmpt<GladiatorCmpt>();
            return who != null && who.faction != 2;
        }

        internal static void After(SpellSensorRunData data, PropertyContainerCmpt target)
        {
            int level = Level(data);
            if (level == 0 || !CanBleed(target)) { return; }
            SpellContextContainerCmpt on = target.GetCmpt<SpellContextContainerCmpt>();
            SpellContext bleed = On(on, Bleed);
            float now = NekokoFunc.GetClockTime(data._timer, target.GetCmpt<GladiatorCmpt>().clockType);
            if (bleed != null && Fresh(now, bleed.startCooldownTime)) { return; }
            (On(data.owner.GetCmpt<SpellContextContainerCmpt>(), Might + level - 1) != null ? All : One).Run(data);
            bleed = On(on, Bleed);
            if (bleed == null || bleed.layer < Full) { return; }
            bleed.layer = bleed.originalLayer = Full;
            Gift[level - 1].Run(data);
        }

        internal static bool Fresh(float now, float last) { return now >= last && now - last < Gap; }

        // What the wounds take each second: a share of the heroine's attack for every stack.
        internal static float Tick(SpellContext bleed)
        {
            if (bleed == null || bleed.caster == null) { return 0f; }
            int level = FrostShot.Level(bleed.caster.GetCmpt<SpellContextContainerCmpt>(), Id);
            PropertyContainerCmpt her = bleed.caster.GetCmpt<PropertyContainerCmpt>();
            float attack;
            if (level == 0 || her == null || !her.currentStableProperty.TryGetValue(StablePropertyKey.Damage, out attack)) { return 0f; }
            return attack * PerStack[level - 1] * Math.Min(Full, Math.Max(0, bleed.layer));
        }
    }

    [HarmonyPatch(typeof(SendDamageNode), "SendDamage")]
    internal static class WoundHit
    {
        private static void Postfix(SpellSensorRunData nodeData, PropertyContainerCmpt property) { OpenWounds.After(nodeData, property); }
    }

    [HarmonyPatch(typeof(SendDamageNode), "SendCritDamage")]
    internal static class WoundCrit
    {
        private static void Postfix(SpellSensorRunData nodeData, PropertyContainerCmpt property) { OpenWounds.After(nodeData, property); }
    }

    // The game's bleeding takes a share of the victim's health; these wounds depend on the heroine.
    [HarmonyPatch(typeof(SendRealDamageNode), "SendDamage")]
    internal static class WoundTick
    {
        private static void Prefix(SpellSensorRunData nodeData, ref float value)
        {
            if (nodeData.spellContext != null && nodeData.spellContext.spellNumber == OpenWounds.Bleed) { value = OpenWounds.Tick(nodeData.spellContext); }
        }
    }
}
