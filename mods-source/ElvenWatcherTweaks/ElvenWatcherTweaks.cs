using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Article;
using BattlefieldPanel;
using Choice;
using UI.NekokoUI.Cellar;
using Battlefield.Gatherable;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Nekoko;
using Nekoko.GolemProduction;
using SpellSystem;
using SpellSystem.Node;
using UI.NekokoUI.Inventory;
using UI.NekokoUI.MonsterFarm;
using UnityEngine;

[assembly: AssemblyVersion("1.41.2.0")]

namespace ElvenWatcherTweaks
{
    [BepInPlugin("user.elvenwatcher.tweaks", "Elven Watcher Tweaks", "1.41.2")]
    public class Plugin : BaseUnityPlugin
    {
        private const string ApKey = "Player.Action.DailyActionPoints";
        private const int MaxAp = 999;

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> FreeRespec;
        internal static ConfigEntry<bool> FreezeTimer;
        internal static ConfigEntry<bool> ExpEnabled;
        internal static ConfigEntry<float> ExpMultiplier;
        internal static ConfigEntry<bool> GoldEnabled;
        internal static ConfigEntry<float> GoldMultiplier;
        internal static ConfigEntry<bool> PartnerCapEnabled;
        internal static ConfigEntry<int> PartnerCap;
        internal static ConfigEntry<int> UpkeepReduction;
        internal static ConfigEntry<bool> MarkAnswers;
        internal static ConfigEntry<bool> LootEnabled;
        internal static ConfigEntry<int> LootMultiplier;
        private static ConfigEntry<int> _apValue;
        private static ConfigEntry<KeyCode> _menuKey, _apHotkey, _timerKey, _editorKey;

        private PartnerEditor _editor;
        private readonly ClickShield _menuShield = new ClickShield(), _editorShield = new ClickShield(), _outfitShield = new ClickShield();
        private readonly OutfitLink _outfits = new OutfitLink();
        private bool _outfitsOpen, _skillsOpen, _barFailed;
        private readonly ExtraSkillsWindow _skills = new ExtraSkillsWindow();
        private readonly ClickShield _skillShield = new ClickShield();
        private readonly ForgeTracker _forge = new ForgeTracker();
        private readonly ClickShield _forgeShield = new ClickShield();
        private bool _forgeFailed;
        private Rect _outfitWindow = new Rect(480, 40, 596, 10);

        private GlobalParameterCmpt _params;
        private bool _open;
        private Rect _window = new Rect(40, 40, 430, 10);
        private string _apText;
        private string _capText;
        private string _toast;
        private float _toastUntil;

