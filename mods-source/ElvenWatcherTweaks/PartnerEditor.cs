using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Article;
using Battlefield;
using Battlefield.AI;
using GolemPresetParty;
using Nekoko;
using Nekoko.Command;
using Nekoko.CompanionTrait;
using Nekoko.GolemProduction;
using UI.NekokoUI.Inventory;
using UI.NekokoUI.MonsterFarm;
using UI.NekokoUI.Prompt;
using UnityEngine;
using UnityEngine.UI;

namespace ElvenWatcherTweaks
{
    // The editable basis of a partner. Every other stat is derived from these by the game itself.
    internal class PartnerDraft
    {
        internal static readonly StablePropertyKey[] PotentialKeys =
        {
            StablePropertyKey.StrengthPotential, StablePropertyKey.DexterityPotential,
            StablePropertyKey.VitalityPotential, StablePropertyKey.IntelligencePotential
        };

        internal int Level, Star, Loyalty, Cost;
        internal float[] Potential = new float[4];
        internal List<string> Traits = new List<string>();

        internal static PartnerDraft From(GolemContext g)
        {
            var d = new PartnerDraft();
            List<PropertyDefinition> p = g.partnerPropertyDefinitions;
            d.Level = Mathf.RoundToInt(PartnerEdit.Get(p, StablePropertyKey.Level));
            d.Star = Mathf.RoundToInt(PartnerEdit.Get(p, StablePropertyKey.StarLevel));
            d.Loyalty = Mathf.RoundToInt(PartnerEdit.Get(p, StablePropertyKey.Loyalty));
            d.Cost = BaseCost(g);
            for (int i = 0; i < 4; i++) { d.Potential[i] = PartnerEdit.Get(p, PotentialKeys[i]); }
            if (g.companionTraitIds != null) { d.Traits.AddRange(g.companionTraitIds); }
            return d;
        }

        internal static int BaseCost(GolemContext g)
        {
            int c = g.fixedDomesticationCost > 0 ? g.fixedDomesticationCost : NekokoGameFormula.GetDomesticationCostByPotential(g.partnerPropertyDefinitions);
            return c - g.domesticationCostLoyaltyOffset;
        }

        internal bool SameAs(PartnerDraft o)
        {
            if (Level != o.Level || Star != o.Star || Loyalty != o.Loyalty || Cost != o.Cost || !Traits.SequenceEqual(o.Traits)) { return false; }
            for (int i = 0; i < 4; i++) { if (Mathf.Abs(Potential[i] - o.Potential[i]) > 0.0001f) { return false; } }
            return true;
        }
    }

    // What the game itself can produce, read from its own settings and tables.
    internal class PartnerLimits
    {
        internal const int MaxStar = 5; // MonsterAscensionControllerSub refuses to go above it
        private static Dictionary<int, int> _perStar;

        internal int Level, Loyalty, CostMin, CostMax;
        // Per stat, in the order of PartnerDraft.PotentialKeys.
        internal float[] PotentialMin = new float[4], PotentialMax = new float[4];

        internal static PartnerLimits For(GolemContext g, GolemSpawnTableHandleCmpt spawn)
        {
            GolemStatSettings settings = GolemStatSettings.Instance;
            var l = new PartnerLimits
            {
                Level = BattleGlobalSettings.LevelCap,
                Loyalty = Mathf.RoundToInt(settings.radarLoyaltyFullScale)
            };
            GolemStatRow row = null;
            if (spawn != null && spawn.golemStatRowTable != null) { spawn.golemStatRowTable.TryGetValue(g.golemDefinitionId, out row); }
            PartnerDraft now = PartnerDraft.From(g);
            float low = 0f, high = 0f;
            for (int i = 0; i < 4; i++)
            {
                // Creatures missing from the game's stat table have no roll of their own.
                l.PotentialMin[i] = row == null ? 0f : Roll(row, i, false);
                l.PotentialMax[i] = row == null ? settings.radarPotentialFullScale : Roll(row, i, true);
                low += l.PotentialMin[i];
                high += l.PotentialMax[i];
            }
            // Training and fusion can take a partner past a limit: never pull such a value back.
            l.CostMin = Math.Min(Math.Max(1, Mathf.RoundToInt(low * 2.5f)), Math.Max(1, now.Cost));
            l.CostMax = Math.Max(Mathf.RoundToInt(high * 2.5f), now.Cost);
            l.Loyalty = Math.Max(l.Loyalty, now.Loyalty);
            return l;
        }

