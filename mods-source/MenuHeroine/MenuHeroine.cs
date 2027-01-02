using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MenuHeroine
{
    // The heroine of the main menu in the chosen outfit and hair colour. Scene Outfits already puts a new picture in place of the
    // game's one there and takes it away again; this mod only draws that picture: every piece of clothing with its own colours.
    [BepInPlugin("user.elvenwatcher.menuheroine", "Elven Watcher Menu Heroine", "1.2.1")]
    [BepInDependency("user.elvenwatcher.sceneoutfits", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("user.elvenwatcher.heroineoutfits", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static string Originals;

        private void Awake()
        {
            Log = Logger;
            try
            {
                BaseUnityPlugin scenes = BepInEx.Bootstrap.Chainloader.PluginInfos["user.elvenwatcher.sceneoutfits"].Instance;
                Originals = Path.Combine(Path.Combine(Path.GetDirectoryName(scenes.Info.Location), "assets"), "originals");
                MethodInfo draw = AccessTools.Method(scenes.GetType(), "Replacement", new[] { typeof(Texture), typeof(string), typeof(string) });
                if (draw == null || draw.ReturnType != typeof(Texture2D)) { throw new MissingMethodException("в Scene Outfits нет Replacement"); }
                new Harmony("user.elvenwatcher.menuheroine").Patch(draw, new HarmonyMethod(typeof(Plugin).GetMethod("Draw", BindingFlags.NonPublic | BindingFlags.Static)));
                Log.LogInfo("Готово. Нарядов: " + Painter.Outfits.Count);
            }
            catch (Exception e) { Log.LogError("Героиня в меню остаётся прежней: " + e); }
            try { Redrawn.Start(Path.Combine(Path.GetDirectoryName(Info.Location), "redrawn")); }
            catch (Exception e) { Log.LogError("Перерисованные листы не подключены: " + e); }
        }

        private static readonly Dictionary<string, Texture2D> Ready = new Dictionary<string, Texture2D>();
        private static string _look;
        private static bool _failed;

        private static bool Draw(Texture __0, string __1, string __2, ref Texture2D __result)
        {
            if (_failed || __0 == null || !Painter.Pages.ContainsKey(__0.name) || !Painter.Knows(__1, __2)) { return true; }
            try
            {
                string look = __1 + "|" + __2;
                if (look != _look)
                {
                    foreach (Texture2D old in Ready.Values) { if (old != null) { Destroy(old); } }
                    Ready.Clear();
                    _look = look;
                }
                Texture2D t;
                if (!Ready.TryGetValue(__0.name, out t) || t == null)
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    if (!ImageConversion.LoadImage(t, File.ReadAllBytes(Path.Combine(Originals, __0.name + ".png")))) { throw new InvalidDataException(__0.name); }
                    Color32[] pixels = t.GetPixels32();
                    Painter.Paint(pixels, t.width, t.height, __0.name, __1, __2);
                    t.SetPixels32(pixels);
                    t.filterMode = __0.filterMode;
                    t.wrapMode = __0.wrapMode;
                    t.name = "MenuHeroine_" + __0.name;
                    t.Apply(false, true);
                    Ready[__0.name] = t;
                    Log.LogInfo("Героиня в меню переодета: " + __0.name + ", " + look);
                }
                __result = t;
                return false;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.LogError("Героиня в меню остаётся прежней: " + e);
                return true;
            }
        }
    }

    // Sheets drawn anew for the outfits of Heroine Outfits. They go over that mod's own files when an outfit is put on; the files
    // themselves stay as they are, and a loose picture newer than the redrawn one wins.
    internal static class Redrawn
    {
        private static string _dir;

        internal static void Start(string dir)
        {
            BepInEx.PluginInfo info;
            if (!Directory.Exists(dir) || !BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("user.elvenwatcher.heroineoutfits", out info) || info.Instance == null) { return; }
            _dir = dir;
            Type type = info.Instance.GetType();
            MethodInfo read = AccessTools.Method(type, "Read", new[] { typeof(string), typeof(string) });
            if (read == null || read.ReturnType != typeof(Dictionary<string, byte[]>)) { throw new MissingMethodException("в Heroine Outfits нет Read"); }
            new Harmony("user.elvenwatcher.menuheroine.redrawn").Patch(read, null, new HarmonyMethod(typeof(Redrawn).GetMethod("After", BindingFlags.NonPublic | BindingFlags.Static)));
            // where the hair is on the redrawn sheets
            string masks = Path.Combine(dir, "hair.masks");
            PropertyInfo known = AccessTools.Property(type, "Masks");
            if (File.Exists(masks) && known != null)
            {
                var all = known.GetValue(info.Instance, null) as Dictionary<string, byte[]>;
                if (all != null) { Plugin.Log.LogInfo("Масок волос: " + Take(masks, null, all)); }
            }
            // the outfit worn since the last time has been read before this mod came up
            var sheets = AccessTools.Field(type, "_sheets").GetValue(info.Instance) as Dictionary<string, byte[]>;
            string root = AccessTools.Field(type, "_root").GetValue(info.Instance) as string;
            var worn = AccessTools.Field(type, "_outfit").GetValue(info.Instance) as BepInEx.Configuration.ConfigEntry<string>;
            if (sheets != null && worn != null) { After(root, worn.Value, sheets); }
        }

        private static void After(string __0, string __1, Dictionary<string, byte[]> __result)
        {
            try
            {
                if (string.IsNullOrEmpty(__1) || __result == null || __result.Count == 0) { return; }
                int n = Merge(_dir, Path.Combine(Path.Combine(__0, "outfits"), __1), __1, __result);
                if (n > 0) { Plugin.Log.LogInfo("Перерисованных листов: " + n + ", " + __1); }
            }
            catch (Exception e) { Plugin.Log.LogError("Перерисованные листы не читаются: " + e.Message); }
        }

        internal static int Merge(string dir, string loose, string outfit, Dictionary<string, byte[]> sheets)
        {
            return Take(Path.Combine(dir, outfit + ".outfit"), loose, sheets) + Take(Path.Combine(dir, outfit + ".attacks"), loose, sheets);
        }

        internal static int Take(string file, string loose, Dictionary<string, byte[]> sheets)
        {
            if (!File.Exists(file)) { return 0; }
            DateTime drawn = File.GetLastWriteTimeUtc(file);
            int done = 0;
            using (var r = new BinaryReader(File.OpenRead(file), Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "EWO1") { throw new InvalidDataException(file); }
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                    byte[] png = r.ReadBytes(r.ReadInt32());
                    string own = loose != null ? Path.Combine(loose, name + ".png") : null;
                    if (own != null && File.Exists(own) && File.GetLastWriteTimeUtc(own) > drawn) { continue; }
                    sheets[name] = png;
                    done++;
                }
            }
            return done;
        }
    }

    internal class Page
    {
        internal int Width, Height, X, Y, W, H;
        internal byte[] Part, Cover, Crown;
    }

    internal class Dress
    {
        internal bool Crown;
        internal readonly byte[][] Colours = new byte[16][]; // for a piece of clothing: the colour at every brightness
    }

    internal static class Painter
    {
        internal static readonly Dictionary<string, Page> Pages = new Dictionary<string, Page>();
        internal static readonly Dictionary<string, Dress> Outfits = new Dictionary<string, Dress>(), Hair = new Dictionary<string, Dress>();

        static Painter()
        {
            using (Stream s = typeof(Painter).Assembly.GetManifestResourceStream("menu.dat"))
            using (var r = new BinaryReader(s, Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "EWC1") { throw new InvalidDataException("menu.dat"); }
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    string name = Text(r);
                    var p = new Page { Width = r.ReadInt32(), Height = r.ReadInt32(), Part = Packed(r), Cover = Packed(r), X = r.ReadInt32(), Y = r.ReadInt32(), W = r.ReadInt32(), H = r.ReadInt32(), Crown = Packed(r) };
                    Pages[name] = p;
                }
                Table(r, Outfits);
                Table(r, Hair);
            }
        }

        private static string Text(BinaryReader r) { return Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())); }

        private static byte[] Packed(BinaryReader r)
        {
            var all = new byte[r.ReadInt32()];
            using (var z = new DeflateStream(new MemoryStream(r.ReadBytes(r.ReadInt32())), CompressionMode.Decompress))
            {
                for (int at = 0; at < all.Length;) { int k = z.Read(all, at, all.Length - at); if (k <= 0) { throw new EndOfStreamException(); } at += k; }
            }
            return all;
        }

        private static void Table(BinaryReader r, Dictionary<string, Dress> to)
        {
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = Text(r);
                var d = new Dress { Crown = r.ReadByte() != 0 };
                for (int k = r.ReadByte(); k > 0; k--) { int part = r.ReadByte(); d.Colours[part] = r.ReadBytes(768); }
                to[name] = d;
            }
        }

        internal static bool Knows(string outfit, string hair)
        {
            return (string.IsNullOrEmpty(outfit) || Outfits.ContainsKey(outfit)) && (string.IsNullOrEmpty(hair) || Hair.ContainsKey(hair));
        }

        // Colours are multiplied by alpha, rows go from the bottom up, as Unity gives them.
        internal static void Paint(Color32[] pixels, int width, int height, string page, string outfit, string hair)
        {
            Page p = Pages[page];
            if (p.Width != width || p.Height != height) { throw new InvalidDataException(page + ": другой размер картинки"); }
            Dress clothes, locks;
            Outfits.TryGetValue(outfit ?? "", out clothes);
            Hair.TryGetValue(hair ?? "", out locks);
            for (int y = 0; y < height; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x, part = p.Part[row + x];
                    if (part == 0) { continue; }
                    Color32 c = pixels[i];
                    Dress from = part == 7 ? locks : clothes;
                    byte[] colours = from == null ? null : from.Colours[part];
                    if (colours == null || c.a == 0) { continue; }
                    int bright = (Math.Min(c.r, c.a) * 299 + Math.Min(c.g, c.a) * 587 + Math.Min(c.b, c.a) * 114) * 255 / (1000 * c.a), at = bright * 3, cover = p.Cover[row + x];
                    c.r = Mix(c.r, colours[at], c.a, cover);
                    c.g = Mix(c.g, colours[at + 1], c.a, cover);
                    c.b = Mix(c.b, colours[at + 2], c.a, cover);
                    pixels[i] = c;
                }
            }
            if (clothes == null || !clothes.Crown) { return; }
            for (int y = 0; y < p.H; y++)
            {
                for (int x = 0; x < p.W; x++)
                {
                    int k = (y * p.W + x) * 4, clear = 255 - p.Crown[k + 3], i = (height - 1 - p.Y - y) * width + p.X + x;
                    if (clear == 255) { continue; }
                    Color32 c = pixels[i];
                    c.r = (byte)Math.Min(255, c.r * clear / 255 + p.Crown[k]);
                    c.g = (byte)Math.Min(255, c.g * clear / 255 + p.Crown[k + 1]);
                    c.b = (byte)Math.Min(255, c.b * clear / 255 + p.Crown[k + 2]);
                    pixels[i] = c;
                }
            }
        }

        private static byte Mix(byte old, byte colour, int alpha, int cover) { return (byte)((old * (255 - cover) + colour * alpha / 255 * cover) / 255); }
    }
}