        private void Awake()
        {
            Log = Logger;
            Lang.Bind(Config);
            FreeRespec = Config.Bind("Respec", "FreeRespec", false, Lang.T("Бесплатный сброс характеристик (без AP) и талантов (без золота), без дневного лимита, на любой сложности."));
            FreezeTimer = Config.Bind("Expedition", "FreezeTimer", false, Lang.T("Останавливать таймер экспедиции."));
            ExpEnabled = Config.Bind("Experience", "Enabled", true, Lang.T("Включить множитель опыта."));
            ExpMultiplier = Config.Bind("Experience", "Multiplier", 1f, new ConfigDescription(Lang.T("Множитель опыта: 2 = 200%."), new AcceptableValueRange<float>(0f, 100f)));
            PartnerCapEnabled = Config.Bind("Partners", "CustomLimit", false, Lang.T("Использовать свой лимит партнёров вместо лимита фермы."));
            PartnerCap = Config.Bind("Partners", "Limit", 100, new ConfigDescription(Lang.T("Сколько партнёров можно держать (в игре 10-50, зависит от уровня фермы)."), new AcceptableValueRange<int>(1, 500)));
            UpkeepReduction = Config.Bind("Partners", "UpkeepReductionPercent", 0, new ConfigDescription(Lang.T("На сколько процентов снизить ежедневное содержание партнёров: 0 = как в игре, 100 = бесплатно."), new AcceptableValueRange<int>(0, 100)));
            PartnerCapEnabled.SettingChanged += (o, e) => PartnerLimit.Apply();
            PartnerCap.SettingChanged += (o, e) => PartnerLimit.Apply();
            MarkAnswers = Config.Bind("Quiz", "MarkAnswers", true, Lang.T("Помечать правильные ответы в викторине Королевы."));
            GoldEnabled = Config.Bind("Gold", "Enabled", true, Lang.T("Включить множитель золота за убитых врагов."));
            GoldMultiplier = Config.Bind("Gold", "Multiplier", 1f, new ConfigDescription(Lang.T("Множитель золота за убитых врагов: 2 = вдвое больше."), new AcceptableValueRange<float>(1f, 10f)));
            LootEnabled = Config.Bind("Resources", "Enabled", true, Lang.T("Включить множитель подбираемых ресурсов."));
            LootMultiplier = Config.Bind("Resources", "Multiplier", 1, new ConfigDescription(Lang.T("Множитель подбираемых ресурсов: 2 = вдвое больше."), new AcceptableValueRange<int>(1, 10)));
            _apValue = Config.Bind("AP", "Value", 5, new ConfigDescription(Lang.T("Сколько AP выставлять."), new AcceptableValueRange<int>(0, MaxAp)));
            _menuKey = Config.Bind("Hotkeys", "Menu", KeyCode.F8, Lang.T("Открыть или закрыть меню мода."));
            _apHotkey = Config.Bind("Hotkeys", "SetAP", KeyCode.F7, Lang.T("Выставить AP равным значению AP.Value."));
            _timerKey = Config.Bind("Hotkeys", "ToggleTimer", KeyCode.F6, Lang.T("Включить или выключить остановку таймера."));
            _editorKey = Config.Bind("Hotkeys", "PartnerEditor", KeyCode.F9, Lang.T("Открыть или закрыть редактор партнёров."));
            Companions.Key = Config.Bind("Hotkeys", "PassiveCompanions", KeyCode.LeftAlt, Lang.T("Компаньоны: пассивный режим или бой."));
            Companions.Distance = Config.Bind("Partners", "FightDistance", 1f, new ConfigDescription(Lang.T("Во сколько раз дальше от героини компаньоны могут уходить в бою. 1 = как в игре."), new AcceptableValueRange<float>(1f, 5f)));
            Look.Bind(Config);
            ExtraSkills.Bind(Config);
            ExtraBar.Bind(Config);
            ForgeTracker.Bind(Config);
            SpecimenMarks.Bind(Config);
            SpecimenTracker.Bind(Config);
            NewSkills.Bind(Config);
            ArcherRework.Bind(Config);
            PassiveTaunt.Bind(Config);
            Reach.Bind(Config);
            LevelPoints.Bind(Config);
            Taming.Bind(Config);
            Traits.Bind(Config);
            SpecimenLuck.Bind(Config);
            Workbenches.Bind(Config);
            Spawns.Bind(Config);
            Calm.Bind(Config);
            Updates.Bind(Config);
            Points.Bind(Config);
            _painter = gameObject.AddComponent<Painter>();
            _painter.Draw = () => { long since = Measure.Now; DrawGui(); Measure.Mine(since); };
            _painter.enabled = false;
            _editor = new PartnerEditor(Toast);
            _apText = _apValue.Value.ToString();
            _capText = PartnerCap.Value.ToString();
            PartnerLimit.Apply();

            var harmony = new Harmony("user.elvenwatcher.tweaks");
            int failed = 0;
            foreach (Type t in PatchTypes)
            {
                try { harmony.CreateClassProcessor(t).Patch(); }
                catch (Exception e) { failed++; Log.LogError("Патч " + t.Name + " не применился: " + e); }
            }
            Log.LogInfo("Готово. Патчей применено: " + (PatchTypes.Length - failed) + "/" + PatchTypes.Length);
        }

        internal static readonly Type[] PatchTypes =
        {
            typeof(StatFreeUsed), typeof(StatFreeUsedUi), typeof(StatFreeCounter), typeof(TalentCost),
            typeof(ExpeditionTimer), typeof(BattleExp), typeof(TrainingExp), typeof(GiftExp),
            typeof(LootAmount), typeof(LootPopups), typeof(QuizKeys), typeof(QuizMark),
            typeof(UpkeepPreview), typeof(UpkeepCharge), typeof(PassiveCompanions), typeof(CompanionDistance),
            typeof(ExtraSkillBinding), typeof(ExtraSkillButton), typeof(ExtraSkillOldPaths),
            typeof(ForgePage), typeof(NewSkillDefinitions), typeof(NewSkillProgress), typeof(NewSkillNodes), typeof(NewSkillTexts),
            typeof(PassiveTauntBinding), typeof(EnglishKeyNames), typeof(ExpeditionPage), typeof(ExpeditionCorner), typeof(KillGold),
            typeof(LongArrows), typeof(PointsRecount), typeof(PointsOnLevelUp), typeof(PointsShown), typeof(FocusGain), typeof(FocusFull),
            typeof(FrostHit), typeof(FrostCrit), typeof(PassiveBinding), typeof(WoundHit), typeof(WoundCrit), typeof(WoundTick), typeof(ExtraBarTick),
            typeof(ExtraSlotsAdd), typeof(ExtraSlotsSave), typeof(ExtraSlotsClear), typeof(ExtraSlotsLoad),
            typeof(TamingCooldown), typeof(TamingCancelled), typeof(TamingFinished), typeof(SpecimenRoll), typeof(FlurryArrowLook), typeof(TitleMenu), typeof(BonusPointsOnLoad), typeof(TalentPointEarned), typeof(SkillPointsByLevel), typeof(SkillPageFound), typeof(SkillPointsShown),
            typeof(WorkbenchLevels), typeof(SpawnField), typeof(SpawnOrder),
            typeof(MoreHit), typeof(MoreCrit), typeof(RainAim), typeof(MeteorAim), typeof(LeapAim), typeof(LongChoice), typeof(LevelPrices), typeof(TamedTraits), typeof(TraitCount)
        };

        internal static float ExpFactor { get { return ExpEnabled.Value ? ExpMultiplier.Value : 1f; } }

        internal static float GoldFactor { get { return GoldEnabled.Value ? GoldMultiplier.Value : 1f; } }

        internal static int LootFactor { get { return LootEnabled.Value ? LootMultiplier.Value : 1; } }