        // Lowest or highest result of GolemProductionLineSub.GetPotential for this kind of creature:
        // base roll x rarity x the creature's own grade in the stat x quality, rounded the same way.
        internal static float Roll(GolemStatRow row, int stat, bool best)
        {
            StablePropertyKey key = PartnerDraft.PotentialKeys[stat];
            int grade = key == StablePropertyKey.StrengthPotential ? row.strength : key == StablePropertyKey.VitalityPotential ? row.vitality
                : key == StablePropertyKey.DexterityPotential ? row.dexterity : row.intelligence;
            float tier = row.golemTier == GolemTier.Common ? 1.1f : row.golemTier == GolemTier.Uncommon ? 1.2f : row.golemTier == GolemTier.Rare ? 1.3f : 1f;
            float own = grade <= 0 ? 1f : grade == 1 ? (best ? 1.2f : 1.1f) : grade == 2 ? (best ? 1.3f : 1.2f) : (best ? 1.4f : 1.3f);
            return Mathf.Round((best ? 1.41f : 0.36f) * tier * own * (best ? 0.9f : 0.7f) * 10f) / 10f;
        }

        // How many traits of one star level the game's odds table can ever give.
        internal static int TraitsPerStar(int star)
        {
            if (_perStar == null || _perStar.Count == 0)
            {
                _perStar = CompanionTraitResolverUtility.LoadTraitCountProbabilityTable()
                    .ToDictionary(kv => kv.Key, kv => kv.Value.Where(x => x.Item2 > 0f).Select(x => x.Item1).DefaultIfEmpty(0).Max());
            }
            int n;
            if (Traits.NoLimit.Value) { return int.MaxValue; }
            return _perStar.TryGetValue(star, out n) ? n : 0;
        }

        // Same rules as the game's own roll (CompanionTraitResolverUtility.IsCandidateEligible).
        internal static bool CanAdd(CompanionTraitDefinition t, List<CompanionTraitDefinition> have, int perStar, float familyCap, float familyOthers)
        {
            if (have.Any(h => h.id == t.id) || have.Count(h => h.starLevel == t.starLevel) >= perStar) { return false; }
            switch (t.category)
            {
                case CompanionTraitCategory.A:
                    return !have.Any(h => h.category == CompanionTraitCategory.A && h.starLevel == t.starLevel && h.traitFamilyId == t.traitFamilyId);
                case CompanionTraitCategory.B:
                    return !have.Any(h => h.category == CompanionTraitCategory.B && h.traitFamilyId == t.traitFamilyId);
                case CompanionTraitCategory.C:
                case CompanionTraitCategory.D:
                case CompanionTraitCategory.E:
                    return !have.Any(h => h.category == t.category);
                case CompanionTraitCategory.G:
                    if (have.Count(h => h.category == CompanionTraitCategory.G) >= 2) { return false; }
                    if (have.Any(h => h.category == CompanionTraitCategory.G && h.starLevel == t.starLevel)) { return false; }
                    float own = have.Where(h => h.category == CompanionTraitCategory.G && h.traitFamilyId == t.traitFamilyId).Sum(h => Total(h));
                    return familyCap <= 0f || Mathf.Abs(familyOthers + own) < familyCap;
                default:
                    return false;
            }
        }

        internal static float Total(CompanionTraitDefinition t) { return t.effects != null ? t.effects.Sum(e => e.value) : 0f; }
    }

    // Exact copy of the edited fields, for "undo".
    internal class PartnerSnapshot
    {
        private readonly List<PropertyDefinition> _props;
        private readonly List<string> _traits;
        private readonly int _cost, _offset;
        private readonly float _cur, _need;

