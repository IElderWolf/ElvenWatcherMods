using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Builds the files of a release from the installed mods, in the form the launcher 1.2 understands:
// a list of packages, one for each mod and each outfit, so that only the differing ones are downloaded.
internal static class MakeRelease
{
    const string Tag = "v1.5.0", Root = "ElvenWatcherMods/", Manual = "manual/";

    static int Main(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        bool quiet = args.Length > 0;
        int code = 1;
        string here = Path.GetDirectoryName(typeof(MakeRelease).Assembly.Location);
        try { code = Run(here, quiet ? args[0] : Path.GetDirectoryName(here), !quiet); }
        catch (Exception e) { Console.WriteLine("Ошибка: " + e.Message); }
        if (!quiet) { Console.WriteLine("Нажмите Enter, чтобы закрыть окно."); Console.ReadLine(); }
        return code;
    }

    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
    static bool Config(string p) { return p.StartsWith("BepInEx/config/", StringComparison.OrdinalIgnoreCase); }
    static string Quote(string s)
    {
        var b = new StringBuilder("\"");
        foreach (char c in s) { if (c == '"' || c == '\\') { b.Append('\\').Append(c); } else if (c < ' ') { b.AppendFormat("\\u{0:x4}", (int)c); } else { b.Append(c); } }
        return b.Append('"').ToString();
    }

    static string Pack(ZipArchive to, string name, Stream from, bool squeeze)
    {
        ZipArchiveEntry entry = to.CreateEntry(name, squeeze ? CompressionLevel.Optimal : CompressionLevel.NoCompression);
        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero); // the same files make the same package next time
        using (from)
        using (Stream into = entry.Open())
        using (var h = SHA256.Create())
        {
            var b = new byte[1 << 20];
            int n;
            while ((n = from.Read(b, 0, b.Length)) > 0) { h.TransformBlock(b, 0, n, null, 0); into.Write(b, 0, n); }
            h.TransformFinalBlock(b, 0, 0);
            return Hex(h.Hash);
        }
    }

    static string Hash(string file) { using (var h = SHA256.Create()) using (var f = File.OpenRead(file)) { return Hex(h.ComputeHash(f)); } }
    static string Hash(byte[] b) { using (var h = SHA256.Create()) { return Hex(h.ComputeHash(b)); } }

    // Without a token GitHub answers 60 requests an hour, and every package is one of them: so an outfit with all that belongs to it
    // is one package, and a clean installation stays well below the limit.
    static string Group(string path)
    {
        string[] p = path.Split(new[] { '/' });
        if (p.Length < 4 || p[0] != "BepInEx" || p[1] != "plugins") { return "Базовые файлы и настройки"; }
        if (p[2] == "HeroineOutfits" && p[3] == "outfits" && p.Length > 4) { return "Наряд · " + (p.Length > 5 ? p[4] : Path.GetFileNameWithoutExtension(p[4])); }
        if (p[2] == "MenuHeroine" && p[3] == "redrawn" && (path.EndsWith(".outfit") || path.EndsWith(".attacks"))) { return "Наряд · " + Path.GetFileNameWithoutExtension(p[4]); }
        return p[2];
    }

    static int Run(string here, string game, bool open)
    {
        if (!File.Exists(Path.Combine(game, "Elven Watcher.exe"))) { throw new Exception("Папка ElvenWatcherMods-release должна лежать в папке игры."); }
        string dir = Path.Combine(here, Tag);
        Directory.CreateDirectory(dir);
        foreach (string f in Directory.GetFiles(dir)) { File.Delete(f); } // only what an earlier run of this program left
        var before = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var groups = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var index = new List<string>();
        int files = 0, differ = 0;
        long size = 0;
        using (var data = ZipFile.OpenRead(Path.Combine(here, "base.zip")))
        {
            using (var r = new StreamReader(data.GetEntry("before.txt").Open(), Encoding.UTF8))
            {
                string line;
                while ((line = r.ReadLine()) != null) { if (line.Length > 66) { before[line.Substring(66)] = line.Substring(0, 64); } }
            }
            var list = new SortedSet<string>(before.Keys, StringComparer.Ordinal);
            foreach (string f in Directory.GetFiles(Path.Combine(game, "BepInEx", "plugins", "ElvenWatcherTweaks"))) { if (f.EndsWith(".cs") || f.EndsWith(".dll")) { list.Add("BepInEx/plugins/ElvenWatcherTweaks/" + Path.GetFileName(f)); } }
            foreach (string path in list)
            {
                if (!Config(path) && !File.Exists(Path.Combine(game, path.Replace('/', Path.DirectorySeparatorChar))))
                {
                    if (path.EndsWith(".cs") || path.EndsWith(".before")) { continue; }
                    throw new Exception("нет файла " + path);
                }
                string g = Group(path);
                if (!groups.ContainsKey(g)) { groups[g] = new List<string>(); }
                groups[g].Add(path);
            }
            foreach (var g in groups)
            {
                string part = Path.Combine(dir, "part.tmp");
                var hashes = new List<string>();
                using (var to = new ZipArchive(File.Create(part), ZipArchiveMode.Create))
                {
                    foreach (string path in g.Value)
                    {
                        // settings of a new player come from base.zip, not from this computer
                        Stream from = Config(path) ? data.GetEntry(Manual + path).Open() : File.OpenRead(Path.Combine(game, path.Replace('/', Path.DirectorySeparatorChar)));
                        string hash = Pack(to, Root + Manual + path, from, path.EndsWith(".cs") || path.EndsWith(".dll")), old;
                        hashes.Add(Quote(path) + ":\"" + hash + "\"");
                        files++;
                        if (!before.TryGetValue(path, out old) || old != hash) { differ++; }
                    }
                }
                string sum = Hash(part), name = "mods-" + Hash(Encoding.UTF8.GetBytes(g.Key)).Substring(0, 16) + "-" + sum.Substring(0, 16) + ".zip", file = Path.Combine(dir, name);
                File.Move(part, file);
                long length = new FileInfo(file).Length;
                size += length;
                index.Add("{\"label\":" + Quote(g.Key) + ",\"asset\":\"" + name + "\",\"sha256\":\"" + sum + "\",\"size\":" + length + ",\"files\":{" + string.Join(",", hashes.ToArray()) + "}}");
                Console.WriteLine(index.Count + " из " + groups.Count + "  " + g.Key + "  " + (length / 1048576.0).ToString("0.0") + " МБ");
            }
        }
        File.WriteAllText(Path.Combine(dir, "ElvenWatcherMods-modules-" + Tag + ".json"), "{\"format\":1,\"tag\":\"" + Tag + "\",\"modules\":[" + string.Join(",", index.ToArray()) + "]}", new UTF8Encoding(false));
        File.Copy(Path.Combine(here, "ElvenWatcherLauncher.exe"), Path.Combine(dir, "ElvenWatcherLauncher.exe"), true);
        Console.WriteLine("Файлов: " + files + ", новых и изменённых после v1.4.0: " + differ + ", всего " + (size / 1048576.0).ToString("0") + " МБ.");
        Console.WriteLine("Готово: " + dir);
        Console.WriteLine("Перетащите ВСЕ файлы из этой папки (" + Directory.GetFiles(dir).Length + ") на открывшуюся страницу GitHub, дождитесь загрузки и нажмите Publish release.");
        if (open)
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/IElderWolf/ElvenWatcherMods/releases/new?tag=" + Tag + "&target=tweaks-1.29-sprites&title=" + Uri.EscapeDataString("Elven Watcher Mods " + Tag)) { UseShellExecute = true }); } catch { }
            try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch { }
        }
        return 0;
    }
}
