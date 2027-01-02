using System;
using System.Collections.Generic;
using System.Linq;
using Article;
using Battlefield.AI;
using BepInEx.Configuration;
using HarmonyLib;
using Nekoko.GolemProduction;
using Nekoko.SharedProgress;
using TMPro;
using UI.NekokoUI.Tooltip;
using UI.NekokoUI.TransportHub;
using UnityEngine;
using UnityEngine.UI;

namespace ElvenWatcherTweaks
{
    // On the page where a place for an expedition is chosen: a mark on every local monster whose specimen the library still
    // lacks, and their number on the place's plate; under every monster a paw tells whether she has one of the kind. It only reads the game's data.
    internal static class SpecimenMarks
    {
        private const string MarkName = "ElvenWatcherTweaks_mark", PawName = "ElvenWatcherTweaks_paw", PlateName = "ElvenWatcherTweaks_count";
        internal const string MissingKey = "ElvenWatcherTweaks_specimen_no", OwnedKey = "ElvenWatcherTweaks_specimen_yes";

        internal const string Free = "_free", Caught = "_caught"; // the same lines with a word about catching

        internal static ConfigEntry<bool> Enabled, Paws;
        private static Sprite _mark, _plate;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Expedition", "SpecimenMarks", true, Lang.T("Отмечать на выборе места экспедиции существ, чьей статуэтки ещё нет в библиотеке."));
            Paws = config.Bind("Expedition", "MapCaughtMarks", true, Lang.T("На выборе места экспедиции отмечать лапкой, какие существа уже пойманы, а какие нет."));
        }

        internal static void AddTexts(LocalizationContainerCmpt loc)
        {
            foreach (KeyValuePair<string, Dictionary<string, string>> language in loc.dictionary)
            {
                bool tw = language.Key == "TW";
                language.Value[MissingKey] = tw ? "C[7]尚未獲得標本C[E]" : "C[7]Specimen not found yetC[E]";
                language.Value[OwnedKey] = tw ? "已獲得標本" : "Specimen already in the library";
                foreach (string key in new[] { MissingKey, OwnedKey })
                {
                    language.Value[key + Caught] = language.Value[key] + (tw ? "\n已捕獲" : "\nCaught");
                    language.Value[key + Free] = language.Value[key] + (tw ? "\nC[7]尚未捕獲C[E]" : "\nC[7]Not caught yetC[E]");
                }
            }
        }

        // --- what is missing ---

        // The same choice of stage as on the page itself (ExpeditionControllerSub.GetDisplayStageIndex), counted from zero.
        internal static int Stage(ExpeditionMapProgress p, int stages)
        {
            return p == null || stages <= 0 ? 0 : Mathf.Clamp(p.unlockStage == 0 ? 1 : p.unlockStage + 1, 1, Mathf.Min(p.unlockStageMax, stages)) - 1;
        }

        // Monsters that can appear at this stage, in the order the page shows them.
        internal static List<int> Monsters(ExpeditionMapTableCmpt table, MapStageId place, int stage)
        {
            List<ExpeditionSpawnRuleDefinition> rules;
            List<int> known;
            if (!table.expeditionSpawnRules.TryGetValue(place, out rules) || rules == null || rules.Count == 0) { return table.encounterGolemTable.TryGetValue(place, out known) && known != null ? known : new List<int>(); }
            return rules.Where(r => r != null && r.stageWeights != null && r.stageWeights.Length > 0 && r.stageWeights[Mathf.Clamp(stage, 0, r.stageWeights.Length - 1)] > 0).Select(r => r.golemNumber).Distinct().ToList();
        }

        internal static bool Owned(ManifestTransferCmpt manifest, string specimen)
        {
            ArticleContainer bag;
            return manifest.articleStorage.TryGetValue(ManifestTransferCmpt.PlayerSpecimenBagKey, out bag) && bag != null && bag.stackables.ContainsKey(specimen) || SharedProgressApi.HasLibrarySpecimen(specimen);
        }