        internal PartnerSnapshot(GolemContext g)
        {
            _props = g.partnerPropertyDefinitions.Select(p => new PropertyDefinition(p)).ToList();
            _traits = g.companionTraitIds != null ? new List<string>(g.companionTraitIds) : new List<string>();
            _cost = g.fixedDomesticationCost;
            _offset = g.domesticationCostLoyaltyOffset;
            _cur = g.currentExperience;
            _need = g.neededExperience;
        }

        internal void Restore(GolemContext g)
        {
            g.partnerPropertyDefinitions = _props.Select(p => new PropertyDefinition(p)).ToList();
            g.companionTraitIds = new List<string>(_traits);
            g.fixedDomesticationCost = _cost;
            g.domesticationCostLoyaltyOffset = _offset;
            g.currentExperience = _cur;
            g.neededExperience = _need;
        }
    }

    internal static class PartnerEdit
    {
        internal static float Get(List<PropertyDefinition> props, StablePropertyKey key)
        {
            for (int i = 0; i < props.Count; i++) { if (props[i].key == key) { return props[i].value; } }
            return 0f;
        }

        internal static void Set(List<PropertyDefinition> props, StablePropertyKey key, float value)
        {
            for (int i = 0; i < props.Count; i++) { if (props[i].key == key) { props[i].value = value; return; } }
            props.Add(new PropertyDefinition(key, value));
        }

        // The game rebuilds the level from total experience on load, so both must agree.
        internal static float ExpForLevel(int level, List<float> thresholds, out float cur, out float need)
        {
            float total = ApplyBattleExpToLevelCommand.GetTotalExpAtLevelStart(level, thresholds);
            for (int i = 0; i < 64; i++)
            {
                if (ApplyBattleExpToLevelCommand.ResolveLevelFromTotalExp(total, thresholds, out cur, out need) >= level) { return total; }
                total += Mathf.Max(1f, total * 1e-6f);
            }
            ApplyBattleExpToLevelCommand.ResolveLevelFromTotalExp(total, thresholds, out cur, out need);
            return total;
        }

        internal static void Write(GolemContext g, PartnerDraft d, List<float> thresholds, PartnerLimits limits)
        {
            List<PropertyDefinition> p = g.partnerPropertyDefinitions;
            int level = Mathf.Clamp(d.Level, 1, Mathf.Max(1, limits.Level));
            if (level != Mathf.RoundToInt(Get(p, StablePropertyKey.Level)))
            {
                float cur, need;
                float total = ExpForLevel(level, thresholds, out cur, out need);
                Set(p, StablePropertyKey.Level, level);
                Set(p, StablePropertyKey.Experience, total);
                g.currentExperience = cur;
                g.neededExperience = need;
            }
            // Untouched fields keep their exact value.
            PartnerDraft now = PartnerDraft.From(g);
            if (d.Star != now.Star) { Set(p, StablePropertyKey.StarLevel, Mathf.Clamp(d.Star, 1, PartnerLimits.MaxStar)); }
            if (d.Loyalty != now.Loyalty) { Set(p, StablePropertyKey.Loyalty, Mathf.Clamp(d.Loyalty, 0, limits.Loyalty)); }
            if (d.Cost != PartnerDraft.BaseCost(g))
            {
                g.fixedDomesticationCost = Mathf.Clamp(d.Cost, limits.CostMin, limits.CostMax);
                g.domesticationCostLoyaltyOffset = 0;
            }
            else if (g.fixedDomesticationCost <= 0 && d.Cost > 0)
            {
                // Pin the current cost first, otherwise new potentials would silently raise it.
                g.fixedDomesticationCost = d.Cost + g.domesticationCostLoyaltyOffset;
            }
            for (int i = 0; i < 4; i++)
            {
                if (d.Potential[i] != now.Potential[i]) { Set(p, PartnerDraft.PotentialKeys[i], Mathf.Clamp(d.Potential[i], Mathf.Min(limits.PotentialMin[i], now.Potential[i]), Mathf.Max(limits.PotentialMax[i], now.Potential[i]))); }
            }
            g.companionTraitIds = new List<string>(d.Traits);
        }
    }

    // Transparent uGUI panel under an IMGUI window: keeps clicks from reaching the game behind it.
    internal class ClickShield
    {
        private GameObject _go;
        private RectTransform _rect;

