using System.Collections.Generic;
using System.Reflection;
using Battlefield;
using Battlefield.AI.Node;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using SpellSystem.Node;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Passive companions: they leave the fight, come back and walk beside the heroine until called to fight again.
    internal static class Companions
    {
        internal static bool Passive;
        internal static ConfigEntry<KeyCode> Key;
        internal static ConfigEntry<float> Distance;

        private static BattlefieldTransferCmpt _battle;
        private static bool _armed;
        private static float _nextSearch;

        internal static BattlefieldTransferCmpt Battle
        {
            get
            {
                if (_battle == null && Time.unscaledTime >= _nextSearch)
                {
                    _nextSearch = Time.unscaledTime + 1f; // the search goes through the whole scene
                    _battle = Object.FindObjectOfType<BattlefieldTransferCmpt>(true);
                }
                return _battle;
            }
        }

        // Reacts to a tap. Alt+Tab and Alt+F4 must not count, so the key works on release.
        internal static bool Tapped()
        {
            IInputSystem input = UnityInput.Current;
            if (input.GetKeyDown(Key.Value)) { _armed = true; }
            if (!Application.isFocused || input.GetKey(KeyCode.Tab) || input.GetKey(KeyCode.F4)) { _armed = false; }
            if (!input.GetKeyUp(Key.Value)) { return false; }
            bool tap = _armed;
            _armed = false;
            return tap;
        }

        internal static bool IsCompanion(GladiatorCmpt g) { return g != null && !g.isPlayer && g.faction == 0; }

        internal static void Set(bool passive)
        {
            Passive = passive;
            BattlefieldTransferCmpt battle = passive ? Battle : null;
            if (battle == null || !battle.isOpen || battle.gladiators == null) { return; }
            foreach (GladiatorCmpt g in battle.gladiators)
            {
                // Without fighting points the game itself calls a companion back to the heroine.
                if (!IsCompanion(g) || !IsFollower(g.orinGolemAgentType)) { continue; }
                PropertyContainerCmpt p = g.GetCmpt<PropertyContainerCmpt>();
                if (p != null && (p.gladiatorFlag & GladiatorFlag.SPIRIT) == 0 && p.currentUnstableProperty.ContainsKey(UnstablePropertyKey.FightingPoint)) { p.currentUnstableProperty[UnstablePropertyKey.FightingPoint] = 0f; }
            }
        }

        private static bool IsFollower(GolemAgentType type) { return type == GolemAgentType.Pattern01 || type == GolemAgentType.Pattern02 || type == GolemAgentType.Pattern03; }
    }

    // Casting and chasing both ask this first; following does not.
    [HarmonyPatch(typeof(PartnerAiNode), "HasFightingPoint")]
    internal static class PassiveCompanions
    {
        private static void Postfix(GolemAgentNodeData nodeData, ref bool __result)
        {
            if (Companions.Passive && __result && Companions.IsCompanion(nodeData.currentGladiator)) { __result = false; }
        }
    }

    // The game calls a companion back when it is CRange away from the heroine, and past BRange every attack costs it a
    // fighting point. Both grow for the time of those checks only; walking beside her without enemies stays as it was.
    [HarmonyPatch]
    internal static class CompanionDistance
    {
        internal struct State
        {
            internal Dictionary<StablePropertyKey, float> Stats;
            internal float B, C;
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PartnerAiNode), "NoFightingPointOutOfRange");
            yield return AccessTools.DeclaredMethod(typeof(PartnerAiCastSpellNode), "DoTick");
            yield return AccessTools.DeclaredMethod(typeof(PartnerAiCastSpellStepByStepNode), "DoTick");
        }

        private static void Prefix(GolemAgentNodeData __0, out State __state)
        {
            __state = default(State);
            float scale = Companions.Distance.Value;
            if (scale <= 1f || Companions.Passive || !Companions.IsCompanion(__0.currentGladiator)) { return; }
            PropertyContainerCmpt p = __0.currentGladiator.GetCmpt<PropertyContainerCmpt>();
            float b, c;
            if (p == null || !p.currentStableProperty.TryGetValue(StablePropertyKey.BRange, out b) || !p.currentStableProperty.TryGetValue(StablePropertyKey.CRange, out c)) { return; }
            __state.Stats = p.currentStableProperty;
            __state.B = b;
            __state.C = c;
            p.currentStableProperty[StablePropertyKey.BRange] = b * scale;
            p.currentStableProperty[StablePropertyKey.CRange] = c * scale;
        }

        private static void Finalizer(State __state)
        {
            if (__state.Stats == null) { return; }
            __state.Stats[StablePropertyKey.BRange] = __state.B;
            __state.Stats[StablePropertyKey.CRange] = __state.C;
        }
    }
}
