using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // A small canvas of "art pixels". Everything is drawn here in code; no picture of the game is copied.
    internal class PixelArt
    {
        internal readonly int W, H;
        internal readonly Color32[] Pixels; // top row first

        internal PixelArt(int w, int h) { W = w; H = h; Pixels = new Color32[w * h]; }

        internal static Color32 Rgb(int hex) { return new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255); }

        internal PixelArt Rect(int x, int y, int w, int h, Color32 c)
        {
            for (int j = Math.Max(0, y); j < Math.Min(H, y + h); j++) { for (int i = Math.Max(0, x); i < Math.Min(W, x + w); i++) { Pixels[j * W + i] = c; } }
            return this;
        }

        internal PixelArt Dot(int x, int y, Color32 c) { return Rect(x, y, 1, 1, c); }

        // The same dot in all four corners.
        internal PixelArt Corners(int x, int y, Color32 c) { return Dot(x, y, c).Dot(W - 1 - x, y, c).Dot(x, H - 1 - y, c).Dot(W - 1 - x, H - 1 - y, c); }

        // Black outline, a line inside it and a filled middle, with the corners cut by one pixel.
        internal static PixelArt Plate(int w, int h, Color32 light, Color32 line, Color32 fill)
        {
            var clear = new Color32(0, 0, 0, 0);
            Color32 black = Rgb(0x000000);
            return new PixelArt(w, h).Rect(0, 0, w, h, black).Rect(1, 1, w - 2, h - 2, line).Rect(1, 1, w - 2, 1, light).Rect(2, 2, w - 4, h - 4, fill)
                .Corners(0, 0, clear).Corners(1, 1, black).Corners(2, 2, line);
        }

        internal Color32[] Enlarged(int k)
        {
            var big = new Color32[W * k * H * k];
            for (int y = 0; y < H * k; y++) { for (int x = 0; x < W * k; x++) { big[(H * k - 1 - y) * W * k + x] = Pixels[y / k * W + x / k]; } }
            return big;
        }
    }

    // The look of the mod's windows, in the manner of the game: dark panels, sand-coloured frames, round yellow switches
    // and the pixel font the game already ships with.
    internal static class Look
    {
        internal const int Pixel = 2;     // one art pixel in window units
        internal const int FontSize = 12; // the grid of the game's pixel font
        internal const int TitleHeight = 28;

        internal static readonly Color32 Panel = PixelArt.Rgb(0x282424), Sand = PixelArt.Rgb(0xA0805C), Light = PixelArt.Rgb(0xD3B799), Gold = PixelArt.Rgb(0xF7C355),
            Wood = PixelArt.Rgb(0x463A2E), WoodHover = PixelArt.Rgb(0x5E4C3A), Tan = PixelArt.Rgb(0xB5926F), Ink = PixelArt.Rgb(0x1C1512), Cream = PixelArt.Rgb(0xEADFCF),
            Black = PixelArt.Rgb(0x0C0A0A), Steel = PixelArt.Rgb(0x4B6073), SteelLight = PixelArt.Rgb(0x6F8AA0), Track = PixelArt.Rgb(0x151212);

        internal static ConfigEntry<bool> Enabled;

        private static GUISkin _skin;
        private static Font _font;
        private static float _nextFontSearch;
        private static readonly List<Texture2D> Textures = new List<Texture2D>();
        private static readonly Dictionary<string, GUIStyle> Cache = new Dictionary<string, GUIStyle>();
        private static GUISkin _cacheSkin;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Interface", "GameStyle", true, Lang.T("Оформление окон мода в стиле игры."));
        }

        internal static bool On { get { return Enabled == null || Enabled.Value; } }

        // Whole steps keep the pixels square; in between (1080p) a half step is the best fit.
        internal static float Scale(int height)
        {
            if (!On) { return Mathf.Max(1f, height / 1080f * 1.25f); }
            return height >= 2100 ? 3f : height >= 1400 ? 2f : height >= 1000 ? 1.5f : 1f;
        }

        // --- pictures ---

        internal static PixelArt WindowArt()
        {
            const int w = 40, h = 40;
            PixelArt a = PixelArt.Plate(w, h, Light, Sand, Panel);
            a.Rect(2, 2, w - 4, 11, Wood).Rect(2, 13, w - 4, 1, Sand).Corners(2, 2, Sand); // title band
            // Stepped ornament in the lower corners and under the band.
            foreach (int[] d in new[] { new[] { 4, 4 }, new[] { 5, 4 }, new[] { 6, 4 }, new[] { 4, 5 }, new[] { 4, 6 }, new[] { 6, 6 }, new[] { 8, 4 }, new[] { 4, 8 } })
            {
                a.Dot(d[0], h - 1 - d[1], Sand).Dot(w - 1 - d[0], h - 1 - d[1], Sand);
                a.Dot(d[0], 11 + d[1], Sand).Dot(w - 1 - d[0], 11 + d[1], Sand);
            }
            return a;
        }

        internal static PixelArt ButtonArt(Color32 line, Color32 fill)
        {
            PixelArt a = PixelArt.Plate(14, 12, line, line, fill);
            var shade = new Color32((byte)(fill.r * 0.78f), (byte)(fill.g * 0.78f), (byte)(fill.b * 0.78f), 255);
            return a.Rect(3, 9, 8, 1, shade);
        }

        internal static PixelArt SwitchArt(bool on, bool hover)
        {
            const int s = 9;
            string[] ring = { "..ooooo..", ".o#####o.", "o#.....#o", "o#.....#o", "o#.....#o", "o#.....#o", "o#.....#o", ".o#####o.", "..ooooo.." };
            var a = new PixelArt(s + 2, 11);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    char c = ring[y][x];
                    if (c == 'o') { a.Dot(x, y + 1, PixelArt.Rgb(0x000000)); }
                    else if (c == '#') { a.Dot(x, y + 1, hover ? Gold : Tan); }
                    else if (x > 1 && x < 7 && y > 1 && y < 7) { a.Dot(x, y + 1, on && !((x == 2 || x == 6) && (y == 2 || y == 6)) ? Gold : Black); }
                }
            }
            if (on) { a.Dot(3, 4, PixelArt.Rgb(0xFFE9A8)).Dot(4, 4, PixelArt.Rgb(0xFFE9A8)).Dot(3, 5, PixelArt.Rgb(0xFFE9A8)); }
            return a;
        }

        internal static PixelArt BarArt(Color32 line, Color32 fill, int w, int h)
        {
            return new PixelArt(w, h).Rect(0, 0, w, h, PixelArt.Rgb(0x000000)).Rect(1, 1, w - 2, h - 2, line).Rect(2, 2, w - 4, h - 4, fill).Corners(0, 0, new Color32(0, 0, 0, 0));
        }

        private static Texture2D Make(PixelArt a)
        {
            var t = new Texture2D(a.W * Pixel, a.H * Pixel, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(a.Enlarged(Pixel));
            t.Apply(false, false);
            Textures.Add(t);
            return t;
        }

        // --- skin ---

        private static RectOffset Edge(int artPixels) { int e = artPixels * Pixel; return new RectOffset(e, e, e, e); }

        private static void Paint(GUIStyle s, Color32 text, Texture2D normal, Texture2D hover, Texture2D active, Texture2D on, Color32 onText)
        {
            Set(s.normal, normal, text); Set(s.hover, hover, text); Set(s.active, active, onText); Set(s.focused, normal, text);
            Set(s.onNormal, on, onText); Set(s.onHover, on, onText); Set(s.onActive, active, onText); Set(s.onFocused, on, onText);
        }

        private static void Set(GUIStyleState state, Texture2D picture, Color32 text)
        {
            state.background = picture;
            state.textColor = text;
        }

        private static void Font(GUIStyle s) { s.fontSize = FontSize; s.fontStyle = FontStyle.Normal; }

        private static GUISkin Build(GUISkin basis)
        {
            GUISkin k = UnityEngine.Object.Instantiate(basis);
            k.hideFlags = HideFlags.HideAndDontSave;
            k.name = "ElvenWatcherMods";

            Texture2D window = Make(WindowArt());
            GUIStyle w = k.window;
            Paint(w, Cream, window, window, window, window, Cream);
            w.border = new RectOffset(13 * Pixel, 13 * Pixel, 21 * Pixel, 13 * Pixel);
            w.padding = new RectOffset(14, 14, TitleHeight + 8, 14);
            w.contentOffset = new Vector2(0f, 9f - w.padding.top);
            w.alignment = TextAnchor.UpperCenter;
            w.overflow = new RectOffset();
            Font(w);

            Texture2D plain = Make(ButtonArt(Sand, Wood)), hover = Make(ButtonArt(Gold, WoodHover)), down = Make(ButtonArt(Light, Tan));
            Button(k.button, plain, hover, down);
            var selected = new GUIStyle(k.button) { name = "selected" };
            Paint(selected, Ink, Make(ButtonArt(Gold, Tan)), Make(ButtonArt(Gold, Tan)), down, down, Ink);

            Texture2D off = Make(SwitchArt(false, false)), offHover = Make(SwitchArt(false, true)), on = Make(SwitchArt(true, false));
            GUIStyle t = k.toggle;
            Paint(t, Cream, off, offHover, on, on, Gold);
            t.active.textColor = Cream;
            t.border = new RectOffset(9 * Pixel, Pixel, 11 * Pixel - 1, 0);
            t.fixedHeight = 11 * Pixel;
            t.padding = new RectOffset(22, 0, 4, 0);
            t.margin = new RectOffset(4, 4, 2, 2);
            t.overflow = new RectOffset();
            t.contentOffset = Vector2.zero;
            t.alignment = TextAnchor.UpperLeft;
            Font(t);

            Texture2D field = Make(BarArt(Sand, Black, 10, 10)), fieldOn = Make(BarArt(Gold, Black, 10, 10));
            foreach (GUIStyle f in new[] { k.textField, k.textArea })
            {
                Paint(f, Cream, field, fieldOn, fieldOn, fieldOn, Cream);
                f.focused.background = fieldOn;
                f.border = Edge(3);
                f.padding = new RectOffset(8, 8, 6, 6);
                f.overflow = new RectOffset();
                Font(f);
            }

            k.label.normal.textColor = Cream;
            k.label.padding = new RectOffset(0, 0, 3, 3);
            Font(k.label);

            Texture2D note = Make(PixelArt.Plate(14, 12, Light, Sand, Panel));
            Paint(k.box, Cream, note, note, note, note, Cream);
            k.box.border = Edge(4);
            k.box.padding = new RectOffset(8, 8, 6, 6);
            k.box.alignment = TextAnchor.MiddleCenter;
            Font(k.box);

            Texture2D rail = Make(BarArt(Sand, Track, 8, 6)), knob = Make(BarArt(Gold, Tan, 7, 9)), knobHover = Make(BarArt(Light, Gold, 7, 9));
            GUIStyle sl = k.horizontalSlider;
            Paint(sl, Cream, rail, rail, rail, rail, Cream);
            sl.border = Edge(2);
            sl.fixedHeight = 6 * Pixel;
            sl.margin = new RectOffset(4, 4, 6, 8);
            sl.padding = new RectOffset(0, 0, 0, 0);
            sl.overflow = new RectOffset();
            GUIStyle th = k.horizontalSliderThumb;
            Paint(th, Cream, knob, knobHover, knobHover, knob, Cream);
            th.border = new RectOffset();
            th.fixedWidth = 7 * Pixel;
            th.fixedHeight = 9 * Pixel;
            th.padding = new RectOffset(7, 7, 0, 0);
            th.overflow = new RectOffset(0, 0, 3, -3);

            Texture2D well = Make(new PixelArt(4, 4).Rect(0, 0, 4, 4, Track)), grip = Make(BarArt(SteelLight, Steel, 7, 10)), gripHover = Make(BarArt(Gold, Steel, 7, 10));
            GUIStyle v = k.verticalScrollbar;
            Paint(v, Cream, well, well, well, well, Cream);
            v.border = new RectOffset();
            v.fixedWidth = 7 * Pixel;
            v.margin = new RectOffset(4, 2, 2, 2);
            v.padding = new RectOffset();
            v.overflow = new RectOffset();
            GUIStyle vt = k.verticalScrollbarThumb;
            Paint(vt, Cream, grip, gripHover, gripHover, grip, Cream);
            vt.border = Edge(3);
            vt.fixedWidth = 7 * Pixel;
            vt.padding = new RectOffset(0, 0, 10, 10);
            vt.overflow = new RectOffset();

            var slot = new GUIStyle { name = "slot", border = Edge(3) };
            slot.normal.background = Make(BarArt(Sand, Black, 10, 10));
            var slotOn = new GUIStyle { name = "slotOn", border = Edge(3) };
            slotOn.normal.background = Make(BarArt(Gold, Black, 10, 10));
            k.customStyles = new[] { selected, slot, slotOn };
            k.settings.selectionColor = new Color(0.7f, 0.55f, 0.3f, 0.6f);
            k.settings.cursorColor = Gold;
            return k;
        }

        private static void Button(GUIStyle b, Texture2D plain, Texture2D hover, Texture2D down)
        {
            Paint(b, Cream, plain, hover, down, down, Ink);
            b.border = Edge(4);
            b.padding = new RectOffset(8, 8, 6, 7);
            b.margin = new RectOffset(3, 3, 3, 3);
            b.overflow = new RectOffset();
            b.alignment = TextAnchor.MiddleCenter;
            Font(b);
        }

        // Called at the start of every OnGUI that wants this look.
        internal static GUISkin Use(GUISkin current)
        {
            if (!On) { return current; }
            if (_skin == null) { _skin = Build(current); }
            if (_font == null && Time.unscaledTime >= _nextFontSearch)
            {
                _nextFontSearch = Time.unscaledTime + 3f;
                Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
                _font = fonts.FirstOrDefault(f => f.name == "zpix" && f.dynamic) ?? fonts.FirstOrDefault(f => f.name == "Galmuri11" && f.dynamic);
                if (_font != null) { _skin.font = _font; Plugin.Log.LogInfo("Шрифт окон: " + _font.name); }
            }
            if (_font != null && _font.material != null && _font.material.mainTexture != null && _font.material.mainTexture.filterMode != FilterMode.Point)
            {
                _font.material.mainTexture.filterMode = FilterMode.Point; // otherwise enlarged letters come out blurred
            }
            return _skin;
        }

        // --- helpers for the windows ---

        // A style derived from the current skin, made once per skin.
        internal static GUIStyle Style(string key, Func<GUIStyle> make)
        {
            if (_cacheSkin != GUI.skin) { Cache.Clear(); _cacheSkin = GUI.skin; }
            GUIStyle s;
            if (!Cache.TryGetValue(key, out s)) { Cache[key] = s = make(); }
            return s;
        }

        // Bold letters of a pixel font are smeared, so there the emphasis is colour.
        internal static GUIStyle Strong(string key, TextAnchor anchor, int size)
        {
            return Style(key, () =>
            {
                var s = new GUIStyle(GUI.skin.label) { alignment = anchor, clipping = TextClipping.Overflow, fontSize = On ? (size > 15 ? FontSize * 2 : FontSize) : size, fontStyle = On ? FontStyle.Normal : FontStyle.Bold };
                if (On) { s.normal.textColor = Gold; }
                return s;
            });
        }

        // A button that can be marked as chosen.
        internal static bool Button(Rect r, bool chosen)
        {
            GUIStyle mark = On ? GUI.skin.FindStyle("selected") : null;
            if (mark != null) { return GUI.Button(r, GUIContent.none, chosen ? mark : GUI.skin.button); }
            Color old = GUI.backgroundColor;
            if (chosen) { GUI.backgroundColor = new Color(1f, 0.78f, 0.25f); }
            bool hit = GUI.Button(r, GUIContent.none);
            GUI.backgroundColor = old;
            return hit;
        }

        // The dark square behind an icon. Only while repainting.
        internal static void Slot(Rect r, bool marked)
        {
            GUIStyle s = On ? GUI.skin.FindStyle(marked ? "slotOn" : "slot") : null;
            if (s != null) { s.Draw(r, false, false, false, false); return; }
            if (marked) { ExtraSkillsWindow.Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(1f, 0.78f, 0.25f)); }
            ExtraSkillsWindow.Fill(r, new Color(0.08f, 0.07f, 0.06f));
        }
    }
}
