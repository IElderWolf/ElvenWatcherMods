using System;
using System.Collections.Generic;
using System.Linq;
using Article;
using Battlefield.AI;
using BattlefieldPanel;
using BepInEx.Configuration;
using Ecs;
using HarmonyLib;
using Nekoko;
using Nekoko.GolemProduction;
using TMPro;
using UI.NekokoUI.TransportHub;
using UnityEngine;
using UnityEngine.UI;

namespace ElvenWatcherTweaks
{
    // During an expedition, under the Retreat button: every local monster, those whose specimen is still lacking in full
    // colour and first, the others dimmed with a tick. It lives in the game's own panel, so it hides and fades with it,
    // and it never catches the mouse.
    internal static class SpecimenTracker
    {
        private const string Name = "ElvenWatcherTweaks_tracker";
        private const int Columns = 4;

        private class Slot
        {
            internal GameObject Root;
            internal Image Back, Icon;
            internal GameObject Tick;
            internal TextMeshProUGUI Unknown;
            internal string Title;
        }

        private struct Entry { internal int Number; internal Sprite Icon; internal string Title; internal bool Lacks; }

        internal static ConfigEntry<bool> Enabled;
        private static GameObject _root;
        private static BattlefieldOverlayPanelHandleCmpt _panel;
        private static TextMeshProUGUI _header, _hint;
        private static readonly List<Slot> Slots = new List<Slot>();
        private static Sprite _have, _lack, _tick;
        private static float _nextLook, _unit;
        private static string _shown;
        private static Slot _hintOf;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Expedition", "SpecimenTracker", true, "Список статуэток местных существ во время экспедиции, под кнопкой отступления.");
        }

        // Called every frame while an expedition runs.
        internal static void Tick(BattlefieldOverlayPanelHandleCmpt panel, ExpeditionMapTableCmpt table, ExpeditionMapProgressHandleCmpt progress, GlobalDefinitionContainerCmpt defs)
        {
            bool on = Enabled.Value && panel != null && panel.expeditionRetreatButton != null && panel.expeditionRetreatButton.gameObject.activeInHierarchy
                && (progress.state == ExpeditionStateId.Battle || progress.state == ExpeditionStateId.BattleIntroCinematic);
            if (!on) { if (_root != null && _root.activeSelf) { _root.SetActive(false); } return; }
            if (_root == null || _panel != panel) { Build(panel); }
            if (!_root.activeSelf) { _root.SetActive(true); _nextLook = 0f; }
            if (Time.unscaledTime >= _nextLook)
            {
                _nextLook = Time.unscaledTime + 0.5f;
                Place(panel);
                Fill(List(table, progress, defs));
            }
            Hint();
        }

        private static List<Entry> List(ExpeditionMapTableCmpt table, ExpeditionMapProgressHandleCmpt progress, GlobalDefinitionContainerCmpt defs)
        {
            EcsWorld world = EcsWorld.instance;
            var manifest = world.GetSingletonCmpt<ManifestTransferCmpt>();
            var sprites = world.GetSingletonCmpt<SpriteContainerCmpt>();
            var loc = world.GetSingletonCmpt<LocalizationContainerCmpt>();
            var list = new List<Entry>();
            var seen = new HashSet<string>();
            foreach (int n in SpecimenMarks.Monsters(table, progress.stageId, Mathf.Max(0, progress.nowStage - 1)))
            {
                GolemDefinition d;
                if (!defs.golemDefinitions.TryGetValue(n, out d) || d == null || string.IsNullOrEmpty(d.specimenArticleId) || !seen.Add(d.specimenArticleId)) { continue; }
                Sprite icon = null;
                if (!string.IsNullOrEmpty(d.iconName)) { sprites.spriteDictionary.TryGetValue(d.iconName, out icon); }
                list.Add(new Entry { Number = n, Icon = icon, Title = NekokoDialogTool.ReplaceText(loc.Localize(d.defaultTitleLocalizationKey) ?? ""), Lacks = SpecimenMarks.Lacks(manifest, defs, n) });
            }
            return list.OrderBy(e => e.Lacks ? 0 : 1).ToList(); // a stable sort: the order of the map page is kept
        }

        // --- picture ---