        private Painter _painter;
        private bool _neighbours;

        private void Update()
        {
            if (!_neighbours) { _neighbours = true; Lang.Neighbours(); }
            long since = Measure.Now;
            Calm.Tick();
            Measure.Since(Lang.T("[моды на наряды]"), since);
            SkillLook.Tick();
            SkillPages.Tick();
            if (BonusPointsOnLoad.Note != null) { Toast(BonusPointsOnLoad.Note); BonusPointsOnLoad.Note = null; }
            IInputSystem input = UnityInput.Current;
            if (input.GetKeyDown(_menuKey.Value)) { _open = !_open; }
            if (input.GetKeyDown(_editorKey.Value)) { _editor.Open = !_editor.Open; }
            float scale = UiScale;
            if (_open) { _menuShield.Show(_window, scale); } else { _menuShield.Hide(); }
            if (_open && _outfitsOpen) { _outfitShield.Show(_outfitWindow, scale); } else { _outfitShield.Hide(); }
            if (_open && _skillsOpen) { _skillShield.Show(_skills.Window, scale); } else { _skillShield.Hide(); }
            if (_editor.Open) { _editorShield.Show(_editor.Window, scale); } else { _editorShield.Hide(); }
            bool forge = false;
            try { forge = !_forgeFailed && _forge.Visible(Time.frameCount); }
            catch (Exception e) { ForgeFailed(e); }
            if (forge) { _forgeShield.Show(_forge.Window, scale); } else { _forgeShield.Hide(); }
            if (input.GetMouseButtonUp(0)) { _forge.SavePlace(); }
            if (Companions.Tapped()) { SetPassive(!Companions.Passive); }
            if (input.GetKeyDown(_apHotkey.Value)) { SetAp(_apValue.Value); }
            if (input.GetKeyDown(_timerKey.Value))
            {
                FreezeTimer.Value = !FreezeTimer.Value;
                Toast(FreezeTimer.Value ? Lang.T("Таймер экспедиции остановлен") : Lang.T("Таймер экспедиции идёт"));
            }
            bool seen = Seen;
            if (_painter.enabled != seen) { _painter.enabled = seen; }
            Measure.Mine(since);
        }

        private void SetPassive(bool passive)
        {
            Companions.Set(passive);
            Toast(passive ? Lang.T("Компаньоны: пассивный режим") : Lang.T("Компаньоны: в бой"));
        }

        private GlobalParameterCmpt Params
        {
            get
            {
                if (_params == null) { _params = FindObjectOfType<GlobalParameterCmpt>(true); }
                return _params;
            }
        }

        private void SetAp(int value)
        {
            GlobalParameterCmpt p = Params;
            if (p == null) { Toast(Lang.T("Сначала загрузите сохранение")); return; }
            int old = p.GetInt(ApKey);
            p.SetInt(ApKey, Mathf.Clamp(value, 0, MaxAp));
            Toast("AP: " + old + " → " + p.GetInt(ApKey));
        }

        private void Toast(string text)
        {
            _toast = text;
            _toastUntil = Time.unscaledTime + 2.5f;
            Log.LogInfo(text);
        }

        private static float UiScale { get { return Look.Scale(Screen.height); } }

        // For the other mods of this set, so that their messages look the same.
        public static GUISkin GameSkin(GUISkin current) { return Look.Use(current); }

        public static float GameScale() { return UiScale; }

        private static bool PassiveNow { get { return Companions.Passive && Companions.Battle != null && Companions.Battle.isOpen; } }

        // Whether there is anything to draw. The old strip of skills is drawn here only when the one in the game's own panel failed.
        private bool Seen
        {
            get
            {
                return _open || _editor.Open || ForgeShown || Updates.Shown || Time.unscaledTime < _toastUntil || PassiveNow
                    || (ExtraBar.Failed && !_barFailed && ExtraSkills.Enabled.Value && Companions.Battle != null && Companions.Battle.isOpen);
            }
        }

        private void DrawGui()
        {
            bool toast = Time.unscaledTime < _toastUntil;
            bool passive = PassiveNow;
            float s = UiScale;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUISkin plain = GUI.skin;
            GUI.skin = Look.Use(plain);
            if (passive && !toast) { GUI.Box(new Rect(Screen.width / s / 2f - 160f, 24f, 320f, 28f), Lang.T("Компаньоны не сражаются [") + Companions.Key.Value + "]"); }
            if (Event.current.type == EventType.Repaint && !_barFailed && ExtraBar.Failed)
            {
                try { _skills.DrawBar(Screen.width / s, Screen.height / s - 20f, _open && _skillsOpen); }
                catch (Exception e) { _barFailed = true; Log.LogError("Панель дополнительных навыков отключена: " + e); }
            }
            if (Updates.Shown) { Updates.Draw(s); }
            if (toast) { GUI.Box(new Rect(Screen.width / s / 2f - 170f, 24f, 340f, 28f), _toast); }
            if (_tab != _nextTab && Event.current.type == EventType.Layout) { _tab = _nextTab; _window.height = 10f; } // not in the middle of an event
            if (_open) { _window = GUILayout.Window(0x45575457, _window, DrawWindow, "Elven Watcher Tweaks"); }
            if (_open && _outfitsOpen)
            {
                _outfitWindow = Beside(_outfitWindow, s);
                _outfitWindow = GUILayout.Window(0x4557504F, _outfitWindow, DrawOutfits, Lang.T("Наряды героини"));
            }
            if (_open && _skillsOpen)
            {
                _skills.Window = Beside(_skills.Window, s);
                _skills.Window = GUILayout.Window(0x45574553, _skills.Window, DrawSkills, Lang.T("Дополнительные навыки"));
            }
            if (ForgeShown)
            {
                _forge.Place(Screen.width / s, Screen.height / s);
                _forge.Window = GUILayout.Window(0x45574647, _forge.Window, DrawForge, Lang.T("Мастерство ковки"));
            }
            if (_editor.Open) { _editor.Window = GUILayout.Window(0x45575045, _editor.Window, _editor.Draw, Lang.T("Редактор партнёров")); }
            GUI.skin = plain;
            GUI.matrix = old;
        }