        internal void Show(Rect window, float scale)
        {
            if (_go == null)
            {
                _go = new GameObject("ElvenWatcherTweaks_ClickShield");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                Canvas canvas = _go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000;
                _go.AddComponent<GraphicRaycaster>();
                var child = new GameObject("Area");
                child.transform.SetParent(_go.transform, false);
                Image image = child.AddComponent<Image>();
                image.color = new Color(0f, 0f, 0f, 0f);
                image.raycastTarget = true;
                _rect = image.rectTransform;
                _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            }
            if (!_go.activeSelf) { _go.SetActive(true); }
            _rect.anchoredPosition = new Vector2(window.x * scale, -window.y * scale);
            _rect.sizeDelta = new Vector2(window.width * scale, window.height * scale);
        }

        internal void Hide()
        {
            if (_go != null && _go.activeSelf) { _go.SetActive(false); }
        }
    }

    internal class PartnerEditor
    {
        private static readonly string[] PotentialNames = { "Сила", "Ловкость", "Живучесть", "Интеллект" };
        private static readonly Regex Tags = new Regex("<[^>]*>");

        private readonly Action<string> _toast;
        private readonly Dictionary<GolemContext, PartnerSnapshot> _undo = new Dictionary<GolemContext, PartnerSnapshot>();
        private readonly Dictionary<string, string> _text = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _traitText = new Dictionary<string, string>();

        internal bool Open;
        internal Rect Window = new Rect(60, 40, 900, 640);

        private ManifestTransferCmpt _manifest;
        private GlobalDefinitionContainerCmpt _defs;
        private GolemSpawnTableHandleCmpt _spawn;
        private LocalizationContainerCmpt _loc;
        private BattlefieldTransferCmpt _battle;
        private GlobalParameterCmpt _params;

        private List<GolemContext> _list = new List<GolemContext>();
        private List<CompanionTraitDefinition> _traitChoices = new List<CompanionTraitDefinition>();
        private GolemContext _golem;
        private PartnerDraft _draft, _saved;
        private PartnerLimits _limits;
        private Vector2 _listScroll, _formScroll, _traitScroll;
        private int _sort, _traitStar = 5;
        private bool _pickTrait, _ready, _inBattle;
        private string _language;

        internal PartnerEditor(Action<string> toast) { _toast = toast; }

        private static T Find<T>(ref T cached) where T : UnityEngine.Object
        {
            if (cached == null) { cached = UnityEngine.Object.FindObjectOfType<T>(true); }
            return cached;
        }

        // Runs only on the Layout event so that Layout and Repaint see the same controls.
        private void Sync()
        {
            Find(ref _manifest); Find(ref _defs); Find(ref _spawn); Find(ref _loc); Find(ref _battle); Find(ref _params);
            _ready = _manifest != null && _defs != null && _spawn != null && _loc != null && _params != null
                && _spawn.golemExperienceTable != null && _spawn.golemExperienceTable.Count > 0;
            _inBattle = _battle != null && _battle.isOpen;
            _list.Clear();
            if (!_ready) { return; }
            if (_language != _loc.language) { _language = _loc.language; _traitText.Clear(); }

            IEnumerable<GolemContext> all = _manifest.partnerContexts.Values.Where(g => g != null && g.partnerPropertyDefinitions != null && g.partnerPropertyDefinitions.Count > 0);
            switch (_sort)
            {
                case 1: all = all.OrderByDescending(g => PartnerEdit.Get(g.partnerPropertyDefinitions, StablePropertyKey.StarLevel)).ThenByDescending(g => PartnerEdit.Get(g.partnerPropertyDefinitions, StablePropertyKey.Level)); break;
                case 2: all = all.OrderBy(Name); break;
                default: all = all.OrderByDescending(g => PartnerEdit.Get(g.partnerPropertyDefinitions, StablePropertyKey.Level)); break;
            }
            _list = all.ToList();

            if (_golem != null && !_list.Contains(_golem)) { Select(null); }
            if (_golem != null)
            {
                // Another screen (training, fusion) changed this partner while the draft was untouched: follow it.
                PartnerDraft now = PartnerDraft.From(_golem);
                if (!now.SameAs(_saved)) { Load(); }
            }
            _traitChoices = !_pickTrait || _golem == null ? new List<CompanionTraitDefinition>() : _defs.companionTraitDefinitions.Values
                .Where(t => t.starLevel == _traitStar && t.category != CompanionTraitCategory.F && Allowed(t)
                    && (t.category != CompanionTraitCategory.B || t.requiredFaction == GolemFactionType.None || (t.requiredFaction & _golem.golemFactionType) != 0))
                .OrderBy(t => t.sortOrder).ToList();
        }