        private static void Build(BattlefieldOverlayPanelHandleCmpt panel)
        {
            if (_root != null) { UnityEngine.Object.Destroy(_root); }
            Slots.Clear();
            _shown = null;
            _unit = 0f;
            _panel = panel;
            Transform parent = panel.expeditionRetreatButton.transform.parent;
            _root = new GameObject(Name, typeof(RectTransform), typeof(LayoutElement));
            _root.layer = panel.expeditionRetreatButton.gameObject.layer;
            _root.GetComponent<LayoutElement>().ignoreLayout = true;
            var r = (RectTransform)_root.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = Vector2.one;
            r.sizeDelta = Vector2.zero;
            _header = Text("header", r, TextAlignmentOptions.Right);
            _hint = Text("hint", r, TextAlignmentOptions.Right);
            _hint.color = Look.Gold;
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        // Under the button, in its measure: the button is about 37 of these units high.
        private static void Place(BattlefieldOverlayPanelHandleCmpt panel)
        {
            var button = (RectTransform)panel.expeditionRetreatButton.transform;
            Transform parent = _root.transform.parent;
            button.GetWorldCorners(Corners); // bottom left, top left, top right, bottom right
            Vector3 bottom = parent.InverseTransformPoint(Corners[3]), top = parent.InverseTransformPoint(Corners[2]);
            float unit = Mathf.Abs(top.y - bottom.y) / 37f;
            if (unit <= 0f) { return; }
            _root.transform.localPosition = bottom + new Vector3(0f, -8f * unit, 0f);
            if (Mathf.Abs(unit - _unit) > 0.001f) { _unit = unit; _shown = null; }
        }

        private static void Fill(List<Entry> list)
        {
            string now = string.Join(",", list.Select(e => e.Number + (e.Lacks ? "-" : "+") + (e.Icon != null ? "i" : "") + e.Title).ToArray());
            if (now == _shown && _header.gameObject.activeInHierarchy) { _header.ForceMeshUpdate(true); }
            if (now == _shown || _unit <= 0f) { return; }
            _shown = now;
            float u = _unit, size = 30f * u, step = 33f * u, line = 17f * u;
            int lacks = list.Count(e => e.Lacks);
            _header.gameObject.SetActive(list.Count > 0);
            _header.text = "Specimens " + (list.Count - lacks) + "/" + list.Count;
            _header.color = lacks == 0 ? new Color32(0x8F, 0xD0, 0x6A, 255) : Look.Cream;
            Lay(_header, 0f, 0f, 160f * u, line);
            int columns = list.Count > Columns * 4 ? Columns + 2 : Columns;
            for (int i = 0; i < Math.Max(list.Count, Slots.Count); i++)
            {
                if (i >= Slots.Count) { Slots.Add(Make()); }
                Slot s = Slots[i];
                s.Root.SetActive(i < list.Count);
                if (i >= list.Count) { s.Title = null; continue; }
                Entry e = list[i];
                // rows are filled from the left and stand at the right edge
                int inRow = Math.Min(columns, list.Count - i / columns * columns);
                var r = (RectTransform)s.Root.transform;
                r.sizeDelta = new Vector2(size, size);
                r.anchoredPosition = new Vector2(-(inRow - 1 - i % columns) * step, -line - 3f * u - i / columns * step);
                s.Back.sprite = e.Lacks ? _lack : _have;
                s.Icon.sprite = e.Icon;
                s.Icon.enabled = e.Icon != null;
                s.Icon.color = new Color(1f, 1f, 1f, e.Lacks ? 1f : 0.35f);
                s.Icon.rectTransform.offsetMin = new Vector2(3f * u, 3f * u);
                s.Icon.rectTransform.offsetMax = new Vector2(-3f * u, -3f * u);
                s.Unknown.gameObject.SetActive(e.Icon == null);
                s.Unknown.text = "?";
                s.Tick.SetActive(!e.Lacks);
                var t = (RectTransform)s.Tick.transform;
                t.sizeDelta = new Vector2(13f * u, 11f * u);
                t.anchoredPosition = new Vector2(1f * u, -1f * u);
                s.Title = e.Title;
            }
        }

        // The name of the monster under the cursor, to the left of its picture.
        private static void Hint()
        {
            Slot over = null;
            Canvas canvas = _root.GetComponentInParent<Canvas>();
            Camera eye = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            foreach (Slot s in Slots) { if (s.Title != null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)s.Root.transform, Input.mousePosition, eye)) { over = s; break; } }
            bool visible = over != null && !string.IsNullOrEmpty(over.Title);
            if (_hint.gameObject.activeSelf != visible) { _hint.gameObject.SetActive(visible); }
            if (!visible) { _hintOf = null; return; }
            if (_hint.text == over.Title && _hintOf == over) { return; }
            _hintOf = over;
            _hint.text = over.Title;
            float u = _unit, left = Slots.Where(s => s.Title != null).Min(s => ((RectTransform)s.Root.transform).anchoredPosition.x) - 30f * u;
            Lay(_hint, left - 6f * u, ((RectTransform)over.Root.transform).anchoredPosition.y - 7f * u, 260f * u, 17f * u);
        }

        private static void Lay(TextMeshProUGUI text, float x, float y, float w, float h)
        {
            Vector3 k = text.rectTransform.localScale;
            text.rectTransform.sizeDelta = new Vector2(w / k.x, h / k.y);
            text.rectTransform.anchoredPosition = new Vector2(x, y);
            text.ForceMeshUpdate(true); // the panel unfolds from nothing, and letters laid out at that moment come out swollen
        }

        private static Slot Make()
        {
            if (_have == null)
            {
                Color32 dark = PixelArt.Rgb(0x1E1A19), green = PixelArt.Rgb(0x8FD06A), shade = PixelArt.Rgb(0x1B2A14);
                _have = Draw(PixelArt.Plate(15, 15, Look.Wood, Look.Wood, dark));
                _lack = Draw(PixelArt.Plate(15, 15, Look.Cream, Look.Gold, PixelArt.Rgb(0x3A2A22)));
                var art = new PixelArt(9, 8);
                int[,] path = { { 1, 4 }, { 2, 5 }, { 3, 6 }, { 4, 5 }, { 5, 4 }, { 6, 3 }, { 7, 2 } };
                for (int i = 0; i < 7; i++) { art.Rect(path[i, 0] - 1, path[i, 1] - 2, 3, 4, shade); }
                for (int i = 0; i < 7; i++) { art.Rect(path[i, 0], path[i, 1] - 1, 1, 2, green); }
                _tick = Draw(art);
            }
            var s = new Slot { Root = new GameObject("slot", typeof(RectTransform)) };
            s.Root.layer = _root.layer;
            var r = (RectTransform)s.Root.transform;
            r.SetParent(_root.transform, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.one;
            s.Back = Picture("back", r);
            s.Icon = Picture("icon", r);
            s.Icon.preserveAspect = true;
            s.Unknown = Text("unknown", r, TextAlignmentOptions.Center);
            s.Unknown.rectTransform.anchorMin = Vector2.zero;
            s.Unknown.rectTransform.anchorMax = Vector2.one;
            s.Unknown.rectTransform.offsetMin = s.Unknown.rectTransform.offsetMax = Vector2.zero;
            Image tick = Picture("tick", r);
            tick.sprite = _tick;
            tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = tick.rectTransform.pivot = new Vector2(1f, 0f);
            s.Tick = tick.gameObject;
            return s;
        }

        private static Image Picture(string name, RectTransform parent)
        {
            var o = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            o.layer = parent.gameObject.layer;
            var r = (RectTransform)o.transform;
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            Image i = o.GetComponent<Image>();
            i.raycastTarget = false;
            return i;
        }

        // A copy of the lettering on the Retreat button: same font, outline and measure, so it is drawn just as sharp.
        private static TextMeshProUGUI Text(string name, RectTransform parent, TextAlignmentOptions align)
        {
            TextMeshProUGUI like = _panel.expeditionRetreatButton.uiText as TextMeshProUGUI;
            if (like == null) { like = _panel.explorationStageText; }
            GameObject o = UnityEngine.Object.Instantiate(like.gameObject, parent, false);
            o.name = name;
            foreach (Transform child in o.transform) { UnityEngine.Object.Destroy(child.gameObject); }
            foreach (Component c in o.GetComponents<Component>()) { if (!(c is RectTransform) && !(c is CanvasRenderer) && !(c is TextMeshProUGUI)) { UnityEngine.Object.Destroy(c); } }
            TextMeshProUGUI t = o.GetComponent<TextMeshProUGUI>();
            RectTransform r = t.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.one;
            r.localRotation = Quaternion.identity;
            Vector3 whole = parent.lossyScale, own = like.transform.lossyScale;
            r.localScale = whole.x != 0f && own.x != 0f ? new Vector3(own.x / whole.x, own.y / whole.y, 1f) : Vector3.one;
            t.enableAutoSizing = false;
            t.margin = Vector4.zero;
            t.alignment = align;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.color = Look.Cream;
            o.SetActive(true);
            return t;
        }

        internal static Sprite Draw(PixelArt art)
        {
            const int k = 4;
            var t = new Texture2D(art.W * k, art.H * k, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            t.SetPixels32(art.Enlarged(k));
            t.Apply(false, true);
            Sprite s = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }
    }

    [HarmonyPatch(typeof(ExpeditionMapGolemProductionCommandSub), "UpdateExpeditionUi")]
    internal static class ExpeditionCorner
    {
        private static bool _failed;

        private static void Postfix(EntityCollector<BattlefieldOverlayPanelHandleCmpt> ____battlefieldOverlayPanelHandleCollector, ExpeditionMapTableCmpt ____expeditionMapTable,
            ExpeditionMapProgressHandleCmpt ____progress, GlobalDefinitionContainerCmpt ____globalDefinitionContainer)
        {
            if (_failed) { return; }
            try { SpecimenTracker.Tick(____battlefieldOverlayPanelHandleCollector.T1List[0], ____expeditionMapTable, ____progress, ____globalDefinitionContainer); }
            catch (Exception e) { _failed = true; Plugin.Log.LogError("Список статуэток в экспедиции выключен до перезапуска: " + e); }
        }
    }
}