        // Next to the menu, on the side that has room.
        private Rect Beside(Rect w, float scale)
        {
            float right = _window.xMax + 8f;
            w.x = right + w.width <= Screen.width / scale ? right : Mathf.Max(0f, _window.x - 8f - w.width);
            w.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, Screen.height / scale - w.height));
            return w;
        }

        private bool ForgeShown { get { return !_forgeFailed && _forge.Shown; } }

        private void ForgeFailed(Exception e)
        {
            _forgeFailed = true;
            Log.LogError("Трекер ковки отключён: " + e);
        }

        private void DrawForge(int id)
        {
            try { _forge.Draw(id); }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { ForgeFailed(e); }
        }

        private void DrawSkills(int id)
        {
            try { _skills.Draw(id); }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { _skillsOpen = false; Log.LogError("Окно навыков закрыто: " + e); }
        }

        private void DrawOutfits(int id)
        {
            try { _outfits.Draw(); }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { _outfitsOpen = false; Log.LogError("Окно нарядов закрыто: " + e); }
        }

        private static readonly string[] Tabs = { "Добыча", "Героиня", "Отряд", "Экран" };
        private int _tab, _nextTab;

        // a setting of Scene Outfits, when that mod is there
        private static ConfigEntry<bool> SceneDress()
        {
            BepInEx.PluginInfo info;
            ConfigEntry<bool> entry;
            return BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("user.elvenwatcher.sceneoutfits", out info) && info.Instance != null
                && info.Instance.Config.TryGetEntry("General", "OutfitsInScenes", out entry) ? entry : null;
        }

        private void DrawWindow(int id)
        {
            GUI.changed = false;
            _nextTab = GUILayout.Toolbar(_nextTab, Lang.T(Tabs));
            GUILayout.Space(4f);
            if (_tab == 0)
            {
                FreeRespec.Value = GUILayout.Toggle(FreeRespec.Value, Lang.T(" Бесплатный респек (характеристики и таланты)"));
                FreezeTimer.Value = GUILayout.Toggle(FreezeTimer.Value, Lang.T(" Остановить таймер экспедиции [") + _timerKey.Value + "]");
                float crowd = Spawns.Times.Value;
                GUILayout.Label(Lang.T("Монстры в экспедиции: x") + crowd.ToString("0.#") + (crowd == 1f ? Lang.T(" (как в игре)") : ""));
                crowd = Mathf.Round(GUILayout.HorizontalSlider(crowd, 0.5f, 5f) * 2f) / 2f;
                if (crowd != Spawns.Times.Value) { Spawns.Times.Value = crowd; }
                ExpEnabled.Value = GUILayout.Toggle(ExpEnabled.Value, Lang.T(" Множитель опыта: ") + Mathf.RoundToInt(ExpMultiplier.Value * 100f) + "%");
                float m = Mathf.Round(GUILayout.HorizontalSlider(Mathf.Min(ExpMultiplier.Value, 10f), 1f, 10f) * 2f) / 2f;
                if (GUI.changed && Mathf.Abs(m - Mathf.Min(ExpMultiplier.Value, 10f)) > 0.01f) { ExpMultiplier.Value = m; }

                GoldEnabled.Value = GUILayout.Toggle(GoldEnabled.Value, Lang.T(" Золото с врагов: x") + GoldMultiplier.Value.ToString("0.#"));
                float gold = Mathf.Round(GUILayout.HorizontalSlider(GoldMultiplier.Value, 1f, 10f) * 2f) / 2f;
                if (gold != GoldMultiplier.Value) { GoldMultiplier.Value = gold; }

                LootEnabled.Value = GUILayout.Toggle(LootEnabled.Value, Lang.T(" Подбираемые ресурсы: x") + LootMultiplier.Value);
                int loot = Mathf.RoundToInt(GUILayout.HorizontalSlider(LootMultiplier.Value, 1f, 10f));
                if (loot != LootMultiplier.Value) { LootMultiplier.Value = loot; }
                int luck = SpecimenLuck.Times.Value;
                GUILayout.Label(Lang.T("Шанс статуэток: x") + luck + (luck <= 1 ? Lang.T(" (как в игре)") : Lang.T(", с обычного врага около ") + (luck * 0.515f).ToString("0.#") + "%"));
                luck = Mathf.RoundToInt(GUILayout.HorizontalSlider(luck, 1f, 20f));
                if (luck != SpecimenLuck.Times.Value) { SpecimenLuck.Times.Value = luck; }
                Workbenches.Enabled.Value = GUILayout.Toggle(Workbenches.Enabled.Value, Lang.T(" Обработка материалов: мастерство до 30 уровня"));
                GlobalParameterCmpt p = Params;
                GUILayout.Label(Lang.T("AP сейчас: ") + (p != null ? p.GetInt(ApKey).ToString() : Lang.T("нет данных")));
                GUILayout.BeginHorizontal();
                _apText = GUILayout.TextField(_apText, 3, GUILayout.Width(70));
                if (GUILayout.Button(Lang.T("Задать AP [") + _apHotkey.Value + "]"))
                {
                    int v;
                    if (int.TryParse(_apText, out v) && v >= 0) { _apValue.Value = v; SetAp(v); }
                    else { Toast(Lang.T("Введите число от 0 до ") + MaxAp); }
                }
                GUILayout.EndHorizontal();
            }
            else if (_tab == 1)
            {
                if (_outfits.Found && GUILayout.Button((_outfitsOpen ? "< " : "") + Lang.T("Наряды героини: ") + Lang.Line(_outfits.Current()) + (_outfitsOpen ? "" : " >"), GUILayout.Height(30))) { _outfitsOpen = !_outfitsOpen; _skillsOpen = false; }
                Points.Draw(Params, Toast);
                if (ExtraSlots.Ready)
                {
                    GUILayout.Label(Lang.T("Навыки на кнопки 1-5 ставятся на странице навыков игры"));
                    ExtraBar.Small.Value = GUILayout.Toggle(ExtraBar.Small.Value, Lang.T(" Полоска 1-5 на карте поменьше"));
                }
                else {if (GUILayout.Button((_skillsOpen ? "< " : "") + Lang.T("Доп. навыки на кнопках 1-5") + (_skillsOpen ? "" : " >"), GUILayout.Height(30))) { _skillsOpen = !_skillsOpen; _outfitsOpen = false; } }
                NewSkills.Enabled.Value = GUILayout.Toggle(NewSkills.Enabled.Value, Lang.T(" Новые навыки всех классов") + (NewSkills.Enabled.Value != NewSkills.Ready ? Lang.T(" (нужен перезапуск)") : ""));
                ArcherRework.Enabled.Value = GUILayout.Toggle(ArcherRework.Enabled.Value, Lang.T(" Усиленные навыки лучника") + (ArcherRework.Enabled.Value != ArcherRework.Ready ? Lang.T(" (нужен перезапуск)") : ""));
                PassiveTaunt.Enabled.Value = GUILayout.Toggle(PassiveTaunt.Enabled.Value, Lang.T(" Пассивный таунт воина") + (PassiveTaunt.Enabled.Value != PassiveTaunt.Ready ? Lang.T(" (нужен перезапуск)") : ""));
                Reach.LongStep.Value = GUILayout.Toggle(Reach.LongStep.Value, Lang.T(" Spirit Step+: 10 сек невидимость и усиление"));
                Reach.LongRevenge.Value = GUILayout.Toggle(Reach.LongRevenge.Value, Lang.T(" Revenge Arrow: действует 30 сек"));
                GUILayout.Label(Lang.T("Дальность стрел: x") + Reach.Arrows.Value.ToString("0.##") + (Reach.Arrows.Value <= 1f ? Lang.T(" (как в игре)") : ""));
                float arrows = Mathf.Round(GUILayout.HorizontalSlider(Reach.Arrows.Value, 1f, 3f) * 4f) / 4f;
                if (arrows != Reach.Arrows.Value) { Reach.Arrows.Value = arrows; }
                GUILayout.Label(Lang.T("Дальность меча: +") + Mathf.RoundToInt(Reach.Sword.Value * 100f - 100f) + "%");
                float sword = Mathf.Round(GUILayout.HorizontalSlider(Reach.Sword.Value, 1f, 2f) * 20f) / 20f;
                if (Mathf.Abs(sword - Reach.Sword.Value) > 0.001f) { Reach.Sword.Value = sword; }
                if (Reach.Pending) { GUILayout.Label(Lang.T("Дальность и время навыков изменятся после перезапуска")); }
            }
            else if (_tab == 2)
            {
                bool calm = GUILayout.Toggle(Companions.Passive, Lang.T(" Компаньоны не сражаются [") + Companions.Key.Value + "]");
                if (calm != Companions.Passive) { SetPassive(calm); }
                GUILayout.Label(Lang.T("Компаньоны отходят в бою: x") + Companions.Distance.Value.ToString("0.#") + (Companions.Distance.Value <= 1f ? Lang.T(" (как в игре)") : ""));
                float far = Mathf.Round(GUILayout.HorizontalSlider(Companions.Distance.Value, 1f, 5f) * 2f) / 2f;
                if (far != Companions.Distance.Value) { Companions.Distance.Value = far; }
                int tame = Taming.Cut.Value;
                GUILayout.Label(Lang.T("Перезарядка приручения: ") + (tame >= 100 ? Lang.T("нет") : Taming.Shorter(25f).ToString("0.#") + Lang.T(" сек")) + (tame <= 0 ? Lang.T(" (как в игре)") : " (-" + tame + "%)"));
                tame = Mathf.RoundToInt(GUILayout.HorizontalSlider(tame, 0f, 100f) / 10f) * 10;
                if (tame != Taming.Cut.Value) { Taming.Cut.Value = tame; }
                int traits = Traits.Caught.Value;
                GUILayout.Label(traits == 0 ? Lang.T("Особенности пойманных: как в игре") : Lang.T("Особенности пойманных: не меньше ") + traits + Lang.T(" на каждый ранг"));
                traits = Mathf.RoundToInt(GUILayout.HorizontalSlider(traits, 0f, Traits.Most));
                if (traits != Traits.Caught.Value) { Traits.Caught.Value = traits; }
                PartnerCapEnabled.Value = GUILayout.Toggle(PartnerCapEnabled.Value, Lang.T(" Свой лимит партнёров: ") + PartnerCap.Value);
                GUILayout.BeginHorizontal();
                _capText = GUILayout.TextField(_capText, 3, GUILayout.Width(70));
                if (GUILayout.Button(Lang.T("Задать лимит партнёров")))
                {
                    int cap;
                    if (int.TryParse(_capText, out cap) && cap >= 1 && cap <= 500)
                    {
                        PartnerCap.Value = cap;
                        PartnerCapEnabled.Value = true;
                        Toast(Lang.T("Лимит партнёров: ") + cap);
                    }
                    else { Toast(Lang.T("Введите число от 1 до 500")); }
                }
                GUILayout.EndHorizontal();
                GUILayout.Label(Lang.T("Содержание партнёров: -") + UpkeepReduction.Value + "%");
                int cut = Mathf.RoundToInt(GUILayout.HorizontalSlider(UpkeepReduction.Value, 0f, 100f));
                if (cut != UpkeepReduction.Value) { UpkeepReduction.Value = cut; }
                if (GUILayout.Button(Lang.T("Редактор партнёров [") + _editorKey.Value + "]")) { _editor.Open = true; _open = false; }
            }
            else
            {
                MarkAnswers.Value = GUILayout.Toggle(MarkAnswers.Value, Lang.T(" Помечать верные ответы в викторине"));
                ForgeTracker.Enabled.Value = GUILayout.Toggle(ForgeTracker.Enabled.Value, Lang.T(" Трекер мастерства ковки в мастерской"));
                SpecimenMarks.Enabled.Value = GUILayout.Toggle(SpecimenMarks.Enabled.Value, Lang.T(" Недостающие статуэтки на выборе экспедиции"));
                SpecimenMarks.Paws.Value = GUILayout.Toggle(SpecimenMarks.Paws.Value, Lang.T(" Лапки пойманных на карте экспедиций"));
                SpecimenTracker.Enabled.Value = GUILayout.Toggle(SpecimenTracker.Enabled.Value, Lang.T(" Список статуэток во время экспедиции"));
                if (SpecimenTracker.Enabled.Value) { SpecimenTracker.Paws.Value = GUILayout.Toggle(SpecimenTracker.Paws.Value, Lang.T(" В списке: лапка - кто пойман, кто нет")); }
                ConfigEntry<bool> scenes = SceneDress();
                if (scenes != null) { scenes.Value = GUILayout.Toggle(scenes.Value, Lang.T(" Наряд в сценах и галерее CG")); }
                Look.Enabled.Value = GUILayout.Toggle(Look.Enabled.Value, Lang.T(" Оформление окон в стиле игры"));
                Updates.Enabled.Value = GUILayout.Toggle(Updates.Enabled.Value, Lang.T(" Сообщать об обновлениях модов в главном меню"));
                if (GUILayout.Button(Lang.T("Проверить обновления (сейчас ") + Updates.Installed + ")")) { Updates.Check(true); }
                if (!Measure.Running && GUILayout.Button(Lang.T("Замерить нагрузку (30 секунд)"))) { _open = false; StartCoroutine(Measure.Run(Toast)); }
            }
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Lang.T("Закрыть [") + _menuKey.Value + "]")) { _open = false; }
            if (GUILayout.Button(Lang.English ? Lang.Ru : Lang.En, GUILayout.Width(90))) { Lang.English = !Lang.English; _window.height = 10f; }
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }
    }

    // Optional partner mod: its picker is shown in this menu when it is installed.
    internal class OutfitLink
    {
        private bool _searched;
        private Action _draw;
        private Func<string> _current;

        internal bool Found
        {
            get
            {
                if (!_searched)
                {
                    _searched = true;
                    BepInEx.PluginInfo info;
                    if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("user.elvenwatcher.heroineoutfits", out info) && info.Instance != null) { Bind(info.Instance.GetType()); }
                }
                return _draw != null && _current != null;
            }
        }

        internal void Bind(Type plugin)
        {
            MethodInfo draw = plugin.GetMethod("DrawPicker", Type.EmptyTypes), current = plugin.GetMethod("Current", Type.EmptyTypes);
            if (draw == null || current == null) { return; }
            _draw = (Action)Delegate.CreateDelegate(typeof(Action), draw);
            _current = (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), current);
        }

        internal void Draw() { _draw(); }

        internal string Current() { return _current(); }
    }

    // --- Respec: stats (1 free per day, then 2 AP) and talents (200 gold per point) ---

    [HarmonyPatch(typeof(InventoryControllerSub), "GetFreeUsedToday")]
    internal static class StatFreeUsed
    {
        private static void Postfix(ref int __result) { if (Plugin.FreeRespec.Value) { __result = 0; } }
    }

    [HarmonyPatch(typeof(UpdateCanvasArticleAppearanceSub), "GetFreeUsedToday")]
    internal static class StatFreeUsedUi
    {
        private static void Postfix(ref int __result) { if (Plugin.FreeRespec.Value) { __result = 0; } }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "IncFreeUsedToday")]
    internal static class StatFreeCounter
    {
        private static bool Prefix() { return !Plugin.FreeRespec.Value; }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "GetTalentResetMoneyCost")]
    internal static class TalentCost
    {
        private static void Postfix(ref int __result) { if (Plugin.FreeRespec.Value) { __result = 0; } }
    }

    // --- Expedition timer ---
    // Time is given back the way the game's own time scrolls do it (battleEndsAtSec + scrollAddedSec),
    // so events tied to elapsed time, such as the map boss, still fire.

    [HarmonyPatch(typeof(ExpeditionMapProgressHandleCmpt), "UpdateCountdown")]
    internal static class ExpeditionTimer
    {
        private static ExpeditionMapProgressHandleCmpt _last;
        private static float _lastNow;
        private static int _lastFrame = -10;

        private static void Prefix(ExpeditionMapProgressHandleCmpt __instance, float nowSec)
        {
            Tick(__instance, nowSec, Time.frameCount);
        }

        internal static void Tick(ExpeditionMapProgressHandleCmpt p, float nowSec, int frame)
        {
            // Gaps (dungeon, pause) are already compensated by the game, so only consecutive frames count.
            float d = (ReferenceEquals(_last, p) && frame - _lastFrame == 1) ? nowSec - _lastNow : 0f;
            _last = p;
            _lastNow = nowSec;
            _lastFrame = frame;
            if (!Plugin.FreezeTimer.Value || !(d > 0f)) { return; }

            if (!p.isOvertime)
            {
                p.battleEndsAtSec += d;
                p.scrollAddedSec += d;
                return;
            }
            // Overtime: hold the clock and the enemy buffs, but leave nextSpawnAllowedAtSec alone or spawns would stop.
            p.overtimeStartedAtSec += d;
            if (p.nextOvertimeConcurrentRampAtSec > 0f) { p.nextOvertimeConcurrentRampAtSec += d; }
            if (p.nextOvertimeMonsterCountRampAtSec > 0f) { p.nextOvertimeMonsterCountRampAtSec += d; }
            if (p.nextOvertimeStatTickAtSec > 0f) { p.nextOvertimeStatTickAtSec += d; }
            if (p.nextOvertimeSpeedTickAtSec > 0f) { p.nextOvertimeSpeedTickAtSec += d; }
        }
    }

    // --- Experience ---

    // Used by both the real settlement and the settlement screen.
    [HarmonyPatch(typeof(BarracksExpBonusUtility), "GetExpScale", new[] { typeof(float), typeof(float) })]
    internal static class BattleExp
    {
        private static void Postfix(ref float __result) { __result *= Plugin.ExpFactor; }
    }

    [HarmonyPatch(typeof(PartnerTrainingFormula), "RollInteractionExp")]
    internal static class TrainingExp
    {
        private static void Postfix(ref float __result) { __result *= Plugin.ExpFactor; }
    }

    [HarmonyPatch(typeof(ApplyPartnerGiftRewardNode), "ApplyGiftExperience")]
    internal static class GiftExp
    {
        private static void Prefix(ref int amount) { amount = Mathf.RoundToInt(amount * Plugin.ExpFactor); }
    }

    // --- Gold ---
    // The game's own difficulty factor for the gold of a killed monster, used in this one place. All counters, the settlement
    // and the daily income follow from it, so nothing else has to be changed. Chests and sales are not affected.

    [HarmonyPatch(typeof(DifficultyApi), "GetKillGoldMultiplier")]
    internal static class KillGold
    {
        private static void Postfix(ref float __result) { __result *= Plugin.GoldFactor; }
    }

    // --- Resources ---
    // Every item found in battle or on an expedition goes through GiveBattleLoot: gathering, monster drops, chests.
    // Gold, souls and specimens use other methods. Unique items (equipment) are left at one copy.

    [HarmonyPatch(typeof(SpellUtility), "GiveBattleLoot")]
    internal static class LootAmount
    {
        internal static readonly HashSet<string> Boosted = new HashSet<string>();

        private static void Prefix(SpellSensorRunData nodeData, string articleName, ref int amount)
        {
            int factor = Plugin.LootFactor;
            if (factor <= 1 || amount <= 0 || articleName == null) { return; }
            ArticleDefinition def;
            if (!nodeData._globalDefinitionContainer.articleDefDict.TryGetValue(articleName, out def) || def == null) { return; }
            if ((def.articleFlags & (ArticleFlag.Unique | ArticleFlag.Currency)) != 0) { return; }
            amount *= factor;
            if (def.spriteName != null) { Boosted.Add(def.spriteName); }
        }
    }

    // Keeps the "+N" pop-ups in step with what was really added.
    [HarmonyPatch]
    internal static class LootPopups
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(CheckGatherableDropNode), "Run");
            yield return AccessTools.DeclaredMethod(typeof(DispatchRemainingGatherableDropsNode), "Run");
            yield return AccessTools.DeclaredMethod(typeof(DispatchMaterialChestRewardNode), "Run");
            yield return AccessTools.DeclaredMethod(typeof(DispatchCargoDungeonChestRewardNode), "Run");
            yield return AccessTools.DeclaredMethod(typeof(DropArticleOnDeathNode), "Run");
        }

        private static List<ArticlePopOutRequest> Requests(SpellSensorRunData data)
        {
            var c = data._battlefieldPanelHandleCollector;
            if (c == null || c.T1List.Count == 0 || c.T1List[0].articlePopOutPanelHandle == null) { return null; }
            return c.T1List[0].articlePopOutPanelHandle.requests;
        }

        private static void Prefix(SpellSensorRunData data, out int __state)
        {
            LootAmount.Boosted.Clear();
            List<ArticlePopOutRequest> list = Requests(data);
            __state = list != null ? list.Count : 0;
        }

        private static void Postfix(SpellSensorRunData data, int __state)
        {
            if (LootAmount.Boosted.Count == 0) { return; }
            Scale(Requests(data), __state, Plugin.LootFactor);
            LootAmount.Boosted.Clear();
        }

        internal static void Scale(List<ArticlePopOutRequest> list, int from, int factor)
        {
            if (list == null) { return; }
            for (int i = from; i < list.Count; i++)
            {
                if (list[i].spriteName != null && LootAmount.Boosted.Contains(list[i].spriteName)) { list[i].amount *= factor; }
            }
        }
    }

    // --- Queen's quiz ---

    // The game marks the right option when it reads the question table; remember those text keys.
    [HarmonyPatch(typeof(CellarQuestionBankParser), "Parse")]
    internal static class QuizKeys
    {
        internal static readonly HashSet<string> Correct = new HashSet<string>();

        private static void Postfix(List<CellarQuestionData> __result)
        {
            if (__result == null) { return; }
            foreach (CellarQuestionData q in __result)
            {
                foreach (CellarQuestionOptionData o in q.options)
                {
                    if (o.isCorrect) { Correct.Add(o.localizationKey); }
                }
            }
        }
    }

    // The game rewrites button text and colour every frame, so the mark disappears by itself on other choices.
    [HarmonyPatch(typeof(UpdateButtonTextSub), "UpdateButtonText")]
    internal static class QuizMark
    {
        private static readonly Color Green = new Color(0.45f, 1f, 0.35f);

        internal static bool IsCorrect(ChoiceButtonContext c)
        {
            return c != null && c.useLocalizationKey && c.buttonText != null && QuizKeys.Correct.Contains(c.buttonText);
        }

        private static void Postfix(ChoiceHandleCmpt handle)
        {
            if (!Plugin.MarkAnswers.Value || QuizKeys.Correct.Count == 0) { return; }
            int n = Math.Min(handle.buttonContexts.Count, handle.buttonAssets.Count);
            for (int i = 0; i < n; i++)
            {
                if (!IsCorrect(handle.buttonContexts[i])) { continue; }
                var label = handle.buttonAssets[i].buttonText;
                label.text = "> " + label.text + " <";
                label.color = Green;
            }
        }
    }

    // --- Partners ---

    // Every screen and check reads the limit from this one table (one entry per farm level).
    internal static class PartnerLimit
    {
        private static int[] _original;

        internal static void Apply()
        {
            int[] table = NekokoGlobalParameter.FarmStorageCapacities;
            if (_original == null) { _original = (int[])table.Clone(); }
            for (int i = 0; i < table.Length; i++)
            {
                table[i] = Plugin.PartnerCapEnabled.Value ? Plugin.PartnerCap.Value : _original[i];
            }
        }
    }

    // The cost shown in town.
    [HarmonyPatch(typeof(DailySettlementUtility), "CalcUpkeepCost")]
    internal static class UpkeepPreview
    {
        private static void Postfix(ref int __result) { __result = UpkeepCharge.Scale(__result); }
    }

    // The gold really taken at day change; the report shows the same number.
    [HarmonyPatch(typeof(DailySettlementUtility), "SettleDayChange")]
    internal static class UpkeepCharge
    {
        internal static int Scale(int cost)
        {
            return (int)Math.Round(cost * (100 - Plugin.UpkeepReduction.Value) / 100.0, MidpointRounding.AwayFromZero);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo field = AccessTools.Field(typeof(DailySettlementReport), "upkeepCost");
            int hits = 0;
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Stfld && Equals(ins.operand, field))
                {
                    hits++;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UpkeepCharge), "Scale"));
                }
                yield return ins;
            }
            if (hits != 1) { throw new InvalidOperationException("upkeepCost: ожидалось 1 место, найдено " + hits); }
        }
    }
}
