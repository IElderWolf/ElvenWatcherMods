using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Article;
using BepInEx.Configuration;
using HarmonyLib;
using Michsky.DreamOS;
using Nekoko.CompanionTrait;
using Nekoko.SharedProgress;
using UI.NekokoUI.Lobby;
using UI.NekokoUI.Workshop;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // The library records the best grade ever owned for every kind and tier of equipment. This shows that record on the
    // crafting page, next to what is being forged. It only reads the game's data.
    internal class ForgeTracker
    {
        internal const int Tiers = 20, Grades = 4;
        private const int Columns = 5;
        private const float Tile = 66f, Gap = 6f;
        private static readonly string[] GradeKeys = { "UN16", "UN17", "UN18", "UN19" };
        private static readonly string[] RateKeys = { "普通", "稀有", "史詩", "傳說" };
        private static readonly string[] GradeNames = { "обычное", "редкое", "эпическое", "легендарное" };
        private static readonly Regex Tags = new Regex("<[^>]*>");

        internal static ConfigEntry<bool> Enabled, Folded;
        internal static ConfigEntry<float> PosX, PosY;

        // Filled by the patch each frame the crafting page is drawn.
        internal static int SeenFrame = -10;
        internal static CraftingHandle Handle;
        internal static ManifestTransferCmpt Manifest;
        internal static GlobalDefinitionContainerCmpt Defs;
        internal static LocalizationContainerCmpt Loc;
        internal static SpriteContainerCmpt Sprites;

        internal Rect Window = new Rect(-1f, 0f, Columns * (Tile + Gap) + 34f, 10f);

        private readonly EquipmentCodexHandle _money = new EquipmentCodexHandle();
        private WindowPanelManager _pages;
        private CraftingHandle _pagesOf;
        private string _recipe;
        private int _type;
        private int _hover;
        private bool _visible;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ForgeTracker", "Enabled", true, Lang.T("Показывать трекер мастерства на странице создания снаряжения."));
            Folded = config.Bind("ForgeTracker", "Folded", false, Lang.T("Трекер свёрнут."));
            PosX = config.Bind("ForgeTracker", "X", -1f, Lang.T("Положение окна, меньше 0 = у правого края."));
            PosY = config.Bind("ForgeTracker", "Y", 90f, Lang.T("Положение окна."));
        }

        // Evaluated once per frame, so that Layout and Repaint agree.
        internal bool Visible(int frame)
        {
            _visible = Enabled.Value && frame - SeenFrame <= 1 && Handle != null && Manifest != null && Defs != null && Loc != null && Sprites != null
                && Manifest.equipmentArticleRecord != null && Manifest.equipmentArticleRecord.Count > 0 && OnEquipmentPage();
            return _visible;
        }

        internal bool Shown { get { return _visible; } }

        // The page has two tabs, items and equipment.
        private bool OnEquipmentPage()
        {
            Transform button = Handle.equipmentHandle.craftButtonHandle != null ? Handle.equipmentHandle.craftButtonHandle.transform : null;
            if (button == null || !button.gameObject.activeInHierarchy) { return false; }
            if (_pagesOf != Handle) { _pagesOf = Handle; _pages = Handle.GetComponentInChildren<WindowPanelManager>(true); }
            if (_pages == null || _pages.panels == null || _pages.currentPanelIndex < 0 || _pages.currentPanelIndex >= _pages.panels.Count) { return true; }
            Animator page = _pages.panels[_pages.currentPanelIndex].panelObject;
            bool known = _pages.panels.Any(p => p != null && p.panelObject != null && button.IsChildOf(p.panelObject.transform));
            return !known || (page != null && button.IsChildOf(page.transform));
        }

        // --- record ---

        internal static int Grade(ArticleContext record) { return Mathf.Clamp(SharedProgressApi.GetLibraryEquipmentGrade(record), 0, Grades); }

        internal static int Done(List<ArticleContext> records) { return records.Sum(r => Grade(r)); }

        // A recipe is its own article; the library is kept by the article it produces.
        internal static string OutputOf(string recipe)
        {
            if (string.IsNullOrEmpty(recipe)) { return null; }
            ArticleDefinition def;
            ArticleRecipeDefinition how;
            if (Defs.articleDefDict.TryGetValue(recipe, out def) && !string.IsNullOrEmpty(def.associatedRecipeId)
                && Defs.articleRecipeDefDict.TryGetValue(def.associatedRecipeId, out how) && how.outputArticles != null && how.outputArticles.Count > 0) { return how.outputArticles[0].articleId; }
            return recipe;
        }

        // Share of attempts that would raise the record, by the odds the game rolls with. Negative when nothing is being forged.
        internal static float Chance(Dictionary<int, Dictionary<int, Dictionary<string, float>>> table, int station, int tier, int have, float legendaryBonus)
        {
            Dictionary<int, Dictionary<string, float>> byTier;
            Dictionary<string, float> odds;
            if (table == null || !table.TryGetValue(station, out byTier) || !byTier.TryGetValue(tier, out odds)) { return -1f; }
            float total = CraftingControllerSub.GetEffectiveCraftTotalWeight(odds, legendaryBonus), better = 0f;
            for (int g = have; g < Grades; g++)
            {
                float weight;
                if (odds.TryGetValue(RateKeys[g], out weight)) { better += CraftingControllerSub.GetEffectiveCraftWeight(RateKeys[g], weight, legendaryBonus); }
            }
            return total > 0f ? better / total * 100f : -1f;
        }

        private string Text(string key) { return Tags.Replace(NekokoDialogTool.ReplaceText(Loc.Localize(key)) ?? "", "").Trim().TrimEnd(':', '：').Trim(); }

        private string TypeName(string id)
        {
            ArticleDefinition def;
            string name = Defs.articleDefDict.TryGetValue(id, out def) ? Text(def.showName) : "";
            return name == "" ? id : name;
        }

        private string GradeName(int grade)
        {
            string name = Text(GradeKeys[grade - 1]);
            return name == "" ? Lang.T(GradeNames[grade - 1]) : name;
        }

        private int Money(string id, int grade, int tier) { return grade <= 0 ? 0 : _money.GetEquipmentMoney(id, grade, tier); }

        // --- drawing ---

        internal void Place(float width, float height)
        {
            if (Window.x < 0f) { Window.x = PosX.Value < 0f ? width - Window.width - 12f : PosX.Value; Window.y = PosY.Value; }
            Window.x = Mathf.Clamp(Window.x, 0f, Mathf.Max(0f, width - Window.width));
            Window.y = Mathf.Clamp(Window.y, 0f, Mathf.Max(0f, height - 40f));
        }

        internal void SavePlace()
        {
            if (Window.x < 0f || PosX.Value == Window.x && PosY.Value == Window.y) { return; }
            PosX.Value = Window.x;
            PosY.Value = Window.y;
        }

        internal void Draw(int id)
        {
            CraftingPanelEquipmentContext craft = Handle.equipmentHandle.craftingContext;
            List<string> types = ManifestTransferCmpt.CodexEquipmentTypes;
            if (craft.usingRecipe != _recipe && Event.current.type == EventType.Layout)
            {
                _recipe = craft.usingRecipe;
                int at = types.IndexOf(OutputOf(_recipe) ?? "");
                if (at >= 0) { _type = at; }
            }
            string type = types[_type];
            List<ArticleContext> records;
            if (!Manifest.equipmentArticleRecord.TryGetValue(type, out records)) { records = new List<ArticleContext>(); }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(30f))) { _type = (_type + types.Count - 1) % types.Count; }
            GUILayout.Label(TypeName(type) + ":  " + Done(records) + " / " + Tiers * Grades, Centre, GUILayout.ExpandWidth(true));
            if (GUILayout.Button(">", GUILayout.Width(30f))) { _type = (_type + 1) % types.Count; }
            if (GUILayout.Button(Folded.Value ? "▼" : "▲", GUILayout.Width(30f))) { Folded.Value = !Folded.Value; Window.height = 10f; }
            GUILayout.EndHorizontal();

            bool same = OutputOf(craft.usingRecipe) == type;
            int forging = same && craft.equipmentRate >= 1 && craft.equipmentRate <= Tiers ? craft.equipmentRate : 0;
            if (!Folded.Value)
            {
                ArticleDefinition def;
                Defs.articleDefDict.TryGetValue(type, out def);
                int rows = (Tiers + Columns - 1) / Columns;
                Rect area = GUILayoutUtility.GetRect(Columns * (Tile + Gap), rows * (Tile + Gap + 8f));
                if (Event.current.type == EventType.Repaint)
                {
                    _hover = 0;
                    for (int tier = 1; tier <= Tiers; tier++)
                    {
                        var cell = new Rect(area.x + (tier - 1) % Columns * (Tile + Gap), area.y + (tier - 1) / Columns * (Tile + Gap + 8f), Tile, Tile + 8f);
                        if (cell.Contains(Event.current.mousePosition)) { _hover = tier; }
                        DrawTile(cell, def, tier, GradeAt(records, tier), tier == forging);
                    }
                }
            }
            int about = _hover > 0 && !Folded.Value ? _hover : forging;
            GUILayout.Label(About(type, records, about, craft, about == forging), GUILayout.Height(Folded.Value ? 62f : 78f));
            if (!Folded.Value)
            {
                int all = Manifest.equipmentArticleRecord.Values.Where(r => r != null).Sum(r => Done(r));
                GUILayout.Label(Lang.T("Всего по всем видам: ") + all + " / " + types.Count * Tiers * Grades, Centre);
            }
            GUI.DragWindow();
        }

        private static int GradeAt(List<ArticleContext> records, int tier)
        {
            ArticleContext r = records.Find(x => x != null && x.quality == tier);
            return r == null ? 0 : Grade(r);
        }

        private string About(string type, List<ArticleContext> records, int tier, CraftingPanelEquipmentContext craft, bool forging)
        {
            if (tier <= 0) { return Lang.T("Положите материалы, чтобы увидеть шанс улучшить запись. Наведите мышь на предмет для подробностей."); }
            ArticleDefinition def;
            string name = Defs.articleDefDict.TryGetValue(type, out def) ? Text("EQ" + (def.equipmentUsingImageIndex + tier)) : "";
            int have = GradeAt(records, tier);
            string text = (name == "" ? Lang.T("Ступень ") + tier : name) + ": " + (have == 0 ? Lang.T("ещё не было") : have + "/" + Grades + ", " + GradeName(have));
            text += Lang.T("\nДоход: ") + Money(type, have, tier) + Lang.T(" в день") + (have < Grades ? Lang.T(", дальше ") + Money(type, have + 1, tier) + " (" + GradeName(have + 1) + ")" : "");
            if (!forging) { return text; }
            if (have >= Grades) { return text + Lang.T("\nУже максимум, ковать для записи незачем"); }
            float bonus = CompanionTraitResolverUtility.GetFacilityEffectPercent(Manifest, Defs, CompanionTraitFacilityEffectId.LegendaryCraftBonusPercent);
            float chance = Chance(Handle._craftRateDictionary, craft.level, tier, have, bonus);
            return chance < 0f ? text : text + Lang.T("\nШанс улучшить запись: ") + chance.ToString("0.#") + "%";
        }

        private void DrawTile(Rect cell, ArticleDefinition def, int tier, int grade, bool forging)
        {
            Look.Slot(cell, forging);
            Sprite sprite;
            if (def != null && Sprites.spriteDictionary.TryGetValue(CraftingControllerSub.GetEquipmentSpriteName(grade, def.equipmentUsingImageIndex, tier), out sprite))
            {
                ExtraSkillsWindow.DrawSprite(new Rect(cell.x + 5f, cell.y + 5f, cell.width - 10f, cell.width - 10f), sprite, grade > 0 ? 1f : 0.35f);
            }
            float part = (cell.width - 10f - 3f * 2f) / Grades;
            for (int g = 0; g < Grades; g++)
            {
                ExtraSkillsWindow.Fill(new Rect(cell.x + 5f + g * (part + 2f), cell.yMax - 12f, part, 6f), g < grade ? new Color(0.93f, 0.72f, 0.25f) : new Color(0.27f, 0.23f, 0.19f));
            }
        }

        private GUIStyle Centre { get { return Look.Strong("centre", TextAnchor.MiddleCenter, 13); } }
    }

    [HarmonyPatch(typeof(UpdateCraftingAppearanceSub), "RefreshEquipmentAppearance")]
    internal static class ForgePage
    {
        private static void Postfix(CraftingHandle handle, ManifestTransferCmpt ____manifestTransferCmpt, GlobalDefinitionContainerCmpt ____globalDefinitionContainer,
            LocalizationContainerCmpt ____localizationContainer, SpriteContainerCmpt ____spriteContainer)
        {
            ForgeTracker.Handle = handle;
            ForgeTracker.Manifest = ____manifestTransferCmpt;
            ForgeTracker.Defs = ____globalDefinitionContainer;
            ForgeTracker.Loc = ____localizationContainer;
            ForgeTracker.Sprites = ____spriteContainer;
            ForgeTracker.SeenFrame = Time.frameCount;
        }
    }
}
