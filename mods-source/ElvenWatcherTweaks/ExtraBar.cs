using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.Player;
using BattlefieldPanel;
using BepInEx.Configuration;
using Ecs;
using HarmonyLib;
using Nekoko;
using Nekoko.SteamDemo;
using SpellSystem;
using SpellSystem.Definition;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElvenWatcherTweaks
{
    // The skills on keys 1-5 as a second strip above the game's own. The slots are copies of the game's slots and are filled by
    // the game's own code, so cooldowns, charges, the grey icon without SP and so on look and work the same.
    internal static class ExtraBar
    {
        internal static ConfigEntry<bool> Small;
        internal static bool Failed;

        private const float ArtPixel = 2.25f, Slot = 72f;
        private const int IconArt = 36; // the game's skill icons are 36 pixels wide
        private const float GameCentre = 121.6f, GameTop = 87f; // the middle of the game's skills and the top of their key signs
        // The game's strip is one picture, 771 x 98 units. Ours is put together from its ends, with the scrolls and crystals, and a
        // piece of its skill part. The slots stand exactly over the game's columns and both strips end on the same line.
        private const float GameWidth = 771f, Height = 98f, End = 49.5f, MiddleFrom = 337.5f, Middle = 360f, Width = End + Middle + End;
        private const float Centre = GameWidth / 2f - Width / 2f, SlotsShift = GameCentre + Slot / 2f - Centre;

        private class Cell
        {
            internal CanvasSpellAssetHandle Handle;
            internal TextMeshProUGUI Key;
            internal readonly SpellGuiContext Context = new SpellGuiContext { extraAbilityNumbers = new List<int>() };
            internal Color Plain;
            internal string Named;
            internal KeyCode Code;
        }

        private static GameObject _root;
        private static CanvasSpellAssetHandle _source;
        private static readonly List<Cell> Cells = new List<Cell>();
        private static Sprite _empty;
        private static PlayerProfileCmpt _profile;
        private static float _next;
        private static readonly int[] Waiting = new int[ExtraSkills.Slots];

        private delegate void Count(UpdateBattlefieldAppearanceSub sub, SpellContext spell, SpellContext off, SpellGuiContext context);
        private delegate void Show(UpdateBattlefieldAppearanceSub sub, SpellGuiContext context, CanvasSpellAssetHandle handle);
        private static Count _count;
        private static Show _show;

        internal static void Bind(ConfigFile config)
        {
            Small = config.Bind("ExtraSkills", "CompactBar", true, Lang.T("Полоска навыков 1-5 на треть меньше обычной."));
        }

        internal static void Tick(UpdateBattlefieldAppearanceSub sub, BattlefieldPanelHandleCmpt panel, BattlefieldTransferCmpt battle, EcsEntity player, GlobalDefinitionContainerCmpt defs, SpriteContainerCmpt sprites)
        {
            if (!ExtraSkills.Enabled.Value) { if (_root != null && _root.activeSelf) { _root.SetActive(false); } return; }
            if (panel == null || panel.spellGuiHandles == null || panel.spellGuiHandles.Count < 6) { return; }
            if (_root == null || _source != panel.spellGuiHandles[3]) { Build(panel.spellGuiHandles[3]); }
            if (!_root.activeSelf) { _root.SetActive(true); }
            Place();

            SpellContextContainerCmpt spells = player == null ? null : player.GetCmpt<SpellContextContainerCmpt>();
            if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + 1f; FindWaiting(battle); }
            for (int i = 0; i < Cells.Count; i++)
            {
                Cell c = Cells[i];
                SpellContext spell = null;
                if (spells != null) { foreach (SpellContext s in spells.abilityContexts) { if (ExtraSkills.SlotOf(s) == i) { spell = s; break; } } }
                AbilityDefinition ability = null;
                if (spell != null) { defs.abilityDict.TryGetValue(spell.spellNumber, out ability); }
                Aim(c.Context, i, spell, ability, spells, defs);
                SpellContext off = spells != null && c.Context.toggleOffSpellIndex >= 0 && c.Context.toggleOffSpellIndex < spells.abilityContexts.Count ? spells.abilityContexts[c.Context.toggleOffSpellIndex] : null;
                if (spell != null) { _count(sub, spell, off, c.Context); }
                _show(sub, c.Context, c.Handle);

                // A skill chosen just now starts to work on the next map: until then it is pale.
                Sprite pale = null;
                if (spell == null && Waiting[i] > 0 && defs.abilityDict.TryGetValue(Waiting[i], out ability) && !string.IsNullOrEmpty(ability.abilityActiveIconName)) { sprites.spriteDictionary.TryGetValue(ability.abilityActiveIconName, out pale); }
                if (pale != null) { c.Handle.icon.sprite = pale; }
                Color colour = c.Plain;
                if (spell == null) { colour.a *= 0.35f; }
                if (c.Handle.icon.color != colour) { c.Handle.icon.color = colour; }
                bool visible = spell != null || pale != null;
                if (c.Handle.icon.gameObject.activeSelf != visible) { c.Handle.icon.gameObject.SetActive(visible); }
                KeyCode key = ExtraSkills.Keys[i].Value;
                if (c.Key != null && (c.Named == null || c.Code != key)) { c.Code = key; c.Key.text = c.Named = ExtraSkillsWindow.KeyName(key); }
            }
        }

        // What the game does for its own slots when a map starts.
        internal static void Aim(SpellGuiContext context, int slot, SpellContext spell, AbilityDefinition ability, SpellContextContainerCmpt spells, GlobalDefinitionContainerCmpt defs)
        {
            int number = spell == null ? 0 : spell.spellNumber;
            context.spellIndex = spell == null ? -1 : 0; // only its sign matters here
            if (context.abilityNumber == number && number != 0) { return; }
            context.abilityNumber = number;
            context.correspondButton = (AbilityCorrespondButton)(ExtraSkills.FirstButton + slot);
            context.guiKind = spell == null ? SpellGuiKind.None : spell.playerAbilityRuntimeData.skillDefinition.spellGuiKind;
            context.toggleOffSpellIndex = -1;
            context.extraAbilityNumbers.Clear();
            if (context.guiKind != SpellGuiKind.Toggle || ability == null || ability.impliedSymbols == null) { return; }
            foreach (AbilitySymbol other in ability.impliedSymbols)
            {
                AbilityDefinition a;
                if (!defs.abilityDict.TryGetValue(other.number, out a) || (a.abilityAgentTag & AbilityAgentTag.Passive) != 0) { continue; }
                context.extraAbilityNumbers.Add(other.number);
                if (context.toggleOffSpellIndex < 0) { context.toggleOffSpellIndex = spells.abilityContexts.FindIndex(s => s.spellNumber == other.number); }
            }
        }

        private static void FindWaiting(BattlefieldTransferCmpt battle)
        {
            Array.Clear(Waiting, 0, Waiting.Length);
            if (_profile == null) { _profile = UnityEngine.Object.FindObjectOfType<PlayerProfileCmpt>(true); }
            int job = battle == null || battle.battlefieldContext == null ? 0 : battle.battlefieldContext.playerAbilityIndex;
            if (_profile == null || job < 1 || job > 3) { return; }
            string[] slots = ExtraSkills.Get(job);
            if (slots.All(string.IsNullOrEmpty)) { return; }
            Dictionary<string, AbilityProgressionDefinition> defs = ExtraSkills.Defs(_profile, job);
            List<AbilityProgressionContext> skills = ExtraSkills.Learned(_profile, job);
            List<string> allowed = ExtraSkills.Bindable(defs, skills);
            for (int i = 0; i < Waiting.Length; i++)
            {
                if (!allowed.Contains(slots[i])) { continue; }
                AbilityProgressionContext s = skills.Find(k => k != null && k.abilityName == slots[i]);
                if (s != null && !s.isBound) { Waiting[i] = defs[slots[i]].GetAbilityIdAtLevel(Mathf.Clamp(s.level, 0, defs[slots[i]].MaxLevel)); }
            }
        }

        internal static void Hide() { if (_root != null) { _root.SetActive(false); } }

        private static void Place()
        {
            bool small = Small.Value;
            float scale = small ? 2f / 3f : 1f;
            var r = (RectTransform)_root.transform;
            var at = new Vector2(small ? GameCentre - SlotsShift * scale : Centre, GameTop + 4f + Height / 2f * scale);
            if (r.anchoredPosition != at) { r.anchoredPosition = at; }
            if (r.localScale.x != scale) { r.localScale = new Vector3(scale, scale, 1f); }
        }

        private static void Build(CanvasSpellAssetHandle source)
        {
            if (_count == null)
            {
                _count = (Count)Delegate.CreateDelegate(typeof(Count), AccessTools.Method(typeof(UpdateBattlefieldAppearanceSub), "UpdateSpellCooldown"));
                _show = (Show)Delegate.CreateDelegate(typeof(Show), AccessTools.Method(typeof(UpdateBattlefieldAppearanceSub), "ApplySpellGuiToHandle"));
            }
            if (_root != null) { UnityEngine.Object.Destroy(_root); }
            Cells.Clear();
            _source = source;
            var bar = (RectTransform)source.transform.parent.parent; // the whole strip of the game
            _root = new GameObject("EW_ExtraBar", typeof(RectTransform));
            _root.SetActive(false); // nothing in the copies wakes up before it is cleaned
            _root.layer = bar.gameObject.layer;
            var r = (RectTransform)_root.transform;
            r.SetParent(bar, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(Width, Height);
            if (_empty == null) { _empty = SpecimenTracker.Draw(EmptyArt()); }
            Frame(r, bar);

            for (int i = 0; i < ExtraSkills.Slots; i++)
            {
                GameObject copy = UnityEngine.Object.Instantiate(source.gameObject, r, false);
                copy.name = "slot" + (i + 1);
                var c = new Cell { Handle = copy.GetComponent<CanvasSpellAssetHandle>() };
                if (c.Handle.canvasGroup != null) { c.Handle.canvasGroup.alpha = 1f; c.Handle.canvasGroup = null; } // an empty slot stays visible
                c.Handle.ignoreLayoutWhenHidden = false;
                var place = (RectTransform)copy.transform;
                place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
                place.sizeDelta = new Vector2(Slot, Slot);
                place.anchoredPosition = new Vector2(SlotsShift + (i - (ExtraSkills.Slots - 1) / 2f) * Slot, 0f);
                c.Plain = Color.white;

                Transform sign = copy.transform.Find("Image");
                if (sign != null)
                {
                    // the part that writes the name of the game's own key there
                    foreach (MonoBehaviour m in sign.GetComponentsInChildren<MonoBehaviour>(true)) { if (!(m is Graphic)) { UnityEngine.Object.DestroyImmediate(m); } }
                    c.Key = sign.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (c.Key != null) { c.Key.gameObject.SetActive(true); }
                }
                var back = new GameObject("back", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                back.layer = bar.gameObject.layer;
                var b = (RectTransform)back.transform;
                b.SetParent(copy.transform, false);
                b.SetAsFirstSibling();
                b.anchorMin = Vector2.zero;
                b.anchorMax = Vector2.one;
                b.offsetMin = b.offsetMax = Vector2.zero;
                Picture(back.GetComponent<Image>(), _empty);
                foreach (Graphic g in copy.GetComponentsInChildren<Graphic>(true)) { g.raycastTarget = false; }
                copy.SetActive(true);
                Cells.Add(c);
            }
            Plugin.Log.LogInfo("Полоска навыков 1-5 добавлена.");
        }

        private static void Frame(RectTransform r, RectTransform bar)
        {
            Image whole = null;
            foreach (Transform child in bar)
            {
                var i = child.GetComponent<Image>();
                if (i != null && i.sprite != null && Mathf.Abs(((RectTransform)child).rect.width - GameWidth) < 1f) { whole = i; break; }
            }
            Sprite s = whole == null ? null : whole.sprite;
            if (s == null || s.packed || Mathf.Abs(s.rect.width - GameWidth) > 1f || Mathf.Abs(s.rect.height - Height) > 1f)
            {
                int w = Mathf.RoundToInt((ExtraSkills.Slots * Slot) / ArtPixel) + 10, h = Mathf.RoundToInt(Height / ArtPixel);
                Piece(r, SpecimenTracker.Draw(FrameArt(w, h)), SlotsShift - w * ArtPixel / 2f, w * ArtPixel, null);
                Plugin.Log.LogWarning("Рамка панели навыков игры не найдена, полоска 1-5 с нарисованной рамкой.");
                return;
            }
            Piece(r, Cut(s, 0f, End), -Width / 2f, End, whole);
            Piece(r, Cut(s, MiddleFrom, Middle), -Width / 2f + End, Middle, whole);
            Piece(r, Cut(s, GameWidth - End, End), Width / 2f - End, End, whole);
        }

        private static Sprite Cut(Sprite s, float from, float width)
        {
            return Sprite.Create(s.texture, new Rect(s.rect.x + from, s.rect.y, width, s.rect.height), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        private static void Piece(RectTransform r, Sprite sprite, float left, float width, Image like)
        {
            var o = new GameObject("frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            o.layer = r.gameObject.layer;
            var t = (RectTransform)o.transform;
            t.SetParent(r, false);
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0.5f);
            t.sizeDelta = new Vector2(width, Height);
            t.anchoredPosition = new Vector2(left + width / 2f, 0f);
            var image = o.GetComponent<Image>();
            Picture(image, sprite);
            if (like != null) { image.color = like.color; image.material = like.material; }
        }

        private static void Picture(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
        }

        // The wooden frame of the game's strip, drawn anew for five slots.
        internal static PixelArt FrameArt(int w, int h)
        {
            Color32 black = PixelArt.Rgb(0x000000), wood = PixelArt.Rgb(0x865841), shade = PixelArt.Rgb(0x452B22), notch = PixelArt.Rgb(0x56362B), fill = PixelArt.Rgb(0x3E352A), clear = new Color32(0, 0, 0, 0);
            PixelArt a = new PixelArt(w, h).Rect(0, 0, w, h, black).Rect(1, 1, w - 2, h - 2, wood).Rect(2, 3, w - 4, h - 6, shade).Rect(3, 4, w - 6, h - 8, fill);
            for (int x = 9; x < w - 9; x += x / 7 % 3 == 0 ? 13 : 5)
            {
                a.Rect(x + 1, 1, 2, 1, notch).Rect(x, 2, 2, 1, notch);
                a.Rect(w - x - 1, h - 3, 2, 1, notch).Rect(w - x - 2, h - 2, 2, 1, notch);
            }
            return a.Corners(0, 0, clear).Corners(1, 1, black).Corners(2, 2, wood);
        }

        // An empty place for a skill: the outline and corners of the game's skill icons in the brown of the strip.
        internal static PixelArt EmptyArt()
        {
            Color32 light = PixelArt.Rgb(0x8A7156), line = PixelArt.Rgb(0x5E4A38), deep = PixelArt.Rgb(0x2E251E), fill = PixelArt.Rgb(0x1F1915), black = PixelArt.Rgb(0x000000);
            var a = new PixelArt(IconArt, IconArt);
            for (int y = 0; y < IconArt; y++)
            {
                for (int x = 0; x < IconArt; x++)
                {
                    int fx = Math.Min(x, IconArt - 1 - x), fy = Math.Min(y, IconArt - 1 - y), edge = Math.Min(fx, fy), far = Math.Max(fx, fy);
                    if (fx + fy < 2) { continue; }
                    Color32 c = edge == 0 || fx + fy == 2 ? black
                        : edge == 1 ? (far < 8 ? light : line)
                        : far == 2 ? light
                        : far <= 5 ? (far == 5 || edge == 2 ? line : deep)
                        : edge <= 3 ? deep : fill;
                    a.Dot(x, y, c);
                }
            }
            return a;
        }
    }

    [HarmonyPatch(typeof(UpdateBattlefieldAppearanceSub), "DoLateUpdate")]
    internal static class ExtraBarTick
    {
        private static void Postfix(UpdateBattlefieldAppearanceSub __instance, bool ____isLoaded, BattlefieldTransferCmpt ____battlefieldTransfer, EntityCollector<BattlefieldPanelHandleCmpt> ____battlefieldPanelHandleCollector,
            EntityCollector<LDHandle.PlayerTokenCmpt, Battlefield.Appearance.GolemAppearanceCmpt, Battlefield.Movement.GolemMovementCmpt> ____playerTokenCollector, GlobalDefinitionContainerCmpt ____globalDefinitionContainer, SpriteContainerCmpt ____spriteContainer)
        {
            if (ExtraBar.Failed || !____isLoaded || !____battlefieldTransfer.isOpen || ____playerTokenCollector.Count == 0 || ____battlefieldPanelHandleCollector.Count == 0) { return; }
            try { ExtraBar.Tick(__instance, ____battlefieldPanelHandleCollector.T1List[0], ____battlefieldTransfer, ____playerTokenCollector.T1List[0].entity, ____globalDefinitionContainer, ____spriteContainer); }
            catch (Exception e) { ExtraBar.Failed = true; ExtraBar.Hide(); Plugin.Log.LogError("Полоска навыков 1-5 не работает, вместо неё будет старая панель: " + e); }
        }
    }
}