        private List<CompanionTraitDefinition> DraftTraits()
        {
            var list = new List<CompanionTraitDefinition>();
            foreach (string id in _draft.Traits)
            {
                CompanionTraitDefinition t;
                if (_defs.companionTraitDefinitions.TryGetValue(id, out t)) { list.Add(t); }
            }
            return list;
        }

        private bool Allowed(CompanionTraitDefinition t)
        {
            float cap = 0f, others = 0f;
            if (t.category == CompanionTraitCategory.G)
            {
                foreach (CompanionTraitCapEntry c in _defs.companionTraitCapEntries) { if (c.traitFamilyId == t.traitFamilyId) { cap = c.capValue; } }
                foreach (GolemContext g in _manifest.partnerContexts.Values)
                {
                    if (g == null || ReferenceEquals(g, _golem) || g.companionTraitIds == null) { continue; }
                    foreach (string id in g.companionTraitIds)
                    {
                        CompanionTraitDefinition o;
                        if (_defs.companionTraitDefinitions.TryGetValue(id, out o) && o.category == CompanionTraitCategory.G && o.traitFamilyId == t.traitFamilyId) { others += PartnerLimits.Total(o); }
                    }
                }
            }
            return PartnerLimits.CanAdd(t, DraftTraits(), PartnerLimits.TraitsPerStar(t.starLevel), cap, others);
        }

        private void Select(GolemContext g)
        {
            _golem = g;
            _pickTrait = false;
            if (g != null) { Load(); } else { _draft = _saved = null; _text.Clear(); }
        }

        private void Load()
        {
            _saved = PartnerDraft.From(_golem);
            _draft = PartnerDraft.From(_golem);
            _limits = PartnerLimits.For(_golem, _spawn);
            _text.Clear();
            GUIUtility.keyboardControl = 0;
        }

        private string Localize(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : Tags.Replace(NekokoDialogTool.ReplaceText(_loc.Localize(key)) ?? "", "");
        }

        private string Name(GolemContext g)
        {
            string species = Localize(g.localizationName);
            return string.IsNullOrEmpty(g.nickname) ? species : g.nickname + " (" + species + ")";
        }

        // Who gets the bonus and when it works, by the game's own marks on the trait.
        internal static string Whom(CompanionTraitDefinition t)
        {
            if (t.scope == CompanionTraitScope.Innate) { return Lang.T("на себя"); }
            string who;
            switch (t.appliesTo)
            {
                case CompanionTraitAppliesTo.Town: who = Lang.T("на город"); break;
                case CompanionTraitAppliesTo.Expedition: who = Lang.T("на вылазку"); break;
                case CompanionTraitAppliesTo.Player: who = Lang.T("на игрока"); break;
                // the game gives "all" bonuses to the heroine too, kin bonuses only to companions of that kind
                case CompanionTraitAppliesTo.AllPartners:
                    who = t.effects != null && t.effects.Any(e => e.target == CompanionTraitEffectTarget.PartyFactionMatch)
                        ? ((t.requiredFaction & GolemFactionType.Player) != 0 ? Lang.T("на игрока и свой вид в отряде") : Lang.T("на свой вид в отряде")) : Lang.T("на игрока и весь отряд");
                    break;
                default: who = Lang.T("на себя"); break;
            }
            switch (t.scope)
            {
                case CompanionTraitScope.Owned: return who + Lang.T(", всегда");
                case CompanionTraitScope.Dispatch: return who + Lang.T(", при отправке на территорию");
                default: return who;
            }
        }

