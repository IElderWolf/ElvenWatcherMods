using AssemblyCommand;
using Battlefield;
using Battlefield.AI.Node;
using Battlefield.TargetSelection;
using BepInEx.Configuration;
using HarmonyLib;
using SpellSystem;
using SpellSystem.Node;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // A shorter wait between attempts to tame. The game waits 25 seconds after a throw and 5 after a cancelled choice of target,
    // and does not count the heroine's cooldown reduction there. Only this skill's own counter changes, so the slider works at once.
    internal static class Taming
    {
        internal const int Skill = 1000;
        private const float Finish = 1.25f; // the closing scene of an attempt; a new one must not start inside it

        internal static ConfigEntry<int> Cut;

        internal static void Bind(ConfigFile config)
        {
            Cut = config.Bind("Taming", "CooldownCut", 0, new ConfigDescription(Lang.T("На сколько процентов короче перезарядка приручения. 0 = как в игре, 100 = без перезарядки."), new AcceptableValueRange<int>(0, 100)));
        }

        internal static float Shorter(float seconds) { return Cut.Value <= 0 ? seconds : Mathf.Max(0.1f, seconds * (100 - Cut.Value) / 100f); }

        internal static bool Ours(SpellContext spell) { return spell != null && spell.spellNumber == Skill && spell.spellType == SpellTypeFilter.Ability; }

        internal static void Shorten(SpellContext spell) { if (Cut.Value > 0 && Ours(spell)) { spell.cooldownDuration = Shorter(spell.cooldownDuration); } }

        internal static void HoldUntilFinished(SpellContext spell, float now)
        {
            if (Cut.Value <= 0 || !Ours(spell)) { return; }
            spell.cooldownDuration = Mathf.Max(spell.cooldownDuration, now + Finish - spell.startCooldownTime);
        }
    }

    [HarmonyPatch(typeof(StartSpellCooldownNode), "Run")]
    internal static class TamingCooldown
    {
        private static void Postfix(SpellSensorRunData data) { Taming.Shorten(data.spellContext); }
    }

    [HarmonyPatch(typeof(ResetSpellCooldownNode), "Run")]
    internal static class TamingCancelled
    {
        private static void Postfix(SpellSensorRunData data) { Taming.Shorten(data.spellContext); }
    }

    [HarmonyPatch(typeof(CheckTamingNode), "Run")]
    internal static class TamingFinished
    {
        private static void Postfix(SpellSensorRunData data, Result __result)
        {
            if (__result != Result.Done) { return; }
            Taming.HoldUntilFinished(data.spellContext, NekokoFunc.GetClockTime(data._timer, data.owner.GetCmpt<GladiatorCmpt>().clockType));
        }
    }
}