        internal static bool Lacks(ManifestTransferCmpt manifest, GlobalDefinitionContainerCmpt defs, int monster)
        {
            GolemDefinition def;
            return defs.golemDefinitions.TryGetValue(monster, out def) && def != null && !string.IsNullOrEmpty(def.specimenArticleId) && !Owned(manifest, def.specimenArticleId);
        }

        // --- the page ---

        internal static void Show(ExpeditionHandle page, ExpeditionMapTableCmpt table, GlobalDefinitionContainerCmpt defs, SpriteContainerCmpt sprites, ManifestTransferCmpt manifest)
        {
            bool on = Enabled.Value;
            Func<MapStageId, List<int>> local = place =>
            {
                List<ExpeditionMapDefinition> stages;
                ExpeditionMapProgress progress = table.mapProgress.FirstOrDefault(p => p.stageId == place);
                return Monsters(table, place, Stage(progress, table.mapTable.TryGetValue(place, out stages) && stages != null ? stages.Count : 0));
            };

            // The page leaves out monsters without a picture, so the same ones are left out here to keep to its slots.
            List<GolemDefinition> shown = local(page.infoContext.stageId).Select(n => { GolemDefinition d; return defs.golemDefinitions.TryGetValue(n, out d) ? d : null; })
                .Where(d => { Sprite icon; return d != null && !string.IsNullOrEmpty(d.iconName) && sprites.spriteDictionary.TryGetValue(d.iconName, out icon) && icon != null; }).ToList();
            HashSet<string> caught = Paws.Value ? SpecimenTracker.Caught(manifest, null, defs) : null; // those of the last trip are in the shelter by now
            List<Image> slots = page.infoHandle.encounterListSlot;
            for (int i = 0; slots != null && i < slots.Count; i++)
            {
                if (slots[i] == null) { continue; }
                GolemDefinition d = i < shown.Count ? shown[i] : null;
                bool lacks = on && d != null && Lacks(manifest, defs, d.number);
                Mark(slots[i].rectTransform, lacks);
                bool known = caught != null && d != null && !string.IsNullOrEmpty(d.specimenArticleId), has = known && caught.Contains(d.specimenArticleId);
                Paw(slots[i].rectTransform, known, has);
                Tip(slots[i], on ? d : null, (lacks ? MissingKey : OwnedKey) + (known ? has ? Caught : Free : ""));
            }
            foreach (ExpeditionMapAssetHandle place in page.expeditionMapAssetHandles)
            {
                if (place != null && place.nameplateRoot != null) { Count(place, on ? local(place.mapStageId).Count(n => Lacks(manifest, defs, n)) : 0); }
            }
        }

        private static void Tip(Image slot, GolemDefinition d, string text)
        {
            if (d == null || string.IsNullOrEmpty(d.specimenArticleId)) { ExpeditionYieldTooltipUtility.ClearTooltip(slot); return; }
            TooltipTargetMono tip = slot.GetComponent<TooltipTargetMono>();
            if (tip == null) { tip = slot.gameObject.AddComponent<TooltipTargetMono>(); }
            if (tip.anchorRect == null) { tip.anchorRect = slot.rectTransform; }
            tip.articleContext = null;
            tip.tooltipType = TooltipType.Template;
            tip.tooltipTitle = d.defaultTitleLocalizationKey;
            tip.tooltipDescription = text;
            tip.priceMode = TooltipPriceMode.None;
            tip.tooltipDirty = true;
        }

        private static void Mark(RectTransform slot, bool visible)
        {
            Transform mark = slot.Find(MarkName);
            if (mark == null)
            {
                if (!visible) { return; }
                if (_mark == null) { _mark = Draw(13, 13, 5); }
                mark = Picture(MarkName, slot, _mark, new Vector2(26f, 26f), new Vector2(-22f, -22f));
            }
            mark.gameObject.SetActive(visible);
        }

