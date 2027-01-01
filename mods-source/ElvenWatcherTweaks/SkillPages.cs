using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Ecs;
using HarmonyLib;
using Nekoko;
using TMPro;
using UI.NekokoUI;
using UI.NekokoUI.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace ElvenWatcherTweaks
{
    // The skill tree of the game stays as it was made; the new skills have pages of their own behind it, with names under the
    // icons. Pages turn with the arrows under the tree or the mouse wheel.
    internal static class SkillPages
    {
        private const int Columns = 4, Rows = 3, PerPage = Columns * Rows;
        // In the coordinates of the window, from its centre.
        private static readonly Vector2 Centre = new Vector2(439f, -45f), Size = new Vector2(832f, 754f), Grid = new Vector2(439f, -32f), Pager = new Vector2(737f, -381f);
        private const float StepX = 198f, StepY = 192f, IconUp = 24f;

        // The orange ribbon over the middle column and the paper of that column, as they lie in the drawing of the window.
        private static readonly Rect Ribbon = new Rect(204f, 332f, 469f, 32f), Middle = new Rect(230f, -300f, 420f, 560f);
        private const float RibbonEnd = 24f;

        private class Pad
        {
            internal SkillTreePadHandle Handle;
            internal Transform Box;
            internal GameObject Card;
            internal List<GameObject> Own = new List<GameObject>(), Names = new List<GameObject>();
            internal List<NewSkill> Skills = new List<NewSkill>();
            internal List<TextMeshProUGUI> Words = new List<TextMeshProUGUI>();
            internal int Pages { get { return 1 + (Own.Count + PerPage - 1) / PerPage; } }
        }

        private static readonly List<Pad> Pads = new List<Pad>();
        private static SkillTreeInventoryPanelHandle _panel;
        private static GameObject _pager, _title;
        private static TextMeshProUGUI _number, _titleText;
        private static int _page, _shownPage = -1, _shownJob = -1;
        private static float _turned, _nextWords;
        private static bool _failed;

        internal static void Build(InventoryHandle bag)
        {
            try
            {
                if (_panel != null && _pager != null && ReferenceEquals(_panel, bag.skillTreeInventoryPanelHandle)) { _shownPage = -1; return; }
                _failed = false;
                _panel = bag.skillTreeInventoryPanelHandle;
                _page = 0;
                _shownPage = _shownJob = -1;
                _groups = null;
                Pads.Clear();
                Transform window = _panel.advancedTierGateCg.transform.parent;
                Color paper;
                Sprite ribbon;
                Drawing(window, out paper, out ribbon);
                foreach (SkillTreePadHandle handle in _panel.skillTreePadHandles) { Add(handle, window, paper, ribbon); }
                _title = Text(_panel.advancedTierText, window, "EW_PageTitle", 0f);
                _titleText = _title.GetComponent<TextMeshProUGUI>();
                var at = (RectTransform)_title.transform;
                at.anchoredPosition = ((RectTransform)_panel.advancedTierText.transform).anchoredPosition;
                MakePager(window);
                Plugin.Log.LogInfo("Страницы новых навыков: " + string.Join(", ", Pads.Select(p => p.Handle.skillTreeType + " – " + p.Own.Count + " на " + (p.Pages - 1)).ToArray()));
            }
            catch (Exception e) { Fail(e); }
        }

        private static void Fail(Exception e)
        {
            _failed = true;
            Plugin.Log.LogError("Страницы навыков не работают: " + e);
        }

        private static void Add(SkillTreePadHandle handle, Transform window, Color paper, Sprite ribbon)
        {
            List<AbilityNodeHandle> own = NewSkills.All.Where(s => s.Job == handle.skillTreeType).Select(s => handle.skillHandles.Find(h => h != null && h.abilityKey == s.Key)).Where(h => h != null).ToList();
            if (own.Count == 0) { return; }
            var pad = new Pad { Handle = handle, Box = own[0].transform.parent };
            // The nodes lie in a box with a corner of its own; both places are measured from the same window.
            Vector2 corner = pad.Box.InverseTransformPoint(window.TransformPoint(Vector3.zero));
            pad.Card = Plate("EW_Page", pad.Box, Centre + corner, Size, paper); // the whole width of the three columns
            if (ribbon != null)
            {
                Image across = Plate("Ribbon", pad.Card.transform, new Vector2(0f, Ribbon.center.y - Centre.y), new Vector2(Size.x + 2f, Ribbon.height), Color.white).GetComponent<Image>();
                across.sprite = ribbon;
                across.type = Image.Type.Sliced;
            }
            pad.Card.transform.SetAsFirstSibling(); // over the lines of the tree, under the icons
            for (int i = 0; i < own.Count; i++)
            {
                Vector2 place = Grid + corner + Cell(i % PerPage);
                ((RectTransform)own[i].transform).anchoredPosition = place + new Vector2(0f, IconUp);
                NewSkill skill = NewSkills.All.First(s => s.Key == own[i].abilityKey);
                GameObject name = Text(_panel.remainPointText, pad.Box, skill.Key + "_name", 20f);
                pad.Skills.Add(skill);
                pad.Words.Add(name.GetComponent<TextMeshProUGUI>());
                var r = (RectTransform)name.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(StepX - 8f, 56f);
                r.anchoredPosition = place + new Vector2(0f, IconUp - 36f - 34f);
                pad.Own.Add(own[i].gameObject);
                pad.Names.Add(name);
            }
            Pads.Add(pad);
        }

        internal static Vector2 Cell(int i) { return new Vector2((i % Columns - (Columns - 1) / 2f) * StepX, ((Rows - 1) / 2f - i / Columns) * StepY); }

        private static GameObject Text(TextMeshProUGUI like, Transform parent, string name, float size)
        {
            GameObject o = UnityEngine.Object.Instantiate(like.gameObject, parent, false);
            o.name = name;
            TextMeshProUGUI t = o.GetComponent<TextMeshProUGUI>();
            t.raycastTarget = false;
            if (size > 0f)
            {
                t.enableAutoSizing = false;
                t.fontSize = size;
                t.alignment = TextAlignmentOptions.Top;
                t.enableWordWrapping = true;
                t.overflowMode = TextOverflowModes.Overflow;
            }
            o.SetActive(true);
            return o;
        }

        private static GameObject Plate(string name, Transform parent, Vector2 at, Vector2 size, Color color)
        {
            var o = new GameObject(name, typeof(RectTransform), typeof(Image));
            o.layer = parent.gameObject.layer;
            o.transform.SetParent(parent, false);
            var r = (RectTransform)o.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = at;
            Image i = o.GetComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            return o;
        }

        private static void MakePager(Transform window)
        {
            _pager = new GameObject("EW_Pager", typeof(RectTransform));
            _pager.layer = window.gameObject.layer;
            _pager.transform.SetParent(window, false);
            var r = (RectTransform)_pager.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(180f, 48f);
            r.anchoredPosition = Pager;
            _pager.transform.SetAsLastSibling(); // also over the locks of the columns
            Arrow("<", -62f, -1);
            Arrow(">", 62f, 1);
            GameObject number = Text(_panel.remainPointText, _pager.transform, "Number", 26f);
            _number = number.GetComponent<TextMeshProUGUI>();
            _number.alignment = TextAlignmentOptions.Center;
            _number.enableWordWrapping = false;
            Fill(number, new Vector2(80f, 44f));
        }

        private static void Fill(GameObject o, Vector2 size)
        {
            var r = (RectTransform)o.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = Vector2.zero;
        }

        private static readonly Color Wood = new Color32(92, 58, 38, 255), Edge = new Color32(44, 27, 20, 255), Light = new Color32(246, 222, 174, 255);

        private static void Arrow(string sign, float x, int step)
        {
            GameObject edge = Plate("Arrow" + sign, _pager.transform, new Vector2(x, 0f), new Vector2(46f, 46f), Edge), wood = Plate("Wood", edge.transform, Vector2.zero, new Vector2(40f, 40f), Color.white);
            Image face = wood.GetComponent<Image>();
            face.raycastTarget = true;
            Button b = wood.AddComponent<Button>();
            b.targetGraphic = face;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock c = b.colors;
            c.normalColor = c.selectedColor = Wood;
            c.highlightedColor = Wood * 1.35f;
            c.pressedColor = Wood * 0.8f;
            c.disabledColor = new Color(Wood.r, Wood.g, Wood.b, 0.35f);
            c.fadeDuration = 0.05f;
            b.colors = c;
            b.onClick.AddListener(() => Turn(step));
            GameObject mark = Text(_panel.remainPointText, wood.transform, "Sign", 30f);
            TextMeshProUGUI t = mark.GetComponent<TextMeshProUGUI>();
            t.text = sign;
            t.color = Light;
            t.alignment = TextAlignmentOptions.Center;
            Fill(mark, new Vector2(40f, 40f));
        }

        private static Pad Now { get { return _panel == null ? null : Pads.Find(p => p.Handle != null && p.Handle.skillTreeType == _panel.skillTreePadIndex); } }

        private static void Turn(int step)
        {
            Pad pad = Now;
            if (pad == null) { return; }
            _page = Turned(_page, step, pad.Pages);
            _turned = Time.unscaledTime;
        }

        internal static int Turned(int page, int step, int pages) { return ((page + step) % pages + pages) % pages; }

        internal static void Tick()
        {
            if (_failed || _panel == null || _pager == null) { return; }
            try
            {
                if (!Open) { return; }
                Pad pad = Now;
                if (_pager.activeSelf != (pad != null)) { _pager.SetActive(pad != null); }
                if (pad == null) { return; }
                Wheel(pad);
                int page = Mathf.Min(_page, pad.Pages - 1);
                if (page > 0 && Time.unscaledTime >= _nextWords) { _nextWords = Time.unscaledTime + 0.1f; Locked(); Prices(pad, page); }
                if (page == _shownPage && _shownJob == _panel.skillTreePadIndex) { return; }
                _nextWords = 0f;
                _shownPage = _page = page;
                _shownJob = _panel.skillTreePadIndex;
                Show(pad, page);
            }
            catch (Exception e) { Fail(e); }
        }

        // Under every icon: what the next level costs.
        private static void Prices(Pad pad, int page)
        {
            for (int i = (page - 1) * PerPage; i < pad.Skills.Count && i < page * PerPage; i++)
            {
                NewSkill skill = pad.Skills[i];
                SkillNodeContext node = pad.Handle.skillNodeContexts.Find(n => n.skillName == skill.Key);
                string text = Label(skill, node == null ? 0 : node.level);
                if (pad.Words[i].text != text) { pad.Words[i].text = text; }
            }
        }

        internal static string Label(NewSkill skill, int level)
        {
            string price = level >= NewSkills.Price.Length ? "Max level" : "Cost: " + NewSkills.Price[level];
            return skill.Title + "\n<size=75%>" + (skill.Passive ? "Passive  " : "") + "<color=#9BD46A>" + price + "</color></size>";
        }

        // The window is never switched off, it only turns transparent.
        private static CanvasGroup[] _groups;

        private static bool Open
        {
            get
            {
                if (!_pager.transform.parent.gameObject.activeInHierarchy) { return false; }
                if (_groups == null || _groups.Length == 0 || _groups[0] == null) { _groups = _pager.transform.parent.GetComponentsInParent<CanvasGroup>(true); }
                foreach (CanvasGroup g in _groups) { if (g != null && g.alpha < 0.01f) { return false; } }
                return true;
            }
        }

        private static void Wheel(Pad pad)
        {
            float wheel = Input.mouseScrollDelta.y;
            if (wheel == 0f || Time.unscaledTime - _turned < 0.2f || !pad.Box.gameObject.activeInHierarchy) { return; }
            var area = (RectTransform)pad.Card.transform;
            if (area.GetComponentsInParent<CanvasGroup>(true).Any(g => g.alpha < 0.5f)) { return; } // another tab of the window
            Canvas canvas = pad.Box.GetComponentInParent<Canvas>();
            if (canvas == null || !RectTransformUtility.RectangleContainsScreenPoint(area, Input.mousePosition, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera)) { return; }
            Turn(wheel < 0f ? 1 : -1);
        }

        private static void Show(Pad pad, int page)
        {
            bool tree = page == 0;
            pad.Card.SetActive(!tree);
            foreach (AbilityNodeHandle h in pad.Handle.skillHandles) { if (h != null && !pad.Own.Contains(h.gameObject)) { h.gameObject.SetActive(tree); } }
            for (int i = 0; i < pad.Own.Count; i++)
            {
                bool here = !tree && i / PerPage == page - 1;
                pad.Own[i].SetActive(here);
                pad.Names[i].SetActive(here);
            }
            foreach (Component c in new Component[] { _panel.basicTierText, _panel.advancedTierText, _panel.finisherTierText, _panel.advancedTierGateCg, _panel.finisherTierGateCg }) { if (c != null) { c.gameObject.SetActive(tree); } }
            _title.SetActive(!tree);
            _number.text = (page + 1) + "/" + pad.Pages;
        }

        // The lock of the middle column holds for the new skills too; its picture would lie across the page, so it says it in words.
        private static void Locked()
        {
            bool locked = _panel.advancedTierGateCg.alpha > 0.5f;
            string text = locked && _panel.advancedTierLimitText != null ? _panel.advancedTierLimitText.text.Replace("\n", " ") : "New Skills";
            if (_titleText.text != text) { _titleText.text = text; }
        }

        // --- the colour of the paper under the tree ---

        private static void Drawing(Transform window, out Color paper, out Sprite ribbon)
        {
            paper = new Color32(84, 57, 31, 255);
            ribbon = null;
            try
            {
                Transform back = window.Find("大底框");
                Image image = back == null ? null : back.GetComponent<Image>();
                if (image == null || image.sprite == null) { return; }
                Color[] pixels;
                int w, h;
                NewSkills.Read(image.sprite, out pixels, out w, out h);
                Vector2 size = image.sprite.rect.size, cut = image.sprite.packed ? image.sprite.textureRectOffset : Vector2.zero;
                RectInt at = Pixels(Middle, size, cut);
                Color found;
                if (Most(pixels, w, h, at.x, at.y, at.width, at.height, out found)) { paper = found * image.color; paper.a = 1f; }
                at = Pixels(Ribbon, size, cut);
                if (at.x < 0 || at.y < 0 || at.xMax > w || at.yMax > h) { return; }
                var part = new Color[at.width * at.height];
                for (int y = 0; y < at.height; y++) { Array.Copy(pixels, (at.y + y) * w + at.x, part, y * at.width, at.width); }
                float k = size.x / 1920f;
                var t = new Texture2D(at.width, at.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "EW_Ribbon", hideFlags = HideFlags.DontUnloadUnusedAsset };
                t.SetPixels(part);
                t.Apply(false, false);
                ribbon = Sprite.Create(t, new Rect(0f, 0f, at.width, at.height), new Vector2(0.5f, 0.5f), 100f * k, 0, SpriteMeshType.FullRect, new Vector4(RibbonEnd * k, 0f, RibbonEnd * k, 0f));
                ribbon.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Рисунок страницы навыков взят запасной: " + e.Message); }
        }

        // From the coordinates of the window to those of its drawing.
        internal static RectInt Pixels(Rect r, Vector2 size, Vector2 cut)
        {
            return new RectInt(Mathf.RoundToInt((r.x + 960f) / 1920f * size.x - cut.x), Mathf.RoundToInt((r.y + 540f) / 1080f * size.y - cut.y), Mathf.RoundToInt(r.width / 1920f * size.x), Mathf.RoundToInt(r.height / 1080f * size.y));
        }

        // The commonest colour of a part of the picture.
        internal static bool Most(Color[] pixels, int w, int h, int x0, int y0, int width, int height, out Color most)
        {
            var count = new Dictionary<int, int>();
            most = Color.clear;
            int best = 0, bestKey = 0;
            for (int y = Math.Max(0, y0); y < Math.Min(h, y0 + height); y++)
            {
                for (int x = Math.Max(0, x0); x < Math.Min(w, x0 + width); x++)
                {
                    Color c = pixels[y * w + x];
                    if (c.a < 0.9f) { continue; }
                    int key = ((int)(c.r * 255f + 0.5f) << 16) | ((int)(c.g * 255f + 0.5f) << 8) | (int)(c.b * 255f + 0.5f), n;
                    count.TryGetValue(key, out n);
                    count[key] = ++n;
                    if (n > best) { best = n; bestKey = key; }
                }
            }
            if (best == 0) { return false; }
            most = new Color((bestKey >> 16) / 255f, (bestKey >> 8 & 255) / 255f, (bestKey & 255) / 255f, 1f);
            return true;
        }
    }

    // The game tells the price of a level only in a hint over the icon. Here it stands beside every level, for the game's skills too.
    [HarmonyPatch(typeof(UpdateSkillTreePanelAppearanceSub), "UpdateSkillTreeAppearance")]
    internal static class LevelPrices
    {
        private static bool _failed;

        private static void Postfix(InventoryHandle handle)
        {
            if (_failed) { return; }
            try
            {
                SkillTreeInventoryPanelHandle panel = handle.skillTreeInventoryPanelHandle;
                PlayerProfileCmpt profile = NewSkillProgress.Profile;
                if (profile == null || panel.informationHandle == null || string.IsNullOrEmpty(panel.informationContext.skillName)) { return; }
                Dictionary<string, AbilityProgressionDefinition> defs = ExtraSkills.Defs(profile, panel.skillTreePadIndex);
                AbilityProgressionDefinition def;
                if (defs == null || !defs.TryGetValue(panel.informationContext.skillName, out def)) { return; }
                List<SkillDescribeHandle> levels = panel.informationHandle.skillsDescribeHandles;
                for (int i = 0; i < levels.Count && i < def.MaxLevel; i++)
                {
                    int price = def.GetUpgradeCostAtLevel(i + 1);
                    if (levels[i] != null && levels[i].cost != null && price > 0 && levels[i].cost.text.StartsWith("CD:")) { levels[i].cost.text = "<color=#9BD46A>Cost:" + price + "</color> " + levels[i].cost.text; }
                }
            }
            catch (Exception e) { _failed = true; Plugin.Log.LogWarning("Цены уровней не показаны: " + e.Message); }
        }
    }

    // With more skills to learn, the list that opens over a button could grow past the top of the screen: it gets smaller instead.
    // Rows beyond the nine ready ones also have to be told whether the window is open, or they do not take clicks.
    [HarmonyPatch(typeof(InventoryControllerSub), "RebuildBindingOptionsForPage")]
    internal static class LongChoice
    {
        internal const int Fits = 15;

        private static void Postfix(EntityCollector<InventoryHandle, UiDisplayCmpt> ____inventoryCollector)
        {
            try
            {
                InventoryHandle bag = ____inventoryCollector.T1List[0];
                foreach (SkillBindingAssetHandle slot in bag.skillTreeInventoryPanelHandle.skillBindingHandles)
                {
                    if (slot == null || slot.slotRect == null) { continue; }
                    float k = Scale(slot.skillContexts.Count);
                    slot.slotRect.localScale = new Vector3(k, k, 1f);
                    for (int i = 9; i < slot.skillHandles.Count; i++)
                    {
                        NekokoButtonHandle row = slot.skillHandles[i];
                        if (row == null || row.ui == null || bag.buttonHandles.Contains(row)) { continue; }
                        NekokoUiFunc.SetWorkButtonHandle(row);
                        row.ui.isWork = bag.lastWorkState;
                        bag.buttonHandles.Add(row);
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Список навыков кнопки: " + e.Message); }
        }

        internal static float Scale(int rows) { return rows <= Fits ? 1f : Mathf.Max(0.45f, (float)Fits / rows); }
    }
}
