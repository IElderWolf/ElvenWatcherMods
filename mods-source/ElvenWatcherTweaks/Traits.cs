using System;
using BepInEx.Configuration;
using Battlefield.TargetSelection;
using HarmonyLib;
using Nekoko.CompanionTrait;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // The game never gives more than 4 traits of ranks 1-3, 3 of rank 4 and 2 of rank 5: that is how its odds table ends. The traits
    // of one monster may be any in number, every screen and every sum just goes through the list. Wild monsters have none while they
    // are enemies: the traits are rolled when one is tamed, so more of them makes no enemy stronger.
    // The other rules of the roll stay: no trait twice, one of a family within a rank, one dispatch trait, two town ones.
    internal static class Traits
    {
        internal const int Most = 8;
        internal static ConfigEntry<bool> NoLimit;
        internal static ConfigEntry<int> Caught;
        internal static bool Taming;

        internal static void Bind(ConfigFile config)
        {
            NoLimit = config.Bind("Partners", "EditorNoTraitLimit", false, Lang.T("Редактор партнёров: любое число особенностей каждого ранга."));
            Caught = config.Bind("Taming", "TraitsPerRank", 0, new ConfigDescription(Lang.T("Сколько особенностей каждого ранга самое меньшее получает пойманный монстр. 0 = как в игре."), new AcceptableValueRange<int>(0, Most)));
        }

        internal static int Count(int rolled) { return Taming ? Math.Max(rolled, Mathf.Clamp(Caught.Value, 0, Most)) : rolled; }
    }

    [HarmonyPatch(typeof(GetTamedGolemNode), "Run")]
    internal static class TamedTraits
    {
        private static void Prefix() { Traits.Taming = true; }

        private static void Finalizer() { Traits.Taming = false; }
    }

    [HarmonyPatch(typeof(CompanionTraitResolverUtility), "RollCountForStar")]
    internal static class TraitCount
    {
        private static void Postfix(ref int __result) { __result = Traits.Count(__result); }
    }
}
