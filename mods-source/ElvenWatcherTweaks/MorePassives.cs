using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.AI.Node;
using Battlefield.Appearance;
using Battlefield.Movement;
using Definition;
using DriftMessage;
using HarmonyLib;
using Nekoko;
using SpellSystem;
using SpellSystem.Condition;
using SpellSystem.Definition;
using SpellSystem.Node;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Passive skills of the second set. Like the earlier ones they change nothing in the attacks themselves: the rules are applied
    // where the game settles the damage of a hit.

    // Sword: harder hits on the nearly dead, and health for every kill.
    internal static class Executioner
    {
        internal const string Key = "EW_Executioner";
        internal const int Id = 990137;
        internal const float Below = 0.35f;
        internal static readonly float[] Bonus = { 0.2f, 0.3f, 0.4f }, Heal = { 0.02f, 0.03f, 0.04f };
    }

    // Sword: a hit that leaves the heroine nearly dead brings her defence and healing, now and then.
    internal static class SecondWind
    {
        internal const string Key = "EW_SecondWind";
        internal const int Id = 990140, Buff = 990260;
        private const int Adrenaline = 66, GuardianShield = 125;
        internal const float Below = 0.35f, Lasts = 8f;
        internal static readonly float[] Defence = { 0.3f, 0.45f, 0.6f }, Heal = { 0.02f, 0.03f, 0.04f }, Rest = { 60f, 50f, 40f };
        private static float _last = float.MinValue;

        internal static void MakeModifiers(Dictionary<int, ModifierDefinition> modifiers)
        {
            for (int i = 0; i < 3; i++)
            {
                ModifierDefinition m = NewSkills.Copy(modifiers[Adrenaline]); // heals every second, from the game's own zombie
                m.modifierNumber = Buff + i;
                m.modifierTitle = "Second Wind " + (i + 1);
                m.modifierDuration = Lasts;
                NewSkills.SetShare((SingleSpellArgument)m.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<SendHealNode>().Single().heal, Heal[i]);
                ModifyStablePropertyNode speed = NewSkills.Property(m, StablePropertyKey.AttackSpeed), defence = NewSkills.Copy(NewSkills.Property(modifiers[GuardianShield], StablePropertyKey.Defense));
                NewSkills.SetShare((SingleSpellArgument)defence.spellArgument, Defence[i]);
                NewSkills.InsertAfter(m, speed, defence);
                foreach (ModifierSensorDefinition s in m.sensorDefinitions) { s.behaviourNodes.Remove(speed); }
                modifiers[m.modifierNumber] = m;
            }
        }

        // The battle clock starts anew with every battle.
        internal static bool Rested(float now, float last, float rest) { return now < last || now - last >= rest; }

        internal static void After(SpellSensorRunData data, PropertyContainerCmpt her, GladiatorCmpt who, float health)
        {
            SpellContextContainerCmpt spells = her.GetCmpt<SpellContextContainerCmpt>();
            int level = FrostShot.Level(spells, Id);
            if (level == 0 || health <= 0f || health > her.currentStableProperty[StablePropertyKey.MaxHealth] * Below) { return; }
            float now = NekokoFunc.GetClockTime(data._timer, who.clockType);
            if (!Rested(now, _last, Rest[level - 1])) { return; }
            new AddModifierNode
            {
                modifierNumber = Buff + level - 1, target = SpellGladiatorTarget.Recipients, layer = 1, useCustomizeDuration = true, duration = Lasts,
                overrideModifierDefinitions = new List<OverrideModifierDefinition> { new OverrideModifierDefinition { overrideProperty = OverrideProperty.OverrideCaster | OverrideProperty.OverrideStartTime } }
            }.Run(data);
            if (OpenWounds.On(spells, Buff + level - 1) != null) { _last = now; }
        }
    }

    // Bow: the farther, the harder.
    internal static class EagleEye
    {
        internal const string Key = "EW_EagleEye";
        internal const int Id = 990152;
        internal const float From = 3f;
        internal static readonly float[] PerTile = { 0.03f, 0.04f, 0.05f }, Most = { 0.3f, 0.4f, 0.5f };

        internal static float Bonus(int level, float tiles) { return Mathf.Clamp((tiles - From) * PerTile[level - 1], 0f, Most[level - 1]); }
    }

    // Staff: a part of every hit goes to SP.
    internal static class ManaShield
    {
        internal const string Key = "EW_ManaShield";
        internal const int Id = 990167;
        internal static readonly float[] Share = { 0.25f, 0.35f, 0.45f };

        // The hit before defence that leaves the given part of its damage after defence: the game takes v*v/(v+def).
        internal static float Weaken(float value, float defence, float left)
        {
            float t = left * value * value / (value + defence);
            return (t + Mathf.Sqrt(t * t + 4f * t * defence)) / 2f;
        }

        internal static void Before(PropertyContainerCmpt her, float defence, float more, int level, ref float value)
        {
            float sp = her.currentUnstableProperty[UnstablePropertyKey.SkillPoint], health = her.currentStableProperty[StablePropertyKey.MaxHealth], most = her.currentStableProperty[StablePropertyKey.MaxSkillPoint];
            if (value <= 0f || sp <= 0f || health <= 0f || most <= 0f) { return; }
            float share = Share[level - 1], cost = value * value / (value + defence) * more / health * most * share;
            if (float.IsNaN(cost) || float.IsInfinity(cost) || cost <= 0f) { return; }
            if (cost > sp) { share *= sp / cost; cost = sp; }
            her.currentUnstableProperty[UnstablePropertyKey.SkillPoint] = sp - cost;
            value = Weaken(value, defence, 1f - share);
        }
    }

    // Staff: harder hits on whoever suffers from an element.
    internal static class Mastery
    {
        internal const string Key = "EW_ElementalMastery";
        internal const int Id = 990170;
        internal static readonly float[] Bonus = { 0.15f, 0.2f, 0.3f };
        private static readonly HashSet<int> Elements = new HashSet<int> { 1, 2, 11, 23, 42, 43, 52, 88, 269, 270, FrostShot.Frost };

        internal static bool Suffers(SpellContextContainerCmpt on) { return on != null && on.modifierContexts != null && on.modifierContexts.Any(c => Elements.Contains(c.spellNumber)); }
    }

    // Staff: kills give SP back.
    internal static class ArcaneFlow
    {
        internal const string Key = "EW_ArcaneFlow";
        internal const int Id = 990188;
        internal static readonly float[] Gain = { 0.04f, 0.06f, 0.08f };
    }

    // Staff: for a while, harder and faster.
    internal static class Surge
    {
        internal const string Key = "EW_ArcaneSurge";
        internal const int Id = 990185, Buff = 990270;
        private const int Frenzy = 105;
        internal static readonly float[] Attack = { 0.25f, 0.35f, 0.45f }, Speed = { 0.1f, 0.15f, 0.2f }, Lasts = { 10f, 12f, 14f };

        internal static void MakeModifiers(Dictionary<int, ModifierDefinition> modifiers)
        {
            for (int i = 0; i < 3; i++)
            {
                ModifierDefinition m = NewSkills.Copy(modifiers[Frenzy]);
                m.modifierNumber = Buff + i;
                m.modifierTitle = "Arcane Surge " + (i + 1);
                m.modifierDuration = Lasts[i];
                ModifyStablePropertyNode speed = NewSkills.Property(m, StablePropertyKey.AttackSpeed), drain = NewSkills.Property(m, StablePropertyKey.StealHealth);
                NewSkills.SetShare((SingleSpellArgument)speed.spellArgument, Speed[i]);
                foreach (ModifierSensorDefinition s in m.sensorDefinitions) { s.behaviourNodes.Remove(drain); }
                NewSkills.InsertAfter(m, speed, NewSkills.AttackShare(modifiers, Attack[i]));
                modifiers[m.modifierNumber] = m;
            }
        }

        // The gesture of Particle Burst, with this strength in place of its barrier.
        internal static void Change(AbilityDefinition a, int i)
        {
            NewSkills.Nodes<ModifierCustomResetSecondCooldownNode>(a).Single().duration = 1f;
            foreach (AbilitySensorDefinition s in a.sensorDefinitions) { s.behaviourNodes.RemoveAll(n => n is InstantiateProjectileNode); }
            a.sensorDefinitions.RemoveAll(s => s.behaviourNodes.Any(n => n is SendDamageNode));
            AddModifierNode gift = NewSkills.Nodes<AddModifierNode>(a).Single();
            gift.modifierNumber = Buff + i;
            gift.useCustomizeDuration = true;
            gift.duration = Lasts[i];
        }
    }

    // Staff: after a hit the lightning strikes the nearest enemy that it has not struck yet.
    internal static class Chain
    {
        internal const int Id = 990173;
        internal const float Far = 5f;
        internal static readonly int[] Leaps = { 3, 4, 5 };
        private static readonly HashSet<GladiatorCmpt> Struck = new HashSet<GladiatorCmpt>();

        internal static void After(SpellSensorRunData data, GladiatorCmpt from, GladiatorCmpt to)
        {
            int level = data.spellContext == null ? -1 : data.spellContext.spellNumber - Id;
            if (level < 0 || level > 2 || data.spellrequest == null) { return; }
            int step = data.spellrequest.layer;
            if (step == 1) { Struck.Clear(); }
            Struck.Add(to);
            if (step < 1 || step > Leaps[level]) { return; }
            Vector3 here = to.GetCmpt<GolemAppearanceCmpt>().pivot.position;
            List<GladiatorCmpt> all = SpellUtility.GetGladiatorByFactionFilter(from, data.battlefieldTransfer, FactionFilter.Enemy);
            GladiatorCmpt next = null;
            Vector2 way = Vector2.zero;
            float best = Far;
            try
            {
                foreach (GladiatorCmpt g in all)
                {
                    if (g == null || g.entity == null || g.faction == 2 || Struck.Contains(g) || !g.entity.gameObject.activeInHierarchy) { continue; }
                    PropertyContainerCmpt p = g.GetCmpt<PropertyContainerCmpt>();
                    GolemAppearanceCmpt look = g.GetCmpt<GolemAppearanceCmpt>();
                    if (p == null || look == null || (p.gladiatorFlag & (GladiatorFlag.INVISIBLE | GladiatorFlag.Dead)) != 0 || p.currentUnstableProperty[UnstablePropertyKey.Health] <= 0f) { continue; }
                    Vector2 d = look.pivot.position - here;
                    if (d.magnitude >= best) { continue; }
                    best = d.magnitude;
                    next = g;
                    way = d;
                }
            }
            finally { GladiatorCmptListPool.Release(all); }
            if (next == null) { return; }
            new InstantiateProjectileNode
            {
                ammoName = MoreArrows.Strike, layer = step + 1, scale = 0.7f, stickOnTarget = false, locationReferType = LocationReferType.Target, spellTarget = SpellGladiatorTarget.Recipients,
                targetCreateEffectLocationLocalType = CreateEffectLocationLocalType.VfxPoint, targetEffectOnGladiatorPoint = EffectOnGladiatorPoint.Center, targetXYPosition = new ProtoVector2 { x = way.x, y = way.y },
                targetProjectileRotateDirection = ProjectileRotateDirection.LocalRotation, cancelRotation = true
            }.Run(data);
        }
    }

    internal static class MoreRules
    {
        internal struct Hit
        {
            internal int Kill;      // level of Executioner when this is a sword hit
            internal float Health;  // before the hit
        }

        internal static void Before(SpellSensorRunData data, PropertyContainerCmpt target, bool critical, ref float value, out Hit hit)
        {
            hit = new Hit();
            if (!NewSkills.Ready || data == null || data.owner == null || target == null || target.entity == null) { return; }
            GladiatorCmpt from = data.owner.GetCmpt<GladiatorCmpt>(), to = target.GetCmpt<GladiatorCmpt>();
            if (from == null || to == null) { return; }
            if (to.isPlayer)
            {
                int shield = FrostShot.Level(to.GetCmpt<SpellContextContainerCmpt>(), ManaShield.Id);
                if (shield == 0) { return; }
                float defence = Mathf.Max(0f, target.currentStableProperty[StablePropertyKey.Defense]) * (critical ? 0.6f : 1f);
                ManaShield.Before(target, defence, critical ? data.owner.GetCmpt<PropertyContainerCmpt>().currentStableProperty[StablePropertyKey.CriticalDamage] / 100f : 1f, shield, ref value);
                return;
            }
            if (!from.isPlayer) { return; }
            hit.Health = target.currentUnstableProperty[UnstablePropertyKey.Health];
            hit.Kill = OpenWounds.CanBleed(target) ? OpenWounds.Level(data, Executioner.Id) : 0;
            if (hit.Kill > 0 && hit.Health < target.currentStableProperty[StablePropertyKey.MaxHealth] * Executioner.Below) { value *= 1f + Executioner.Bonus[hit.Kill - 1]; }
            int eye = FrostShot.Level(data, EagleEye.Id);
            if (eye > 0)
            {
                GolemAppearanceCmpt here = from.GetCmpt<GolemAppearanceCmpt>(), there = to.GetCmpt<GolemAppearanceCmpt>();
                if (here != null && there != null) { value *= 1f + EagleEye.Bonus(eye, Vector2.Distance(here.pivot.position, there.pivot.position)); }
            }
            int mastery = FrostShot.Level(from.GetCmpt<SpellContextContainerCmpt>(), Mastery.Id);
            if (mastery > 0 && Mastery.Suffers(to.GetCmpt<SpellContextContainerCmpt>())) { value *= 1f + Mastery.Bonus[mastery - 1]; }
        }

        private static void Flow(SpellSensorRunData data, GladiatorCmpt her)
        {
            int level = FrostShot.Level(her.GetCmpt<SpellContextContainerCmpt>(), ArcaneFlow.Id);
            if (level == 0) { return; }
            PropertyContainerCmpt p = her.GetCmpt<PropertyContainerCmpt>();
            float most = p.currentStableProperty[StablePropertyKey.MaxSkillPoint], now = p.currentUnstableProperty[UnstablePropertyKey.SkillPoint], gain = Mathf.Min(most - now, Mathf.Round(most * ArcaneFlow.Gain[level - 1]));
            if (gain < 1f) { return; }
            p.currentUnstableProperty[UnstablePropertyKey.SkillPoint] = now + gain;
            SpellUtility.ShowDriftText(data, her, DriftMessageType.SkillPoint, gain);
        }

        internal static void After(SpellSensorRunData data, PropertyContainerCmpt target, Hit hit)
        {
            if (!NewSkills.Ready || data == null || data.owner == null || target == null || target.entity == null) { return; }
            GladiatorCmpt to = target.GetCmpt<GladiatorCmpt>();
            if (to == null) { return; }
            float health = target.currentUnstableProperty[UnstablePropertyKey.Health];
            if (to.isPlayer) { SecondWind.After(data, target, to, health); return; }
            GladiatorCmpt from = data.owner.GetCmpt<GladiatorCmpt>();
            if (from == null || !from.isPlayer) { return; }
            Chain.After(data, from, to);
            if (hit.Health > 0f && health <= 0f && OpenWounds.CanBleed(target)) { Flow(data, from); }
            if (hit.Kill == 0 || hit.Health <= 0f || health > 0f) { return; }
            PropertyContainerCmpt her = data.owner.GetCmpt<PropertyContainerCmpt>();
            float most = her.currentStableProperty[StablePropertyKey.MaxHealth], now = her.currentUnstableProperty[UnstablePropertyKey.Health], heal = Mathf.Min(most - now, Mathf.Round(most * Executioner.Heal[hit.Kill - 1]));
            if (now <= 0f || heal < 1f) { return; }
            her.currentUnstableProperty[UnstablePropertyKey.Health] = now + heal;
            SpellUtility.ShowDriftText(data, data.owner.GetCmpt<GladiatorCmpt>(), DriftMessageType.Heal, heal);
        }
    }

    [HarmonyPatch(typeof(SendDamageNode), "SendDamage")]
    internal static class MoreHit
    {
        private static void Prefix(SpellSensorRunData nodeData, PropertyContainerCmpt property, ref float value, out MoreRules.Hit __state) { MoreRules.Before(nodeData, property, false, ref value, out __state); }

        private static void Postfix(SpellSensorRunData nodeData, PropertyContainerCmpt property, MoreRules.Hit __state) { MoreRules.After(nodeData, property, __state); }
    }

    [HarmonyPatch(typeof(SendDamageNode), "SendCritDamage")]
    internal static class MoreCrit
    {
        private static void Prefix(SpellSensorRunData nodeData, PropertyContainerCmpt property, ref float value, out MoreRules.Hit __state) { MoreRules.Before(nodeData, property, true, ref value, out __state); }

        private static void Postfix(SpellSensorRunData nodeData, PropertyContainerCmpt property, MoreRules.Hit __state) { MoreRules.After(nodeData, property, __state); }
    }
}