        private string TraitText(string id)
        {
            string s;
            if (_traitText.TryGetValue(id, out s)) { return s; }
            CompanionTraitDefinition t;
            if (!_defs.companionTraitDefinitions.TryGetValue(id, out t)) { return id; }
            string desc = _loc.Localize(t.descriptionLocKey) ?? "";
            CompanionTraitEffect e = t.effects != null ? t.effects.FirstOrDefault() : null;
            if (e != null)
            {
                float v = e.valueMode == CompanionTraitValueMode.BaseValueMultiplied ? e.value * 100f : e.value;
                string sign = v > 0f ? (e.statKey == StablePropertyKey.CooldownReduction ? "-" : "+") : "";
                desc = desc.Replace("[X]", sign + v.ToString("0.##") + CompanionTraitResolverUtility.ResolveValueSuffix(e.valueSuffix, _loc));
            }
            desc = Tags.Replace(NekokoDialogTool.ReplaceText(desc) ?? "", "").Replace("\n", " ");
            s = t.starLevel + "* " + (Localize(t.nameLocKey) + " " + t.tierLabel).Trim() + ": " + desc + "  [" + Whom(t) + "]";
            _traitText[id] = s;
            return s;
        }

        internal void Draw(int id)
        {
            if (Event.current.type == EventType.Layout) { Sync(); }
            if (!_ready) { GUILayout.Label(Lang.T("Сначала загрузите сохранение.")); Footer(); return; }
            GUILayout.BeginHorizontal();
            DrawList();
            GUILayout.BeginVertical();
            if (_golem == null) { GUILayout.Label(Lang.T("Выберите партнёра слева.")); }
            else if (_pickTrait) { DrawTraitPicker(); }
            else { DrawForm(); }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            Footer();
        }

