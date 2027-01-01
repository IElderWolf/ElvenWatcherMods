using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HeroineOutfits
{
    // The big attack sheets are one drawing of a few dozen colours, moved, turned and lit from frame to frame. So instead of
    // a picture per outfit there is one map of them (which colour of which piece of clothing each pixel is) and a short
    // list of colours in every outfit.
    internal static class Attacks
    {
        internal const string TableKey = "#attacks";

        private class Sheet
        {
            internal int Width, Height, Cell, Kinds;
            internal int[] Key;             // the colour of the drawing
            internal byte[] Part, Shade, Blend;
            internal short[] Light;         // added to every colour of a frame
            internal byte[] Original;       // frame, kind, rgb: exactly as in the game
            internal byte[] Packed;
        }

        private static readonly object Gate = new object();
        private static Dictionary<string, Sheet> _sheets;

        private static readonly string[] Names = { "弓箭", "戰士", "法師" }, Clips = { "Shooter", "Warrior", "Magician" };

        internal static string SheetOf(string clip)
        {
            if (clip == null) { return null; }
            string[] p = clip.Split('_');
            int who = p.Length == 3 ? Array.IndexOf(Clips, p[0]) : -1, health = who < 0 ? 0 : p[2] == "100" ? 1 : p[2] == "75" ? 2 : p[2] == "50" ? 3 : 0;
            return health == 0 || p[1] != "ATK" && p[1] != "POWER" ? null : Names[who] + (p[1] == "ATK" ? "放傷害技能" : "集氣") + health;
        }

        internal static bool Knows(string sheet) { return sheet != null && sheet.Length > 3 && "123".IndexOf(sheet[sheet.Length - 1]) >= 0 && Names.Any(n => sheet.StartsWith(n + "放傷害技能") || sheet.StartsWith(n + "集氣")); }

        private static Dictionary<string, Sheet> Sheets()
        {
            lock (Gate)
            {
                if (_sheets != null) { return _sheets; }
                var all = new Dictionary<string, Sheet>();
                using (Stream s = typeof(Attacks).Assembly.GetManifestResourceStream("attacks.dat"))
                using (var r = new BinaryReader(s, Encoding.UTF8))
                {
                    if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "EWA1") { throw new InvalidDataException("attacks.dat"); }
                    for (int left = r.ReadInt32(); left > 0; left--)
                    {
                        string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                        var t = new Sheet { Width = r.ReadInt32(), Height = r.ReadInt32(), Cell = r.ReadInt32(), Kinds = r.ReadInt32() };
                        t.Key = new int[t.Kinds];
                        t.Part = new byte[t.Kinds]; t.Shade = new byte[t.Kinds]; t.Blend = new byte[t.Kinds];
                        for (int i = 0; i < t.Kinds; i++) { t.Key[i] = r.ReadInt32(); t.Part[i] = r.ReadByte(); t.Shade[i] = r.ReadByte(); t.Blend[i] = r.ReadByte(); }
                        int frames = t.Width / t.Cell * (t.Height / t.Cell);
                        t.Light = new short[frames];
                        for (int i = 0; i < frames; i++) { t.Light[i] = r.ReadInt16(); }
                        t.Original = r.ReadBytes(frames * t.Kinds * 3);
                        t.Packed = r.ReadBytes(r.ReadInt32());
                        all[name] = t;
                    }
                }
                return _sheets = all;
            }
        }

        // Runs off the main thread. Rows go from the bottom up, as Unity keeps them. Null when the sheet is another one.
        internal static byte[] Draw(string name, int width, int height, byte[] outfit, HairColour hair)
        {
            Sheet t;
            if (!Sheets().TryGetValue(name, out t) || t.Width != width || t.Height != height) { return null; }
            var colours = new Dictionary<long, int>();
            for (int i = 0; outfit != null && i + 8 <= outfit.Length; i += 8) { colours[(long)outfit[i + 4] << 32 | (uint)BitConverter.ToInt32(outfit, i)] = outfit[i + 5] << 16 | outfit[i + 6] << 8 | outfit[i + 7]; }
            int across = width / t.Cell, frames = across * (height / t.Cell);
            var paint = new byte[frames * (t.Kinds + 1) * 4]; // kind 0 is nothing
            for (int f = 0; f < frames; f++)
            {
                for (int k = 0; k < t.Kinds; k++)
                {
                    int at = (f * (t.Kinds + 1) + k + 1) * 4, from = (f * t.Kinds + k) * 3, rgb;
                    paint[at + 3] = 255;
                    if (hair != null && t.Shade[k] > 0)
                    {
                        Color32 a = hair.Shades[t.Shade[k] - 1], b = hair.Shades[Math.Min(4, (int)t.Shade[k])];
                        int part = Math.Max(0, t.Blend[k] - 1);
                        rgb = (a.r * (254 - part) + b.r * part) / 254 << 16 | (a.g * (254 - part) + b.g * part) / 254 << 8 | (a.b * (254 - part) + b.b * part) / 254;
                    }
                    else if (!colours.TryGetValue((long)t.Part[k] << 32 | (uint)t.Key[k], out rgb))
                    {
                        paint[at] = t.Original[from]; paint[at + 1] = t.Original[from + 1]; paint[at + 2] = t.Original[from + 2];
                        continue;
                    }
                    paint[at] = Lit(rgb >> 16, t.Light[f]); paint[at + 1] = Lit(rgb >> 8 & 255, t.Light[f]); paint[at + 2] = Lit(rgb & 255, t.Light[f]);
                }
            }
            var result = new byte[width * height * 4];
            var row = new byte[width];
            using (var packed = new GZipStream(new MemoryStream(t.Packed), CompressionMode.Decompress))
            {
                for (int y = 0; y < height; y++)
                {
                    for (int got = 0, n; got < width; got += n) { n = packed.Read(row, got, width - got); if (n <= 0) { throw new EndOfStreamException(); } }
                    int o = (height - 1 - y) * width * 4, line = y / t.Cell * across;
                    for (int x = 0; x < width; x++, o += 4)
                    {
                        if (row[x] == 0) { continue; }
                        int p = ((line + x / t.Cell) * (t.Kinds + 1) + row[x]) * 4;
                        result[o] = paint[p]; result[o + 1] = paint[p + 1]; result[o + 2] = paint[p + 2]; result[o + 3] = 255;
                    }
                }
            }
            return result;
        }

        private static byte Lit(int value, int light) { value += light; return (byte)(value < 0 ? 0 : value > 255 ? 255 : value); }
    }
}
