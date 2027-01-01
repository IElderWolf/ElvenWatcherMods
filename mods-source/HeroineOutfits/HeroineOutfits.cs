using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Battlefield.Appearance;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using LDHandle;
using Loader;
using UnityEngine;

[assembly: AssemblyVersion("1.3.0.0")]

namespace HeroineOutfits
{
    // Outfits for the pixel-art heroine: a file outfits\<name>.outfit, or a folder outfits\<name>\ with <texture name>.png files.
    // Each picture replaces the game's sheet of the same name and size.
    // The picture is copied into the live texture, so animations, sprites and the game's files stay untouched.
    [BepInPlugin("user.elvenwatcher.heroineoutfits", "Elven Watcher Heroine Outfits", "1.3.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static Plugin Instance;

        private ConfigEntry<string> _outfit, _hair;
        private ConfigEntry<KeyCode> _key;
        private ConfigEntry<bool> _export;
        private string _root, _toast;
        private float _toastUntil, _nextSearch;
        private SpriteRenderer _player;
        private Texture2D _lastSeen;
        private bool _exporting;
        private Dictionary<string, byte[]> _sheets = new Dictionary<string, byte[]>();
        private Coroutine _dressing;
        private readonly Dictionary<Texture2D, Texture2D> _originals = new Dictionary<Texture2D, Texture2D>();
        private readonly HashSet<string> _exported = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            _root = Path.GetDirectoryName(Info.Location);
            _outfit = Config.Bind("General", "Outfit", "", "Выбранный наряд (имя папки в outfits). Пусто = обычный.");
            _hair = Config.Bind("General", "Hair", "", "Цвет волос. Пусто = обычный.");
            _key = Config.Bind("General", "ToggleKey", KeyCode.F11, "Следующий наряд. Вместе с Shift - следующий цвет волос.");
            _export = Config.Bind("Export", "SaveOriginals", false, "Один раз сохранить исходные спрайты героини в папку originals.");
            new Harmony("user.elvenwatcher.heroineoutfits").CreateClassProcessor(typeof(AfterAnimationsLoaded)).Patch();
            Log.LogInfo("Готово. Нарядов найдено: " + Names(_root).Count);
        }

        internal static List<string> Names(string root)
        {
            string dir = Path.Combine(root, "outfits");
            if (!Directory.Exists(dir)) { return new List<string>(); }
            return Directory.GetFiles(dir, "*.outfit").Select(Path.GetFileNameWithoutExtension)
                .Concat(Directory.GetDirectories(dir).Where(d => Directory.GetFiles(d, "*.png").Length > 0).Select(Path.GetFileName))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Place).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static readonly string[] Order =
        {
            "Боевая", "Багровая", "Чёрная", "Золотая", "Императрица", "Кровавая роза", "Вампир",
            "Паладин", "Пламя", "Тень", "Сапфир", "Аметист", "Ледяная", "Сакура"
        };

        private static int Place(string name)
        {
            int i = Array.IndexOf(Order, name);
            return i < 0 ? Order.Length : i;
        }

        // All pictures of an outfit: sheet name -> PNG bytes.
        internal static Dictionary<string, byte[]> Read(string root, string outfit)
        {
            var sheets = new Dictionary<string, byte[]>();
            if (string.IsNullOrEmpty(outfit)) { return sheets; }
            string path = Path.Combine(Path.Combine(root, "outfits"), outfit);
            if (File.Exists(path + ".outfit")) { using (Stream file = File.OpenRead(path + ".outfit")) { ReadPack(file, sheets); } }
            if (Directory.Exists(path))
            {
                foreach (string file in Directory.GetFiles(path, "*.png")) { sheets[Path.GetFileNameWithoutExtension(file)] = File.ReadAllBytes(file); }
            }
            return sheets;
        }

        // "" is the game's own look; after the last outfit the list starts over.
        internal static string Next(List<string> names, string current)
        {
            int i = names.FindIndex(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase));
            return i + 1 < names.Count ? names[i + 1] : "";
        }

        internal static bool IsHeroine(string texture)
        {
            return Regex.IsMatch(texture ?? "", @"lina|player|warrior|archer|wizard|shooter|magician|主角", RegexOptions.IgnoreCase);
        }