        private void Footer()
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Lang.T("Закрыть редактор"))) { Open = false; }
            GUI.DragWindow(new Rect(0, 0, 10000, Look.On ? Look.TitleHeight : 22));
        }

        private void DrawList()
        {
            GUILayout.BeginVertical(GUILayout.Width(300));
            GUILayout.Label(Lang.T("Партнёров: ") + _list.Count + Lang.T(". Сортировка:"));
            _sort = GUILayout.Toolbar(_sort, new[] { Lang.T("Уровень"), Lang.T("Звёзды"), Lang.T("Имя") });
            _listScroll = GUILayout.BeginScrollView(_listScroll, GUILayout.Height(500));
            foreach (GolemContext g in _list)
            {
                string label = PartnerEdit.Get(g.partnerPropertyDefinitions, StablePropertyKey.StarLevel).ToString("0") + Lang.T("*  ур. ")
                    + PartnerEdit.Get(g.partnerPropertyDefinitions, StablePropertyKey.Level).ToString("0") + "  " + Name(g);
                bool on = ReferenceEquals(g, _golem);
                if (GUILayout.Toggle(on, label, GUI.skin.button) && !on) { Select(g); GUIUtility.ExitGUI(); }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private float Number(string key, string label, float value, float step, float min, float max, string format, string maxText = "Макс.")
        {
            // A value already outside the range stays, and can only be moved towards it.
            float low = Mathf.Min(min, value), high = Mathf.Max(max, value);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(190));
            float v = value;
            if (GUILayout.Button("-", GUILayout.Width(34))) { v = value - step; }
            string shown;
            if (!_text.TryGetValue(key, out shown)) { shown = value.ToString(format, CultureInfo.InvariantCulture); }
            string typed = GUILayout.TextField(shown, 7, GUILayout.Width(80));
            if (typed != shown)
            {
                _text[key] = typed;
                float parsed;
                if (float.TryParse(typed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                    && !float.IsNaN(parsed) && !float.IsInfinity(parsed)) { v = Mathf.Clamp(parsed, low, high); }
                GUILayout.EndHorizontal();
                return v;
            }
            if (GUILayout.Button("+", GUILayout.Width(34))) { v = value + step; }
            if (GUILayout.Button(Lang.T(maxText), GUILayout.Width(60))) { v = maxText == "Мин." ? min : max; }
            GUILayout.Label(min.ToString("0.#", CultureInfo.InvariantCulture) + " - " + max.ToString("0.#", CultureInfo.InvariantCulture)
                + (value > max + 0.0001f ? Lang.T(" (выше)") : value < min - 0.0001f ? Lang.T(" (ниже)") : ""));
            GUILayout.EndHorizontal();
            if (v != value) { _text.Remove(key); v = Mathf.Clamp(v, low, high); }
            return v;
        }

        private void DrawForm()
        {
            _formScroll = GUILayout.BeginScrollView(_formScroll, GUILayout.Height(490));
            GUILayout.BeginHorizontal();
            GUILayout.Label(Name(_golem));
            if (GUILayout.Button(Lang.T("Переименовать"), GUILayout.Width(130))) { Rename(); }
            GUILayout.EndHorizontal();

            _draft.Level = Mathf.RoundToInt(Number("lvl", Lang.T("Уровень"), _draft.Level, 1, 1, _limits.Level, "0"));
            _draft.Star = Mathf.RoundToInt(Number("star", Lang.T("Звёзды"), _draft.Star, 1, 1, PartnerLimits.MaxStar, "0"));
            for (int i = 0; i < 4; i++)
            {
                _draft.Potential[i] = Number("pot" + i, Lang.T("Потенциал: ") + Lang.T(PotentialNames[i]), _draft.Potential[i], 0.1f, _limits.PotentialMin[i], _limits.PotentialMax[i], "0.##");
            }
            _draft.Loyalty = Mathf.RoundToInt(Number("loy", Lang.T("Верность"), _draft.Loyalty, 10, 0, _limits.Loyalty, "0"));
            _draft.Cost = Mathf.RoundToInt(Number("cost", Lang.T("Цена приручения"), _draft.Cost, 1, _limits.CostMin, _limits.CostMax, "0", "Мин."));

            List<PropertyDefinition> p = _golem.partnerPropertyDefinitions;
            GUILayout.Label(Lang.T("Сейчас: HP ") + S(p, StablePropertyKey.MaxHealth) + Lang.T(", атака ") + S(p, StablePropertyKey.Damage) + Lang.T(", защита ") + S(p, StablePropertyKey.Defense)
                + Lang.T(", крит ") + S(p, StablePropertyKey.CriticalRate) + Lang.T("%, место в отряде ") + PartyDomesticationUtility.GetPartnerCost(_golem));

            GUILayout.Label(Lang.T("Особенности (") + _draft.Traits.Count + Lang.T("). Работают, только если звёзд у партнёра не меньше, чем у особенности."));
            for (int i = 0; i < _draft.Traits.Count; i++)
            {
                GUILayout.BeginHorizontal();
                bool remove = GUILayout.Button("X", GUILayout.Width(28));
                GUILayout.Label(TraitText(_draft.Traits[i]));
                GUILayout.EndHorizontal();
                if (remove) { _draft.Traits.RemoveAt(i); GUIUtility.ExitGUI(); }
            }
            Traits.NoLimit.Value = GUILayout.Toggle(Traits.NoLimit.Value, Lang.T(" Без лимита: сколько угодно особенностей каждого ранга"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Lang.T("Добавить особенность"))) { _pickTrait = true; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Lang.T("Случайный набор")))
            {
                _draft.Traits = CompanionTraitResolverUtility.RollCompanionTraitIds(_golem.golemFactionType, _defs, _manifest);
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();

            bool dirty = !_draft.SameAs(_saved);
            GUILayout.BeginHorizontal();
            GUI.enabled = dirty && !_inBattle;
            if (GUILayout.Button(Lang.T("Применить"), GUILayout.Height(30))) { Apply(); }
            GUI.enabled = dirty;
            if (GUILayout.Button(Lang.T("Сбросить правки"), GUILayout.Height(30))) { Load(); }
            GUI.enabled = _undo.ContainsKey(_golem) && !_inBattle;
            if (GUILayout.Button(Lang.T("Вернуть как было"), GUILayout.Height(30))) { Undo(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label(_inBattle ? Lang.T("Во время боя и экспедиции менять партнёров нельзя.") : (dirty ? Lang.T("Есть непримененные правки.") : " "));
        }

        private static string S(List<PropertyDefinition> p, StablePropertyKey k) { return PartnerEdit.Get(p, k).ToString("0.#"); }

        private void DrawTraitPicker()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Lang.T("Выберите особенность, звёзды:"), GUILayout.Width(220));
            _traitStar = GUILayout.Toolbar(_traitStar - 1, new[] { "1", "2", "3", "4", "5" }) + 1;
            if (GUILayout.Button(Lang.T("Назад"), GUILayout.Width(80))) { _pickTrait = false; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            _traitScroll = GUILayout.BeginScrollView(_traitScroll, GUILayout.Height(500));
            int have = DraftTraits().Count(t => t.starLevel == _traitStar);
            GUILayout.Label(Lang.T("Особенностей этого уровня: ") + have + (Traits.NoLimit.Value ? Lang.T(", без лимита") : Lang.T(" из ") + PartnerLimits.TraitsPerStar(_traitStar)) + Lang.T(". Показаны только те, что игра могла бы дать этому партнёру. В скобках - на кого действует; «всегда» - достаточно владеть партнёром, остальное - пока он в отряде."));
            foreach (CompanionTraitDefinition t in _traitChoices)
            {
                if (GUILayout.Button(TraitText(t.id), LeftButton))
                {
                    _draft.Traits.Add(t.id);
                    _pickTrait = false;
                    GUIUtility.ExitGUI();
                }
            }
            GUILayout.EndScrollView();
        }

        private static GUIStyle LeftButton
        {
            get { return Look.Style("left", () => new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = true }); }
        }

        private void Apply()
        {
            if (!_undo.ContainsKey(_golem)) { _undo[_golem] = new PartnerSnapshot(_golem); }
            var before = new PartnerSnapshot(_golem);
            try
            {
                PartnerEdit.Write(_golem, _draft, _spawn.golemExperienceTable, _limits);
                Recalculate();
                _toast(Lang.T("Изменения применены: ") + Name(_golem));
            }
            catch (Exception e)
            {
                before.Restore(_golem);
                Plugin.Log.LogError("Правка партнёра не применена: " + e);
                _toast(Lang.T("Ошибка, партнёр не изменён"));
            }
            Load();
        }

        private void Undo()
        {
            _undo[_golem].Restore(_golem);
            _undo.Remove(_golem);
            Recalculate();
            _toast(Lang.T("Возвращено как было: ") + Name(_golem));
            Load();
        }

        private void Recalculate()
        {
            CompanionTraitResolverUtility.RecalculateAllPartners(_manifest, _params, _defs);
            RefreshPanels();
        }

        private static void Renew(PartnerInfoPanelContext info, PartnerStoragePanelContext storage)
        {
            if (info != null) { info.renew = true; }
            if (storage != null) { storage.renew = true; }
        }

        private static void RefreshPanels()
        {
            foreach (InventoryHandle h in UnityEngine.Object.FindObjectsOfType<InventoryHandle>(true))
            {
                PartnerInventoryPanelHandle panel = h.partnerInventoryPanelHandle;
                if (panel == null) { continue; }
                Renew(panel.infoPanelContext, panel.storagePanelContext);
                if (panel.partyPanelContext != null) { panel.partyPanelContext.renew = true; }
            }
            foreach (MonsterGrowthHandle h in UnityEngine.Object.FindObjectsOfType<MonsterGrowthHandle>(true)) { Renew(h.infoPanelContext, h.storagePanelContext); }
            foreach (MonsterAscensionHandle h in UnityEngine.Object.FindObjectsOfType<MonsterAscensionHandle>(true)) { Renew(h.infoPanelContext, h.storagePanelContext); }
            foreach (MonsterFusionHandle h in UnityEngine.Object.FindObjectsOfType<MonsterFusionHandle>(true)) { Renew(h.infoPanelContext, h.storagePanelContext); }
        }

        // The game's own rename window: it knows the length limit and which letters its font has.
        private void Rename()
        {
            PromptStateCmpt prompt = UnityEngine.Object.FindObjectOfType<PromptStateCmpt>(true);
            if (prompt == null) { _toast(Lang.T("Окно переименования недоступно")); return; }
            Open = false;
            PartnerRenameUtility.OpenRenamePrompt(_golem, prompt, _loc, delegate { RefreshPanels(); Open = true; });
        }
    }
}
