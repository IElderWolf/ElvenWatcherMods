using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Battlefield;
using Battlefield.AI.Node;
using Battlefield.Player;
using BattlefieldPanel;
using BepInEx;
using BepInEx.Configuration;
using Chess.System;
using HarmonyLib;
using Nekoko;
using Playscript.Command;
using SpellSystem;
using SpellSystem.Definition;
using BTree;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Five more skill buttons. The game keeps one button per skill in the save; the extra ones live only in this mod's
    // settings, so a save stays valid without the mod.
    internal static class ExtraSkills
    {
        internal const int Slots = 5;
        internal const int FirstButton = 100; // values the game's AbilityCorrespondButton does not use

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<KeyCode>[] Keys;
        internal static ConfigEntry<string>[] Saved; // warrior, shooter, mage: five skill names separated by '|'
        internal static ConfigEntry<float> HudX, HudY;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("ExtraSkills", "Enabled", true, Lang.T("Дополнительные навыки на кнопках 1-5."));
            Keys = new ConfigEntry<KeyCode>[Slots];
            for (int i = 0; i < Slots; i++) { Keys[i] = config.Bind("ExtraSkills", "Key" + (i + 1), KeyCode.Alpha1 + i, Lang.T("Кнопка дополнительного навыка ") + (i + 1) + "."); }
            Saved = new[] { "Warrior", "Shooter", "Mage" }.Select(c => config.Bind("ExtraSkills", c, "", Lang.T("Навыки на дополнительных кнопках, через |."))).ToArray();
            HudX = config.Bind("ExtraSkills", "HudX", 50f, new ConfigDescription(Lang.T("Положение панели навыков по горизонтали, %."), new AcceptableValueRange<float>(0f, 100f)));
            HudY = config.Bind("ExtraSkills", "HudY", 80f, new ConfigDescription(Lang.T("Положение панели навыков по вертикали, %."), new AcceptableValueRange<float>(0f, 100f)));
        }

        internal static string[] Split(string saved)
        {
            string[] parts = (saved ?? "").Split('|');
            var slots = new string[Slots];
            for (int i = 0; i < Slots; i++) { slots[i] = i < parts.Length ? parts[i] : ""; }
            return slots;
        }

        internal static string[] Get(int job) { return Split(Saved[job - 1].Value); }

        // A skill sits on one button only.
        internal static void Set(int job, int slot, string skill)
        {
            string[] slots = Get(job);
            for (int i = 0; i < Slots; i++) { if (skill != "" && slots[i] == skill) { slots[i] = ""; } }
            slots[slot] = skill;
            Saved[job - 1].Value = string.Join("|", slots);
        }

        internal static int JobOf(PlayerProfileCmpt profile, Dictionary<string, AbilityProgressionDefinition> defs)
        {
            if (profile == null || defs == null) { return 0; }
            return ReferenceEquals(defs, profile.warriorAbilitys) ? 1 : ReferenceEquals(defs, profile.shooterAbilitys) ? 2 : ReferenceEquals(defs, profile.magicianAbilitys) ? 3 : 0;
        }

        internal static Dictionary<string, AbilityProgressionDefinition> Defs(PlayerProfileCmpt p, int job) { return job == 2 ? p.shooterAbilitys : job == 3 ? p.magicianAbilitys : p.warriorAbilitys; }

        internal static List<AbilityProgressionContext> Learned(PlayerProfileCmpt p, int job) { return job == 2 ? p.playerShooterAbilityContext : job == 3 ? p.playerMagicianAbilityContext : p.playerWarriorAbilityContext; }

        // Same choice as the game's own skill page (InventoryControllerSub.BuildBindableCandidates): learned skills, of every
        // upgrade chain only the last one, of mutually exclusive ones only the stronger, and nothing that cannot be bound.
        internal static List<string> Bindable(Dictionary<string, AbilityProgressionDefinition> defs, List<AbilityProgressionContext> skills)
        {
            var levels = new Dictionary<string, int>();
            foreach (AbilityProgressionContext s in skills) { if (s != null && !string.IsNullOrEmpty(s.abilityName)) { levels[s.abilityName] = s.level; } }
            var active = new HashSet<string>(levels.Where(kv => kv.Value > 0).Select(kv => kv.Key));
            var next = new Dictionary<string, List<string>>();
            foreach (KeyValuePair<string, AbilityProgressionDefinition> d in defs)
            {
                if (d.Value.prerequisites == null) { continue; }
                foreach (AbilityProgressionDefinition.Prerequisite p in d.Value.prerequisites)
                {
                    AbilityProgressionDefinition before;
                    if (!defs.TryGetValue(p.key, out before) || p.level < before.MaxLevel) { continue; }
                    List<string> list;
                    if (!next.TryGetValue(p.key, out list)) { next[p.key] = list = new List<string>(); }
                    list.Add(d.Key);
                }
            }
            var last = new List<string>();
            foreach (string name in active)
            {
                string at = name;
                List<string> list;
                for (int guard = 0; guard < 50 && next.TryGetValue(at, out list); guard++)
                {
                    string further = list.FirstOrDefault(active.Contains);
                    if (string.IsNullOrEmpty(further)) { break; }
                    at = further;
                }
                if (!last.Contains(at)) { last.Add(at); }
            }
            var removed = new HashSet<string>();
            foreach (string name in last)
            {
                AbilityProgressionDefinition d;
                if (removed.Contains(name) || !defs.TryGetValue(name, out d) || d.mutexWith == null) { continue; }
                foreach (string other in d.mutexWith)
                {
                    if (name == other || !last.Contains(other) || removed.Contains(other)) { continue; }
                    int mine, his;
                    levels.TryGetValue(name, out mine);
                    levels.TryGetValue(other, out his);
                    removed.Add(his > mine ? name : other);
                }
            }
            AbilityProgressionDefinition def;
            return last.Where(n => !removed.Contains(n) && defs.TryGetValue(n, out def) && !def.noBinding).ToList();
        }

        // Adds the chosen skills to the list from which the game builds the player's abilities for a map.
        internal static void AddTo(List<PlayerAbilityContextDefinition> result, List<AbilityProgressionContext> skills, Dictionary<string, AbilityProgressionDefinition> defs, string[] slots)
        {
            List<string> allowed = Bindable(defs, skills);
            for (int i = 0; i < Slots; i++)
            {
                string name = slots[i];
                if (string.IsNullOrEmpty(name) || !allowed.Contains(name)) { continue; }
                AbilityProgressionContext skill = skills.Find(s => s != null && s.abilityName == name);
                AbilityProgressionDefinition def = defs[name];
                if (skill == null || skill.isBound) { continue; } // already on one of the game's own buttons
                int number = def.GetAbilityIdAtLevel(Mathf.Clamp(skill.level, 0, def.MaxLevel));
                if (number <= 0 || result.Any(r => r.number == number)) { continue; }
                result.Add(new PlayerAbilityContextDefinition
                {
                    number = number,
                    abilityType = PlayerAbilityType.Keyboard,
                    correspondButton = (AbilityCorrespondButton)(FirstButton + i),
                    spellGuiKind = def.spellGuiKind
                });
            }
        }

        internal static int SlotOf(SpellContext spell)
        {
            if (spell == null || spell.playerAbilityRuntimeData == null || spell.playerAbilityRuntimeData.skillDefinition == null) { return -1; }
            int slot = (int)spell.playerAbilityRuntimeData.skillDefinition.correspondButton - FirstButton;
            return slot >= 0 && slot < Slots ? slot : -1;
        }

        internal static bool Pressed(int slot) { return UnityInput.Current.GetKeyDown(Keys[slot].Value); }
    }

    [HarmonyPatch(typeof(PlayerAbilityRuntimeBuilder), "BuildLearnedAbilityContexts")]
    internal static class ExtraSkillBinding
    {
        private static PlayerProfileCmpt _profile;

        private static void Postfix(List<AbilityProgressionContext> playerSkills, Dictionary<string, AbilityProgressionDefinition> skillDef, List<PlayerAbilityContextDefinition> __result)
        {
            if (!ExtraSkills.Enabled.Value || __result == null) { return; }
            try
            {
                if (_profile == null) { _profile = UnityEngine.Object.FindObjectOfType<PlayerProfileCmpt>(true); }
                int job = ExtraSkills.JobOf(_profile, skillDef);
                if (job > 0) { ExtraSkills.AddTo(__result, playerSkills, skillDef, ExtraSkills.Get(job)); }
            }
            catch (Exception e) { Plugin.Log.LogError("Дополнительные навыки не добавлены: " + e); }
        }
    }

    // The game checks a skill's button with a fixed switch. For the time of that check an extra button poses as Q.
    [HarmonyPatch(typeof(PlayerAiNode), "IsButtonSkillReady")]
    internal static class ExtraSkillButton
    {
        internal struct State
        {
            internal PlayerAbilityContextDefinition Skill;
            internal AbilityCorrespondButton Button;
            internal PlayerControlKey Keys;
        }

        private static void Prefix(GolemAgentNodeData nodeData, SpellContext spell, out State __state)
        {
            __state = default(State);
            int slot = ExtraSkills.SlotOf(spell);
            if (slot < 0) { return; }
            PlayerAbilityContextDefinition skill = spell.playerAbilityRuntimeData.skillDefinition;
            __state.Skill = skill;
            __state.Button = skill.correspondButton;
            __state.Keys = nodeData.controlDashboard.controlKey;
            skill.correspondButton = AbilityCorrespondButton.Q;
            if (ExtraSkills.Pressed(slot)) { nodeData.controlDashboard.controlKey |= PlayerControlKey.Q; }
            else { nodeData.controlDashboard.controlKey &= ~PlayerControlKey.Q; }
        }

        private static void Finalizer(GolemAgentNodeData nodeData, State __state)
        {
            if (__state.Skill == null) { return; }
            __state.Skill.correspondButton = __state.Button;
            nodeData.controlDashboard.controlKey = __state.Keys;
        }
    }

    // One older code path knows only the game's own buttons and would fail on others.
    [HarmonyPatch]
    internal static class ExtraSkillOldPaths
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(ControlPlayerSub), "InjectPlayerSpellContext");
        }

        private static BattlefieldTransferCmpt _battle;

        private static void Prefix()
        {
            if (_battle == null) { _battle = UnityEngine.Object.FindObjectOfType<BattlefieldTransferCmpt>(true); }
            if (_battle != null && _battle.playerAbilityContextDefinitions != null)
            {
                _battle.playerAbilityContextDefinitions = _battle.playerAbilityContextDefinitions.Where(d => d == null || (int)d.correspondButton < ExtraSkills.FirstButton).ToList();
            }
        }
    }

    internal class ExtraSkillsWindow
    {
        private static readonly string[] Jobs = { "Меч", "Лук", "Посох" };
        private static readonly Regex Tags = new Regex("<[^>]*>");

        internal Rect Window = new Rect(480, 40, 480, 10);

        private PlayerProfileCmpt _profile;
        private GlobalDefinitionContainerCmpt _defs;
        private SpriteContainerCmpt _sprites;
        private LocalizationContainerCmpt _loc;
        private BattlefieldTransferCmpt _battle;
        private TimerCmpt _timer;
        private ControlDashboardCmpt _controls;
        private float _nextSearch;
        private int _job, _slot;
        private List<string> _choices = new List<string>();

        private bool Ready()
        {
            if (Time.unscaledTime >= _nextSearch && (_profile == null || _defs == null || _sprites == null || _loc == null || _battle == null || _timer == null || _controls == null))
            {
                _nextSearch = Time.unscaledTime + 2f;
                Find(ref _profile); Find(ref _defs); Find(ref _sprites); Find(ref _loc); Find(ref _battle); Find(ref _timer); Find(ref _controls);
            }
            return _profile != null && _defs != null && _sprites != null && _loc != null && _battle != null && _timer != null && _controls != null;
        }

        private static void Find<T>(ref T cached) where T : UnityEngine.Object { if (cached == null) { cached = UnityEngine.Object.FindObjectOfType<T>(true); } }

        internal void Draw(int id)
        {
            if (!Ready()) { GUILayout.Label(Lang.T("Сначала загрузите сохранение.")); return; }
            if (_job == 0) { _job = Mathf.Clamp(_battle.battlefieldContext != null ? _battle.battlefieldContext.playerAbilityIndex : 1, 1, 3); }
            ExtraSkills.Enabled.Value = GUILayout.Toggle(ExtraSkills.Enabled.Value, Lang.T(" Включить дополнительные кнопки"));
            _job = GUILayout.Toolbar(_job - 1, Lang.T(Jobs)) + 1;

            Dictionary<string, AbilityProgressionDefinition> defs = ExtraSkills.Defs(_profile, _job);
            List<AbilityProgressionContext> skills = ExtraSkills.Learned(_profile, _job);
            if (Event.current.type == EventType.Layout) { _choices = ExtraSkills.Bindable(defs, skills).OrderBy(n => defs.Keys.ToList().IndexOf(n)).ToList(); }
            string[] slots = ExtraSkills.Get(_job);

            GUILayout.Label(Lang.T("1. Выберите кнопку:"));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < ExtraSkills.Slots; i++)
            {
                Rect r = GUILayoutUtility.GetRect(80f, 80f, GUILayout.Width(80f), GUILayout.Height(80f));
                if (Look.Button(r, i == _slot)) { _slot = i; }
                bool usable = _choices.Contains(slots[i]) && !Bound(skills, slots[i]);
                if (slots[i] != "") { Icon(new Rect(r.x + 14f, r.y + 6f, 52f, 52f), Number(defs, skills, slots[i]), usable ? 1f : 0.3f); }
                GUI.Label(new Rect(r.x, r.y + 58f, r.width, 20f), KeyName(ExtraSkills.Keys[i].Value), KeyStyle);
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(Lang.T("2. Выберите навык:"));
            if (_choices.Count == 0) { GUILayout.Label(Lang.T("У этого оружия пока нет изученных навыков.")); }
            const int columns = 2;
            for (int i = 0; i < _choices.Count; i += columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + columns; j++)
                {
                    Rect r = GUILayoutUtility.GetRect(216f, 44f, GUILayout.Width(216f), GUILayout.Height(44f));
                    if (j >= _choices.Count) { continue; }
                    string name = _choices[j];
                    bool bound = Bound(skills, name);
                    int at = Array.IndexOf(slots, name);
                    GUI.enabled = !bound;
                    if (Look.Button(r, at == _slot)) { ExtraSkills.Set(_job, _slot, at == _slot ? "" : name); }
                    GUI.enabled = true;
                    int number = Number(defs, skills, name);
                    Icon(new Rect(r.x + 4f, r.y + 4f, 36f, 36f), number, bound ? 0.4f : 1f);
                    string note = bound ? Lang.T(" (уже на ") + GameButton(skills, name) + ")" : at >= 0 ? " [" + KeyName(ExtraSkills.Keys[at].Value) + "]" : "";
                    GUI.Label(new Rect(r.x + 44f, r.y + 2f, r.width - 46f, 40f), Title(number, name) + note);
                }
                GUILayout.EndHorizontal();
            }
            if (slots[_slot] != "" && GUILayout.Button(Lang.T("Очистить кнопку ") + KeyName(ExtraSkills.Keys[_slot].Value))) { ExtraSkills.Set(_job, _slot, ""); }

            if (ExtraBar.Failed)
            {
                GUILayout.Label(Lang.T("Положение панели навыков на экране:"));
                float x = GUILayout.HorizontalSlider(ExtraSkills.HudX.Value, 0f, 100f), y = GUILayout.HorizontalSlider(ExtraSkills.HudY.Value, 0f, 100f);
                if (Mathf.Abs(x - ExtraSkills.HudX.Value) > 0.2f) { ExtraSkills.HudX.Value = x; }
                if (Mathf.Abs(y - ExtraSkills.HudY.Value) > 0.2f) { ExtraSkills.HudY.Value = y; }
            }
            else { ExtraBar.Small.Value = GUILayout.Toggle(ExtraBar.Small.Value, Lang.T(" Полоска 1-5 поменьше")); }
            GUILayout.Label(_battle.isOpen ? Lang.T("Сейчас вы на карте: изменения заработают со следующего выхода.") : Lang.T("Изменения заработают при следующем выходе на карту."));
        }

        // The bar on the map. While the window is open it is shown everywhere, so that it can be placed.
        internal void DrawBar(float width, float height, bool placing)
        {
            if (!ExtraSkills.Enabled.Value || !Ready()) { return; }
            SpellContextContainerCmpt spells = _battle.isOpen && _battle.playerGladiators != null && _controls.canControlPlayer ? _battle.playerGladiators.GetCmpt<SpellContextContainerCmpt>() : null;
            var shown = new SpellContext[ExtraSkills.Slots];
            if (spells != null)
            {
                foreach (SpellContext s in spells.abilityContexts)
                {
                    int slot = ExtraSkills.SlotOf(s);
                    if (slot >= 0 && shown[slot] == null) { shown[slot] = s; }
                }
            }
            if (!placing && shown.All(s => s == null)) { return; }

            const float size = 46f, gap = 6f;
            float total = ExtraSkills.Slots * (size + gap) - gap;
            float left = (width - total) * ExtraSkills.HudX.Value / 100f, top = (height - size) * ExtraSkills.HudY.Value / 100f;
            for (int i = 0; i < ExtraSkills.Slots; i++)
            {
                SpellContext s = shown[i];
                if (s == null && !placing) { continue; }
                var r = new Rect(left + i * (size + gap), top, size, size);
                Look.Slot(r, false);
                if (s != null)
                {
                    bool busy = s.isCDFreeze;
                    float remain = busy || s.cooldownDuration <= 0f ? 0f : Mathf.Max(0f, s.cooldownDuration - (_timer.BattleClock_Player_Time - s.startCooldownTime));
                    Icon(new Rect(r.x + 4f, r.y + 4f, size - 8f, size - 8f), s.spellNumber, busy || s.isSpInsufficient ? 0.45f : 1f);
                    if (remain > 0f)
                    {
                        float part = Mathf.Clamp01(remain / s.cooldownDuration);
                        Fill(new Rect(r.x, r.y + size * (1f - part), size, size * part), new Color(0f, 0f, 0f, 0.65f));
                        GUI.Label(r, remain >= 1f ? Mathf.CeilToInt(remain).ToString() : remain.ToString("0.0"), BigStyle);
                    }
                }
                GUI.Label(new Rect(r.x, r.y + size - 2f, size, 18f), KeyName(ExtraSkills.Keys[i].Value), KeyStyle);
            }
        }

        private GUIStyle KeyStyle { get { return Look.Strong("key", TextAnchor.MiddleCenter, 13); } }

        private GUIStyle BigStyle { get { return Look.Strong("big", TextAnchor.MiddleCenter, 18); } }

        internal static string KeyName(KeyCode key) { return key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9 ? ((int)(key - KeyCode.Alpha0)).ToString() : key.ToString(); }

        private static bool Bound(List<AbilityProgressionContext> skills, string name) { return skills.Any(s => s != null && s.abilityName == name && s.isBound); }

        private static string GameButton(List<AbilityProgressionContext> skills, string name)
        {
            AbilityProgressionContext s = skills.Find(k => k != null && k.abilityName == name);
            return s == null ? "" : s.correspondButton == AbilityCorrespondButton.RightMouse ? Lang.T("ПКМ") : s.correspondButton.ToString();
        }

        private static int Number(Dictionary<string, AbilityProgressionDefinition> defs, List<AbilityProgressionContext> skills, string name)
        {
            AbilityProgressionDefinition d;
            AbilityProgressionContext s = skills.Find(k => k != null && k.abilityName == name);
            return s != null && defs.TryGetValue(name, out d) ? d.GetAbilityIdAtLevel(Mathf.Clamp(s.level, 0, d.MaxLevel)) : 0;
        }

        private string Title(int number, string fallback)
        {
            AbilityDefinition a;
            if (!_defs.abilityDict.TryGetValue(number, out a) || string.IsNullOrEmpty(a.abilityUiTitleKey)) { return fallback; }
            string text = Tags.Replace(NekokoDialogTool.ReplaceText(_loc.Localize(a.abilityUiTitleKey)) ?? "", "").Trim();
            return text == "" ? fallback : text;
        }

        private void Icon(Rect where, int number, float alpha)
        {
            AbilityDefinition a;
            Sprite sprite;
            if (!_defs.abilityDict.TryGetValue(number, out a) || string.IsNullOrEmpty(a.abilityActiveIconName)
                || !_sprites.spriteDictionary.TryGetValue(a.abilityActiveIconName, out sprite) || sprite == null || sprite.texture == null) { return; }
            DrawSprite(where, sprite, alpha);
        }

        internal static void DrawSprite(Rect where, Sprite sprite, float alpha)
        {
            if (sprite == null || sprite.texture == null) { return; }
            Rect part = sprite.packed && sprite.packingMode == SpritePackingMode.Tight ? sprite.rect : sprite.textureRect;
            Texture2D sheet = sprite.texture;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(where, sheet, new Rect(part.x / sheet.width, part.y / sheet.height, part.width / sheet.width, part.height / sheet.height));
            GUI.color = old;
        }

        internal static void Fill(Rect where, Color colour)
        {
            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(where, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