        internal static string SafeName(string name)
        {
            return string.Concat(name.Select(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 || "\\/:*?\"<>|".IndexOf(c) >= 0 ? '_' : c).ToArray());
        }

        internal void OnAnimationsLoaded()
        {
            ApplyEverywhere();
            if (_export.Value && !File.Exists(Path.Combine(_root, "originals", "done.txt"))) { StartCoroutine(Export()); }
        }

        private void Update()
        {
            if (UnityInput.Current.GetKeyDown(_key.Value))
            {
                if (UnityInput.Current.GetKey(KeyCode.LeftShift) || UnityInput.Current.GetKey(KeyCode.RightShift))
                {
                    WearHair(Next(HairColour.All.Select(h => h.Name).ToList(), _hair.Value));
                    Say("Наряд: " + Current());
                    return;
                }
                List<string> names = Names(_root);
                if (names.Count == 0) { Say("Нарядов пока нет"); }
                else
                {
                    Wear(Next(names, _outfit.Value));
                    Say("Наряд: " + Current());
                }
            }
            Watch();
        }

        private void Wear(string name)
        {
            _outfit.Value = name;
            _lastSeen = null;
            ApplyEverywhere();
        }

        internal static void ReadPack(Stream stream, Dictionary<string, byte[]> sheets)
        {
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "EWO1") { throw new InvalidDataException("это не файл наряда"); }
                for (int left = reader.ReadInt32(); left > 0; left--)
                {
                    string name = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                    sheets[name] = reader.ReadBytes(reader.ReadInt32());
                }
            }
        }

        private Dictionary<string, byte[]> _masks;

        // For every sheet: red = which of the five hair shades a pixel is (0 = not hair), green = how strongly it shows through a glow.
        private Dictionary<string, byte[]> Masks
        {
            get
            {
                if (_masks == null)
                {
                    _masks = new Dictionary<string, byte[]>();
                    try { using (Stream s = typeof(Plugin).Assembly.GetManifestResourceStream("hair.masks")) { ReadPack(s, _masks); } }
                    catch (Exception e) { Log.LogError("Маски волос не читаются: " + e.Message); }
                }
                return _masks;
            }
        }

        private void WearHair(string name)
        {
            _hair.Value = name;
            foreach (Texture2D t in _previews.Values) { if (t != null) { Destroy(t); } }
            _previews.Clear();
            Wear(_outfit.Value);
        }

        // ---- Picker for the F8 menu of Elven Watcher Tweaks, which finds these two methods by name ----

        private const int FrameW = 48, FrameH = 64, Frames = 8, Columns = 5;
        private List<string> _pickerNames;
        private readonly Dictionary<string, Texture2D> _previews = new Dictionary<string, Texture2D>();
        private GUIStyle _caption, _captionOn;
        private GUISkin _captionSkin;

        public static string Current()
        {
            if (Instance == null) { return ""; }
            string look = Instance._outfit.Value == "" ? "Обычный" : Instance._outfit.Value;
            HairColour hair = HairColour.Find(Instance._hair.Value);
            return hair == null ? look : look + ", волосы " + hair.Name.ToLowerInvariant();
        }

        public static void DrawPicker() { if (Instance != null) { Instance.Picker(); } }

        private void Picker()
        {
            if (_pickerNames == null) { _pickerNames = Names(_root); _pickerNames.Insert(0, ""); }
            GUIStyle mark = GUI.skin.FindStyle("selected"); // present when the game-style skin is on
            if (_caption == null || _captionSkin != GUI.skin)
            {
                _captionSkin = GUI.skin;
                _caption = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, fontSize = mark != null ? 12 : 11 };
                _captionOn = new GUIStyle(_caption);
                if (mark != null) { _captionOn.normal.textColor = mark.normal.textColor; }
            }
            int frame = (int)(Time.unscaledTime * 8f) % Frames;
            Color old = GUI.backgroundColor;
            for (int i = 0; i < _pickerNames.Count; i += Columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + Columns; j++)
                {
                    Rect card = GUILayoutUtility.GetRect(108f, 158f, GUILayout.Width(108f), GUILayout.Height(158f));
                    if (j >= _pickerNames.Count) { continue; }
                    string name = _pickerNames[j];
                    bool worn = string.Equals(name, _outfit.Value, StringComparison.OrdinalIgnoreCase);
                    GUI.backgroundColor = worn && mark == null ? new Color(1f, 0.78f, 0.25f) : old;
                    if (GUI.Button(card, GUIContent.none, worn && mark != null ? mark : GUI.skin.button) && !worn) { Wear(name); }
                    Texture2D strip = Preview(name);
                    if (strip != null) { GUI.DrawTextureWithTexCoords(new Rect(card.x + 6f, card.y + 4f, FrameW * 2f, FrameH * 2f), strip, new Rect((float)frame / Frames, 0f, 1f / Frames, 1f)); }
                    GUI.Label(new Rect(card.x, card.y + 133f, card.width, 22f), name == "" ? "Обычный" : name, worn ? _captionOn : _caption);
                }
                GUILayout.EndHorizontal();
            }
            GUI.backgroundColor = old;
            GUILayout.Label("Цвет волос");
            const int perRow = 6;
            for (int i = 0; i <= HairColour.All.Length; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < i + perRow; j++)
                {
                    Rect cell = GUILayoutUtility.GetRect(90f, 28f, GUILayout.Width(90f), GUILayout.Height(28f));
                    if (j > HairColour.All.Length) { continue; }
                    HairColour hair = j == 0 ? null : HairColour.All[j - 1];
                    string name = hair == null ? "" : hair.Name;
                    bool worn = name == _hair.Value;
                    GUI.backgroundColor = worn && mark == null ? new Color(1f, 0.78f, 0.25f) : old;
                    if (GUI.Button(cell, GUIContent.none, worn && mark != null ? mark : GUI.skin.button) && !worn) { WearHair(name); }
                    Color tint = GUI.color;
                    GUI.color = hair == null ? HairColour.Original[1] : hair.Shades[1];
                    GUI.DrawTexture(new Rect(cell.x + 4f, cell.y + 5f, 9f, 18f), Texture2D.whiteTexture);
                    GUI.color = hair == null ? HairColour.Original[2] : hair.Shades[2];
                    GUI.DrawTexture(new Rect(cell.x + 13f, cell.y + 5f, 5f, 18f), Texture2D.whiteTexture);
                    GUI.color = tint;
                    GUI.Label(new Rect(cell.x + 18f, cell.y + 3f, cell.width - 18f, 22f), hair == null ? "Обычные" : hair.Name, worn ? _captionOn : _caption);
                }
                GUILayout.EndHorizontal();
            }
            GUI.backgroundColor = old;
            if (GUILayout.Button("Случайный образ"))
            {
                string[] looks = _pickerNames.Where(n => n != _outfit.Value).ToArray();
                if (looks.Length > 0) { _outfit.Value = looks[UnityEngine.Random.Range(0, looks.Length)]; }
                int pick = UnityEngine.Random.Range(0, HairColour.All.Length + 1);
                WearHair(pick == 0 ? "" : HairColour.All[pick - 1].Name);
            }
        }

        private Texture2D Preview(string name)
        {
            Texture2D t;
            if (_previews.TryGetValue(name, out t)) { return t; }
            try
            {
                byte[] png = ReadPreview(_root, name);
                if (png != null)
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                    t.LoadImage(png);
                    HairColour hair = HairColour.Find(_hair.Value);
                    byte[] mask;
                    if (hair != null && Masks.TryGetValue(PreviewKey, out mask))
                    {
                        Color32[] pixels = t.GetPixels32();
                        Dye(pixels, mask, t.width, t.height, hair);
                        var dyed = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                        dyed.SetPixels32(pixels);
                        dyed.Apply();
                        Destroy(t);
                        t = dyed;
                    }
                }
            }
            catch (Exception e) { Log.LogWarning("Нет картинки для наряда " + name + ": " + e.Message); }
            _previews[name] = t;
            return t;
        }

        // The preview is the first picture in a file, so the other megabytes are not read.
        internal static byte[] ReadPreview(string root, string name)
        {
            if (name == "")
            {
                using (Stream s = typeof(Plugin).Assembly.GetManifestResourceStream("original.png"))
                {
                    if (s == null) { return null; }
                    var bytes = new byte[s.Length];
                    for (int got = 0, n; got < bytes.Length && (n = s.Read(bytes, got, bytes.Length - got)) > 0; got += n) { }
                    return bytes;
                }
            }
            string file = Path.Combine(Path.Combine(root, "outfits"), name + ".outfit");
            if (!File.Exists(file)) { return null; }
            using (var reader = new BinaryReader(File.OpenRead(file), Encoding.UTF8))
            {
                reader.ReadBytes(8);
                string first = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                return first == PreviewKey ? reader.ReadBytes(reader.ReadInt32()) : null;
            }
        }

        private const string PreviewKey = "#preview";

        // Catches the sheets the game loads later than the rest, as soon as the heroine shows them.
        private void Watch()
        {
            if (_player == null)
            {
                if (Time.unscaledTime < _nextSearch) { return; }
                _nextSearch = Time.unscaledTime + 1f;
                Component token = (Component)FindObjectOfType<PlayerTokenCmpt>() ?? FindObjectOfType<TownPlayerTokenCmpt>();
                if (token == null) { token = FindObjectOfType<TownPlayerTokenCmpt>(); }
                GolemAppearanceCmpt look = token != null ? token.GetComponent<GolemAppearanceCmpt>() : null;
                _player = look != null ? look.spriteRenderer : null;
                if (_player == null) { return; }
            }
            Sprite sprite = _player.sprite;
            if (sprite == null) { return; }
            Texture2D sheet = sprite.texture;
            if (sheet == null || ReferenceEquals(sheet, _lastSeen)) { return; }
            _lastSeen = sheet;
            if (!_applied.Contains(sheet)) { Apply(sheet); }
        }

        private readonly HashSet<Texture2D> _applied = new HashSet<Texture2D>();

        private void ApplyEverywhere()
        {
            try { _sheets = Read(_root, _outfit.Value); }
            catch (Exception e) { _sheets = new Dictionary<string, byte[]>(); Log.LogError("Наряд " + _outfit.Value + " не читается: " + e.Message); }
            _applied.Clear();
            if (_dressing != null) { StopCoroutine(_dressing); }
            _dressing = StartCoroutine(Dress());
        }

        // One sheet per frame, so that the game does not freeze. The sheet on screen comes first, through Watch.
        private IEnumerator Dress()
        {
            foreach (Texture2D gone in _originals.Keys.Where(t => t == null).ToList()) { Destroy(_originals[gone]); _originals.Remove(gone); }
            var all = new HashSet<Texture2D>(_originals.Keys);
            bool hair = HairColour.Find(_hair.Value) != null;
            if (_sheets.Count > 0 || hair)
            {
                foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
                {
                    if ((_sheets.ContainsKey(SafeName(t.name)) || hair && Masks.ContainsKey(SafeName(t.name))) && !_originals.ContainsValue(t)) { all.Add(t); }
                }
            }
            int done = 0;
            foreach (Texture2D t in all)
            {
                if (t == null || _applied.Contains(t)) { continue; }
                Apply(t);
                done++;
                yield return null;
            }
            Log.LogInfo("Наряд: " + Current() + ", листов обновлено: " + done);
        }

        private void Apply(Texture2D live)
        {
            _applied.Add(live);
            byte[] png, mask = null;
            HairColour hair = HairColour.Find(_hair.Value);
            bool dress = _sheets.TryGetValue(SafeName(live.name), out png);
            bool dye = hair != null && Masks.TryGetValue(SafeName(live.name), out mask);
            Texture2D original;
            bool known = _originals.TryGetValue(live, out original);
            if (!dress && !dye)
            {
                if (known) { CopyInto(original, live); }
                return;
            }
            Texture2D ready = null;
            try
            {
                Color32[] pixels = dress ? Decode(png, live.width, live.height) : Readback(known ? original : live);
                if (pixels == null)
                {
                    // Another texture that merely shares the name.
                    Log.LogWarning(live.name + " " + live.width + "x" + live.height + ": размер не тот, что в наряде, пропускаю.");
                    if (known) { CopyInto(original, live); }
                    return;
                }
                if (dye) { Dye(pixels, mask, live.width, live.height, hair); }
                ready = Like(live, pixels);
                if (!known)
                {
                    original = new Texture2D(live.width, live.height, live.format, live.mipmapCount > 1) { name = live.name + " (original)", hideFlags = HideFlags.HideAndDontSave };
                    original.Apply(false, true); // only the copy in video memory is needed
                    CopyInto(live, original);
                    _originals[live] = original;
                }
                CopyInto(ready, live);
            }
            catch (Exception e) { Log.LogError("Наряд для " + live.name + " (" + live.format + ") не применился: " + e.Message); }
            finally { if (ready != null) { Destroy(ready); } }
        }

        // Null when the picture has another size.
        private static Color32[] Decode(byte[] png, int width, int height)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!picture.LoadImage(png)) { throw new InvalidDataException("не PNG"); }
                return picture.width == width && picture.height == height ? picture.GetPixels32() : null;
            }
            finally { Destroy(picture); }
        }

        // The game keeps its sheets in video memory only.
        private static Color32[] Readback(Texture2D source)
        {
            RenderTexture before = RenderTexture.active, canvas = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(source, canvas);
                RenderTexture.active = canvas;
                copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(canvas);
                if (copy != null) { Destroy(copy); }
            }
        }

        private static void Dye(Color32[] pixels, byte[] mask, int width, int height, HairColour hair)
        {
            Color32[] m = Decode(mask, width, height);
            if (m != null) { Tint(pixels, m, hair); }
        }

        internal static void Tint(Color32[] pixels, Color32[] mask, HairColour hair)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                int shade = mask[i].r;
                if (shade < 1 || shade > 5) { continue; }
                Color32 from = HairColour.Original[shade - 1], to = hair.Shades[shade - 1], p = pixels[i];
                int k = mask[i].g;
                p.r = Shift(p.r, to.r - from.r, k);
                p.g = Shift(p.g, to.g - from.g, k);
                p.b = Shift(p.b, to.b - from.b, k);
                pixels[i] = p;
            }
        }

        private static byte Shift(byte value, int difference, int strength)
        {
            int v = value + difference * strength / 255;
            return (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
        }

        // The GPU copy needs the same format and the same number of mip levels on both sides.
        private static Texture2D Like(Texture2D live, Color32[] pixels)
        {
            bool mips = live.mipmapCount > 1;
            bool packed = live.format == TextureFormat.DXT5 || live.format == TextureFormat.DXT1;
            var t = new Texture2D(live.width, live.height, packed ? TextureFormat.RGBA32 : live.format, mips);
            t.SetPixels32(pixels);
            t.Apply(mips, false);
            if (packed) { t.Compress(true); t.Apply(false, false); }
            return t;
        }

        private static void CopyInto(Texture2D from, Texture2D to)
        {
            for (int m = 0; m < Mathf.Min(from.mipmapCount, to.mipmapCount); m++) { Graphics.CopyTexture(from, 0, m, to, 0, m); }
        }

        private IEnumerator Export()
        {
            _exporting = true;
            yield return null;
            Sprite[] sprites = Resources.FindObjectsOfTypeAll<Sprite>();
            var bySheet = new Dictionary<Texture2D, int>();
            foreach (Sprite s in sprites)
            {
                if (s == null || s.texture == null) { continue; }
                int n;
                bySheet.TryGetValue(s.texture, out n);
                bySheet[s.texture] = n + 1;
            }
            string dir = Path.Combine(_root, "originals");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, "all_sheets.txt"), bySheet.OrderBy(p => p.Key.name, StringComparer.Ordinal)
                .Select(p => p.Key.name + "\t" + p.Key.width + "x" + p.Key.height + "\t" + p.Key.format + "\t" + p.Value).ToArray());
            List<Texture2D> mine = bySheet.Keys.Where(t => IsHeroine(t.name)).ToList();
            int saved = 0;
            foreach (Texture2D t in mine)
            {
                if (t != null && _exported.Add(t.name) && SaveOne(t, sprites)) { saved++; }
                yield return null;
            }
            File.WriteAllText(Path.Combine(dir, "done.txt"), saved.ToString(CultureInfo.InvariantCulture));
            _exporting = false;
            Log.LogInfo("Исходных листов сохранено: " + saved + " → " + dir);
            Say("Спрайты героини сохранены: " + saved);
        }

        private bool SaveOne(Texture2D sheet, Sprite[] sprites)
        {
            RenderTexture canvas = null, before = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                string path = Path.Combine(Path.Combine(_root, "originals"), SafeName(sheet.name));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Texture2D source;
                if (!_originals.TryGetValue(sheet, out source)) { source = sheet; }
                canvas = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(source, canvas);
                RenderTexture.active = canvas;
                copy = new Texture2D(sheet.width, sheet.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, sheet.width, sheet.height), 0, 0);
                copy.Apply();
                File.WriteAllBytes(path + ".png", copy.EncodeToPNG());
                var rows = new StringBuilder("sprite\tx\ty\tw\th\tpivotX\tpivotY\n");
                foreach (Sprite s in sprites.Where(s => s != null && s.texture == sheet).OrderBy(s => s.name, StringComparer.Ordinal))
                {
                    Rect r = s.rect;
                    rows.Append(s.name).Append('\t').Append(string.Join("\t", new[] { r.x, r.y, r.width, r.height, s.pivot.x, s.pivot.y }.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture)).ToArray())).Append('\n');
                }
                File.WriteAllText(path + ".tsv", rows.ToString());
                return true;
            }
            catch (Exception e) { Log.LogError("Не сохранился лист " + sheet.name + ": " + e.Message); return false; }
            finally
            {
                RenderTexture.active = before;
                if (canvas != null) { RenderTexture.ReleaseTemporary(canvas); }
                if (copy != null) { Destroy(copy); }
            }
        }

        private void Say(string text) { _toast = text; _toastUntil = Time.unscaledTime + 3f; }

        private void OnGUI()
        {
            if (Time.unscaledTime >= _toastUntil) { return; }
            ElvenWatcherMods.LookLink.Message(_toast, 92f);
        }
    }

    internal class HairColour
    {
        internal readonly string Name;
        internal readonly Color32[] Shades; // shine, light, middle, shadow, deep shadow

        private HairColour(string name, string shades)
        {
            Name = name;
            Shades = Parse(shades);
        }

        internal static readonly Color32[] Original = Parse("fefff3 f2dc65 d58b5d a14c53 69313a");

        internal static readonly HairColour[] All =
        {
            new HairColour("Чёрные", "b9c2d8 4a4c60 2c2d3c 1b1a26 100e16"),
            new HairColour("Каштановые", "ffe6c8 a8683c 74412a 4c2820 2c1616"),
            new HairColour("Рыжие", "fff0c0 f28a38 c4521f 842c1c 4c1818"),
            new HairColour("Алые", "ffd8d0 e23a3c a81c30 6c1028 3c0a1c"),
            new HairColour("Серебряные", "ffffff dbe2f0 9ea8c4 68708e 3e4360"),
            new HairColour("Розовые", "fff4f8 ff9cc0 d4608c 903a64 54223e"),
            new HairColour("Синие", "e4f4ff 5aa0f0 2f64bc 1f3f82 14244e"),
            new HairColour("Фиолетовые", "f6e8ff a878ec 7046b8 48287c 281648"),
            new HairColour("Бирюзовые", "e8fff8 58d8c8 2c9a98 1e6470 123a48"),
            new HairColour("Зелёные", "f4ffe0 8ccc58 4c9440 2c6038 183624"),
            new HairColour("Северное сияние", "d8fff2 70e9cf 32a8c5 6559aa 30245c"),
            new HairColour("Опаловый закат", "fff0bc ffa585 e66d9c 9154a1 47275e"),
            new HairColour("Аметистовый лёд", "f3f6ff b5b1ff 8374d7 4a478e 24204e"),
            new HairColour("Павлиньи", "e7ffd1 65dca6 188eac 3557a2 252451"),
            new HairColour("Чёрная вишня", "ffd6df c95b83 8d2459 511942 260f2b"),
        };

        internal static HairColour Find(string name) { return All.FirstOrDefault(h => h.Name == name); }

        private static Color32[] Parse(string shades)
        {
            return shades.Split(' ').Select(c => int.Parse(c, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
                .Select(c => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255)).ToArray();
        }
    }

    [HarmonyPatch(typeof(LoadAddressableAnimaSub), "AfterLoad")]
    internal static class AfterAnimationsLoaded
    {
        private static void Postfix()
        {
            try { Plugin.Instance.OnAnimationsLoaded(); }
            catch (Exception e) { Plugin.Log.LogError(e); }
        }
    }
}