        // Under the monster's feet, in the middle, so that it is clear whose it is.
        private static void Paw(RectTransform slot, bool visible, bool caught)
        {
            Transform paw = slot.Find(PawName);
            if (paw == null)
            {
                if (!visible) { return; }
                RectTransform r = Picture(PawName, slot, null, new Vector2(27f, 24f), Vector2.zero);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
                r.anchoredPosition = new Vector2(0f, 14f);
                paw = r;
            }
            paw.gameObject.SetActive(visible);
            if (visible) { paw.GetComponent<Image>().sprite = SpecimenTracker.PawSprite(caught); }
        }

        private static void Count(ExpeditionMapAssetHandle place, int missing)
        {
            Transform plate = place.nameplateRoot.Find(PlateName);
            if (plate == null)
            {
                if (missing <= 0 || place.progressNumberText == null) { return; }
                if (_plate == null) { _plate = Draw(19, 13, 4); }
                plate = Picture(PlateName, place.nameplateRoot, _plate, new Vector2(38f, 26f), new Vector2(-16f, 9f));
                GameObject copy = UnityEngine.Object.Instantiate(place.progressNumberText.gameObject, plate);
                copy.name = PlateName;
                var box = (RectTransform)copy.transform;
                box.anchorMin = new Vector2(0.4f, 0f);
                box.anchorMax = new Vector2(0.95f, 1f);
                box.offsetMin = box.offsetMax = Vector2.zero;
                box.localScale = Vector3.one;
                TextMeshProUGUI number = copy.GetComponent<TextMeshProUGUI>();
                number.alignment = TextAlignmentOptions.Center;
                number.enableWordWrapping = false;
                number.overflowMode = TextOverflowModes.Overflow;
                number.raycastTarget = false;
                number.color = Look.Cream;
            }
            plate.gameObject.SetActive(missing > 0);
            if (missing > 0) { plate.GetComponentInChildren<TextMeshProUGUI>(true).text = missing.ToString(); }
        }

        private static RectTransform Picture(string name, RectTransform parent, Sprite sprite, Vector2 size, Vector2 fromTopRight)
        {
            var o = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            o.layer = parent.gameObject.layer;
            var r = (RectTransform)o.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = fromTopRight;
            Image i = o.GetComponent<Image>();
            i.sprite = sprite;
            i.raycastTarget = false;
            return r;
        }

        // A red plate with an exclamation mark.
        internal static PixelArt Art(int w, int h, int at)
        {
            return PixelArt.Plate(w, h, Look.Light, Look.Gold, PixelArt.Rgb(0x8E2B22)).Rect(at, 3, 3, 4, Look.Cream).Rect(at, 9, 3, 1, Look.Cream).Rect(at + 1, 7, 1, 1, Look.Cream);
        }

        private static Sprite Draw(int w, int h, int at)
        {
            const int k = 2;
            var t = new Texture2D(w * k, h * k, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            t.SetPixels32(Art(w, h, at).Enlarged(k));
            t.Apply(false, true);
            Sprite s = Sprite.Create(t, new Rect(0f, 0f, w * k, h * k), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }
    }

    [HarmonyPatch(typeof(ExpeditionControllerSub), "UpdateExpeditionInfo")]
    internal static class ExpeditionPage
    {
        private static bool _failed;

        // The page is filled anew only when it is opened or another place is chosen.
        private static void Prefix(ExpeditionHandle handle, out bool __state) { __state = handle.infoContext.renew; }

        private static void Postfix(ExpeditionHandle handle, bool __state, ExpeditionMapTableCmpt ____expeditionMapTable, GlobalDefinitionContainerCmpt ____globalDefinitionContainer,
            SpriteContainerCmpt ____spriteContainer, ManifestTransferCmpt ____manifestTransferCmpt)
        {
            if (!__state || _failed) { return; }
            try { SpecimenMarks.Show(handle, ____expeditionMapTable, ____globalDefinitionContainer, ____spriteContainer, ____manifestTransferCmpt); }
            catch (Exception e) { _failed = true; Plugin.Log.LogError("Пометки о статуэтках выключены до перезапуска: " + e); }
        }
    }
}
