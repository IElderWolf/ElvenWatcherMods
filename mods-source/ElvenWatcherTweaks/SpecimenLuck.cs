using System;
using System.Collections.Generic;
using ArticleDriftMessage;
using Battlefield;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Statuettes drop more often. What the statuette gains comes off the "nothing" entry of the same table, so every other item
    // keeps its own chance. The game's tables are not changed, each throw gets its own list, and so the slider works at once.
    internal static class SpecimenLuck
    {
        private const string Specimen = "標本", Nothing = "無"; // the game's own names in the drop table

        internal static ConfigEntry<int> Times;

        internal static void Bind(ConfigFile config)
        {
            Times = config.Bind("Loot", "SpecimenChance", 1, new ConfigDescription(Lang.T("Во сколько раз чаще выпадают статуэтки. 1 = как в игре."), new AcceptableValueRange<int>(1, 20)));
        }

        internal static List<ArticleDropRate> Better(List<ArticleDropRate> rates, Func<ArticleDropRate, bool> without)
        {
            int k = Times.Value, statue = -1, empty = -1;
            if (k <= 1 || rates == null) { return rates; }
            for (int i = 0; i < rates.Count; i++)
            {
                if (rates[i].articleId == Specimen) { statue = i; }
                else if (rates[i].articleId == Nothing) { empty = i; }
            }
            // gathering and chests have no statuettes; one that she already owns is left out by the game
            if (statue < 0 || rates[statue].rate <= 0f || without != null && without(rates[statue])) { return rates; }
            float more = rates[statue].rate * (k - 1);
            var list = new List<ArticleDropRate>(rates);
            list[statue] = With(rates[statue], rates[statue].rate + more);
            if (empty >= 0) { list[empty] = With(rates[empty], Mathf.Max(0f, rates[empty].rate - more)); }
            return list;
        }

        private static ArticleDropRate With(ArticleDropRate r, float rate) { return new ArticleDropRate(r.articleId, r.minAmount, r.maxAmount, rate); }
    }

    [HarmonyPatch(typeof(SpellUtility), "RollOneArticle", new[] { typeof(List<ArticleDropRate>), typeof(BattlefieldTransferCmpt), typeof(Func<ArticleDropRate, bool>) })]
    internal static class SpecimenRoll
    {
        private static void Prefix(ref List<ArticleDropRate> dropRates, Func<ArticleDropRate, bool> excludePredicate) { dropRates = SpecimenLuck.Better(dropRates, excludePredicate); }
    }
}
