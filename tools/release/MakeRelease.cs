using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Builds the files of a release from the installed mods, in the form the launcher 1.2 understands:
// the whole set, and a small package with what has changed since the release before.
internal static class MakeRelease
{
    const string Tag = "v1.5.0", From = "v1.4.0", Root = "ElvenWatcherMods/", Manual = "manual/", Name = "ElvenWatcherMods-Installer.zip", Delta = "ElvenWatcherMods-from-" + From + ".zip";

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
        using (from)
        using (Stream into = to.CreateEntry(name, squeeze ? CompressionLevel.Optimal : CompressionLevel.NoCompression).Open())
        using (var h = SHA256.Create())
        {
            var b = new byte[1 << 20];
            int n;
            while ((n = from.Read(b, 0, b.Length)) > 0) { h.TransformBlock(b, 0, n, null, 0); into.Write(b, 0, n); }
            h.TransformFinalBlock(b, 0, 0);
            return Hex(h.Hash);
        }
    }

    static Stream Text(string s) { return new MemoryStream(new UTF8Encoding(false).GetBytes(s)); }

    static void Sum(string file)
    {
        using (var h = SHA256.Create())
        using (var f = File.OpenRead(file)) { File.WriteAllText(file + ".sha256", Hex(h.ComputeHash(f)) + "  " + Path.GetFileName(file) + "\n", new UTF8Encoding(false)); }
    }

    static int Run(string here, string game, bool open)
    {
        if (!File.Exists(Path.Combine(game, "Elven Watcher.exe"))) { throw new Exception("Папка ElvenWatcherMods-release должна лежать в папке игры."); }
        string dir = Path.Combine(here, Tag);
        Directory.CreateDirectory(dir);
        string zip = Path.Combine(dir, Name), small = Path.Combine(dir, Delta), plan = Path.Combine(dir, "ElvenWatcherMods-delta.json");
        foreach (string f in new[] { zip, small, plan, zip + ".sha256", small + ".sha256" }) { if (File.Exists(f)) { File.Delete(f); } }
        var sums = new List<KeyValuePair<string, string>>();
        var changed = new List<string>();
        var same = new List<KeyValuePair<string, string>>();
        var before = new SortedDictionary<string, string>(StringComparer.Ordinal);
        string partZip = zip + ".part", partSmall = small + ".part";
        using (var data = ZipFile.OpenRead(Path.Combine(here, "base.zip")))
        {
            using (var r = new StreamReader(data.GetEntry("before.txt").Open(), Encoding.UTF8))
            {
                string line;
                while ((line = r.ReadLine()) != null) { if (line.Length > 66) { before[line.Substring(66)] = line.Substring(0, 64); } }
            }
            var list = new SortedSet<string>(before.Keys, StringComparer.Ordinal);
            string own = Path.Combine(game, "BepInEx", "plugins", "ElvenWatcherTweaks");
            foreach (string f in Directory.GetFiles(own)) { if (f.EndsWith(".cs") || f.EndsWith(".dll")) { list.Add("BepInEx/plugins/ElvenWatcherTweaks/" + Path.GetFileName(f)); } }
            using (var full = new ZipArchive(File.Create(partZip), ZipArchiveMode.Create))
            using (var less = new ZipArchive(File.Create(partSmall), ZipArchiveMode.Create))
            {
                foreach (ZipArchiveEntry e in data.Entries)
                {
                    if (e.FullName != "before.txt") { sums.Add(new KeyValuePair<string, string>(e.FullName, Pack(full, Root + e.FullName, e.Open(), true))); }
                }
                int done = 0;
                foreach (string path in list)
                {
                    if (Config(path)) { continue; } // settings of a new player come from base.zip, not from this computer
                    string file = Path.Combine(game, path.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(file))
                    {
                        if (path.EndsWith(".cs") || path.EndsWith(".before")) { continue; }
                        throw new Exception("нет файла " + path);
                    }
                    string hash = Pack(full, Root + Manual + path, File.OpenRead(file), path.EndsWith(".cs") || path.EndsWith(".dll")), old;
                    sums.Add(new KeyValuePair<string, string>(Manual + path, hash));
                    if (!before.TryGetValue(path, out old) || old != hash) { changed.Add(path); Pack(less, Root + Manual + path, File.OpenRead(file), true); }
                    else if (!path.EndsWith(".cs") && !path.EndsWith(".before")) { same.Add(new KeyValuePair<string, string>(path, hash)); }
                    if (++done % 200 == 0) { Console.WriteLine(done + " из " + list.Count); }
                }
                if (changed.Count == 0) { throw new Exception("ничего не изменилось после " + From); }
                string snap = "[\n" + string.Join(",\n", sums.Where(s => s.Key.StartsWith(Manual)).Select(s => "  {\n    \"path\": " + Quote(s.Key.Substring(Manual.Length)) + ",\n    \"sha256\": \"" + s.Value + "\"\n  }").ToArray()) + "\n]\n";
                sums.Add(new KeyValuePair<string, string>("MODS-SNAPSHOT.json", Pack(full, Root + "MODS-SNAPSHOT.json", Text(snap), true)));
                Pack(full, Root + "SHA256SUMS.txt", Text(string.Concat(sums.Select(s => s.Value + "  " + s.Key + "\n").ToArray())), true);
            }
        }
        File.Move(partZip, zip);
        File.Move(partSmall, small);
        Sum(zip);
        Sum(small);
        File.WriteAllText(plan, "{\"baseTag\": \"" + From + "\", \"targetTag\": \"" + Tag + "\", \"archive\": \"" + Delta + "\", \"unchanged\": {" + string.Join(", ", same.Select(s => Quote(s.Key) + ": \"" + s.Value + "\"").ToArray()) + "}}", new UTF8Encoding(false));
        File.Copy(Path.Combine(here, "ElvenWatcherLauncher.exe"), Path.Combine(dir, "ElvenWatcherLauncher.exe"), true);
        Console.WriteLine("Изменилось после " + From + ": " + changed.Count + " файлов, пакет обновления " + (new FileInfo(small).Length / 1048576.0).ToString("0.0") + " МБ.");
        Console.WriteLine("Готово: " + dir);
        Console.WriteLine("Перетащите все шесть файлов из этой папки на открывшуюся страницу GitHub, дождитесь загрузки и нажмите Publish release.");
        if (open)
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/IElderWolf/ElvenWatcherMods/releases/new?tag=" + Tag + "&target=tweaks-1.29-sprites&title=" + Uri.EscapeDataString("Elven Watcher Mods " + Tag)) { UseShellExecute = true }); } catch { }
            try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch { }
        }
        return 0;
    }
}
