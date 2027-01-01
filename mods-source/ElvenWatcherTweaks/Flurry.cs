using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyCommand;
using Battlefield;
using HarmonyLib;
using SpellSystem;
using SpellSystem.Condition;
using SpellSystem.Definition;
using SpellSystem.Node;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Focused Flurry: shots that hit build up Focus; four stacks can be spent on a few seconds of fast shooting in which every
    // shot is a burst of five arrows, one right behind the other. Built on the game's Multishot, which also swaps the basic attack.
    internal static class Flurry
    {
        internal const string Key = "EW_Flurry", NotReady = Key + "_wait";
        internal const int Id = 990119, Shot = 990122, Buff = 990220, Focus = 990230, Full = 4, Arrows = 5;
        private const float FocusTime = 8f, Gap = 0.035f, Pause = 0.25f;
        internal static readonly float[] Speed = { 0.25f, 0.35f, 0.45f }, Hit = { 0.35f, 0.42f, 0.5f }, Lasts = { 6f, 6f, 6f };
        private static readonly int[] Multishot = { 401, 402, 403 };

        // All the basic attacks of the bow: plain, with Forked Arrow, and while Multishot, Ice or Fire Arrow lasts.
        internal static readonly int[] Attacks = { 116, 374, 375, 376, 399, 400, 401, 402, 403, 407, 408, 409, 413, 414, 415 };
        internal static bool Ready;

        internal static void Change(AbilityDefinition a, int i, Dictionary<int, AbilityDefinition> abilities, Dictionary<int, ModifierDefinition> modifiers)
        {
            abilities[Shot + i] = MakeShot(abilities[Multishot[i]], i);
            modifiers[Buff + i] = MakeBuff(modifiers, i);
            if (!modifiers.ContainsKey(Focus)) { modifiers[Focus] = MakeFocus(modifiers); }

            AddModifierNode on = NewSkills.Nodes<AddModifierNode>(a).Single();
            on.modifierNumber = Buff + i;
            on.duration = Lasts[i];
            a.impliedSymbols.Single().number = Shot + i;
            a.validator.Add(new ExistModifierValidator { modifier = Focus, failMessageKey = NotReady });
            AbilitySensorDefinition cast = a.sensorDefinitions.Single(s => s.behaviourNodes.Contains(on));
            cast.behaviourNodes.Insert(cast.behaviourNodes.IndexOf(on), new RemoveSpecificModifierNode { modifierNumber = Focus, target = SpellGladiatorTarget.Owner });
            // A quick gesture: the whole effect lasts only a few seconds.
            foreach (GolemWaitNode w in cast.behaviourNodes.OfType<GolemWaitNode>().Where(w => w.duration > 0.3f)) { w.duration = 0.08f; }
            foreach (ModifierCustomResetSecondCooldownNode c in cast.behaviourNodes.OfType<ModifierCustomResetSecondCooldownNode>()) { c.duration = 0.5f; }
        }

        private static AbilityDefinition MakeShot(AbilityDefinition source, int i)
        {
            AbilityDefinition a = NewSkills.Copy(source);
            a.abilityNumber = Shot + i;
            a.abilityTitle = "Focused Flurry shot " + (i + 1);
            a.validator.OfType<ExistModifierValidator>().Single().modifier = Buff + i;
            NewSkills.Hit(a, Hit[i]);
            List<BaseSpellAssemblyNode> nodes = a.sensorDefinitions.Single(s => s.behaviourNodes.Any(n => n is InstantiateProjectileNode)).behaviourNodes;
            int groups = 0;
            for (int at = 0; at < nodes.Count; at++)
            {
                if (!(nodes[at] is InstantiateProjectileNode)) { continue; }
                int count = 1;
                while (at + count < nodes.Count && nodes[at + count] is InstantiateProjectileNode) { count++; }
                // after the fan: the recoil step, then the wait until the next shot; the burst takes its time from that wait
                var recoil = nodes[at + count] as AppendMoveRequestNode;
                var rest = nodes[at + count + 1] as GolemWaitNode;
                if (count != Arrows || recoil == null || rest == null || rest.duration <= Gap * (Arrows - 1)) { throw new InvalidOperationException("выстрел устроен иначе"); }
                InstantiateProjectileNode arrow = NewSkills.Copy((InstantiateProjectileNode)nodes[at]);
                arrow.targetOffsetAngle = 0f;
                nodes.RemoveRange(at, count + 1);
                var burst = new List<BaseSpellAssemblyNode>();
                for (int n = 0; n < Arrows; n++)
                {
                    InstantiateProjectileNode one = NewSkills.Copy(arrow);
                    one.targetOffsetAngle = new[] { 0f, 1.2f, -1.2f, 0.6f, -0.6f }[n]; // so that the arrows can be told apart
                    burst.Add(one);
                    if (n == 0) { burst.Add(recoil); }
                    if (n == Arrows - 1) { break; }
                    GolemWaitNode gap = NewSkills.Copy(rest);
                    gap.duration = Gap;
                    burst.Add(gap);
                }
                rest.duration -= Gap * (Arrows - 1);
                nodes.InsertRange(at, burst);
                at += burst.Count - 1;
                groups++;
            }
            if (groups == 0) { throw new InvalidOperationException("нет выстрелов"); }
            // Five pushes one after another would throw everything away from the heroine.
            foreach (AppendStrickenMoveRequestNode push in NewSkills.Nodes<AppendStrickenMoveRequestNode>(a).Where(p => p.fDist < 1f)) { push.fDist = 0.12f; }
            return a;
        }

        private static ModifierDefinition MakeBuff(Dictionary<int, ModifierDefinition> modifiers, int i)
        {
            ModifierDefinition m = NewSkills.Copy(modifiers[131]);
            m.modifierNumber = Buff + i;
            m.modifierTitle = "Focused Flurry " + (i + 1);
            m.spriteName = "BUFF ICON_61";
            ModifyStablePropertyNode speed = NewSkills.Copy(NewSkills.Property(modifiers[156], StablePropertyKey.AttackSpeed));
            NewSkills.SetShare((SingleSpellArgument)speed.spellArgument, Speed[i]);
            NewSkills.InsertAfter(m, m.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<InstantiateLoopEffectNode>().Single(), speed);
            return m;
        }

        private static ModifierDefinition MakeFocus(Dictionary<int, ModifierDefinition> modifiers)
        {
            ModifierDefinition m = NewSkills.Copy(modifiers[131]);
            m.modifierNumber = Focus;
            m.modifierTitle = "Focus";
            m.spriteName = "BUFF ICON_49";
            m.miscTag = MiscTag.None; // shows the number of stacks
            m.modifierDuration = FocusTime;
            m.sensorDefinitions.RemoveAll(s => s.behaviourNodes.Any(n => n is InstantiateLoopEffectNode));
            return m;
        }

        // The last step, when all other changes of the basic attacks are in place.
        internal static void Finish(Dictionary<int, AbilityDefinition> abilities)
        {
            if (Ready || !abilities.ContainsKey(Id)) { return; }
            var done = new List<AbilityDefinition>();
            foreach (int n in Attacks)
            {
                AbilityDefinition a = NewSkills.Copy(abilities[n]);
                for (int i = 0; i < 3; i++) { a.validator.Insert(0, new NotExistModifierValidator { modifier = Buff + i }); }
                List<BaseSpellAssemblyNode> hit = a.sensorDefinitions.Single(s => s.eventCondition is OnThisProjectileHitToEntityEventCondition && ((OnThisProjectileHitToEntityEventCondition)s.eventCondition).layer == 1).behaviourNodes;
                int at = hit.FindIndex(x => x is SendDamageNode);
                if (at < 0) { throw new InvalidOperationException("в выстреле " + n + " нет удара"); }
                hit.Insert(at, new AddModifierNode
                {
                    modifierNumber = Focus, target = SpellGladiatorTarget.Owner, layer = 1, useCustomizeDuration = true, duration = FocusTime,
                    overrideModifierDefinitions = new List<OverrideModifierDefinition> { new OverrideModifierDefinition { overrideProperty = OverrideProperty.OverrideCaster | OverrideProperty.OverrideStartTime | OverrideProperty.ModifyLayer, modifyLayerType = ModifyLayerType.Add, modifyLayerAmount = 1 } }
                });
                done.Add(a);
            }
            foreach (AbilityDefinition a in done) { abilities[a.abilityNumber] = a; }
            Ready = true;
        }

        internal static Func<float> Clock = () => Time.time;
        private static float _last = -1f;

        // One stack per shot, only with the skill on a button, and none while the flurry lasts.
        internal static bool MayGain(SpellContextContainerCmpt who)
        {
            if (who == null || !who.abilityContexts.Any(c => c.spellNumber >= Id && c.spellNumber < Id + 3)) { return false; }
            if (who.modifierContexts.Any(c => c.spellNumber >= Buff && c.spellNumber < Buff + 3)) { return false; }
            float now = Clock();
            if (now >= _last && now - _last < Pause) { return false; }
            _last = now;
            return true;
        }

        internal static SpellContext Stacks(SpellContextContainerCmpt who) { return who == null ? null : who.modifierContexts.FirstOrDefault(c => c.spellNumber == Focus); }
    }

    [HarmonyPatch(typeof(AddModifierNode), "Run")]
    internal static class FocusGain
    {
        private static bool Prefix(AddModifierNode __instance, SpellSensorRunData nodeData, ref Result __result)
        {
            if (__instance.modifierNumber != Flurry.Focus) { return true; }
            __result = Result.Done;
            return nodeData.owner != null && Flurry.MayGain(nodeData.owner.GetCmpt<SpellContextContainerCmpt>());
        }

        private static void Postfix(AddModifierNode __instance, SpellSensorRunData nodeData)
        {
            if (__instance.modifierNumber != Flurry.Focus || nodeData.owner == null) { return; }
            SpellContext s = Flurry.Stacks(nodeData.owner.GetCmpt<SpellContextContainerCmpt>());
            if (s != null && s.layer > Flurry.Full) { s.layer = s.originalLayer = Flurry.Full; }
        }
    }

    [HarmonyPatch(typeof(ExistModifierValidator), "Evaluate")]
    internal static class FocusFull
    {
        private static void Postfix(ExistModifierValidator __instance, AbilityValidatorData evaluateData, ref bool __result)
        {
            if (!__result || __instance.modifier != Flurry.Focus) { return; }
            SpellContext s = Flurry.Stacks(evaluateData.owner.GetCmpt<SpellContextContainerCmpt>());
            __result = s != null && s.layer >= Flurry.Full;
        }
    }
}
