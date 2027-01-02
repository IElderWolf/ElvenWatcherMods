using BepInEx.Configuration;
using HarmonyLib;
using Nekoko.GolemProduction;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // More monsters on expedition maps. The game adds packs until the field is as full as the map allows, and stops for good when
    // the danger set aside for the whole trip is spent. Here the field counts as so many times emptier and every pack costs so
    // many times less danger, so both the crowd and the total grow alike. The game's own limits are not changed.
    internal static class Spawns
    {
        internal static ConfigEntry<float> Times;
        private static float _rest;

        internal static void Bind(ConfigFile config)
        {
            Times = config.Bind("Expedition", "SpawnMultiplier", 1f, new ConfigDescription(Lang.T("Во сколько раз больше монстров на карте экспедиции. 1 = как в игре."), new AcceptableValueRange<float>(0.5f, 5f)));
        }

        internal static float K { get { return Mathf.Clamp(Times.Value, 0.5f, 5f); } }

        // Never down to zero while someone is alive: the game takes zero for a cleared map.
        internal static void Lighten(ref float hazard, ref int count) { hazard /= K; count = Mathf.CeilToInt(count / K - 0.0001f); }

        internal static void Issued(ExpeditionMapProgressHandleCmpt p, int count, float cost)
        {
            float back = 1f - 1f / K;
            if (p.isOvertime)
            {
                p.nextSpawnAllowedAtSec -= p.overtimeSpawnMinIntervalSec * back;
                return;
            }
            _rest += Mathf.CeilToInt(count * cost) * back;
            int whole = (int)_rest;
            _rest -= whole;
            p.hazardLeft += whole;
        }
    }

    [HarmonyPatch(typeof(ExpeditionMapGolemProductionCommandSub), "ComputeExpeditionFieldLoad")]
    internal static class SpawnField
    {
        private static void Postfix(ref float hazard, ref int count) { Spawns.Lighten(ref hazard, ref count); }
    }

    [HarmonyPatch(typeof(ExpeditionMapGolemProductionCommandSub), "IssueOneOrder")]
    internal static class SpawnOrder
    {
        private static void Postfix(int count, float hazardCost, ExpeditionMapProgressHandleCmpt ____progress) { Spawns.Issued(____progress, count, hazardCost); }
    }
}
