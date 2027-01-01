using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Builds ElvenWatcherMods-Installer.zip for the launcher. SHA256SUMS.txt inside base.zip lists every file of the release; small files
// come from base.zip, the large pictures from the game folder, and each one has to match its checksum.
static class MakeRelease
{
    const string Root = "ElvenWatcherMods/", Manual = "manual/", Name = "ElvenWatcherMods-Installer.zip";

    static string Hex(byte[] h) { return BitConverter.ToString(h).Replace("-", "").ToLowerInvariant(); }

    static int Main(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        bool quiet = args.Length > 0;
        int code = 1;
        try { code = Run(quiet ? args[0] : Path.GetDirectoryName(Path.GetDirectoryName(typeof(MakeRelease).Assembly.Location)), !quiet); }
        catch (Exception e) { Console.WriteLine("Ошибка: " + e.Message); }
        if (!quiet) { Console.WriteLine("Нажмите Enter, чтобы закрыть окно."); Console.ReadLine(); }
        return code;
    }

    static int Run(string game, bool open)
    {
        string here = Path.GetDirectoryName(typeof(MakeRelease).Assembly.Location), dir = Path.Combine(here, "v1.4.0");
        if (!File.Exists(Path.Combine(game, "Elven Watcher.exe"))) { throw new Exception("Папка ElvenWatcherMods-release должна лежать в папке игры."); }
        Directory.CreateDirectory(dir);
        string zip = Path.Combine(dir, Name), part = zip + ".part";
        var bad = new List<string>();
        using (var data = ZipFile.OpenRead(Path.Combine(here, "base.zip")))
        {
            var sums = new List<KeyValuePair<string, string>>();
            using (var r = new StreamReader(data.GetEntry("SHA256SUMS.txt").Open(), Encoding.UTF8))
            {
                string line;
                while ((line = r.ReadLine()) != null) { if (line.Length > 66) { sums.Add(new KeyValuePair<string, string>(line.Substring(66), line.Substring(0, 64))); } }
            }
            using (var outer = new ZipArchive(File.Create(part), ZipArchiveMode.Create))
            {
                int done = 0;
                foreach (var item in sums)
                {
                    ZipArchiveEntry small = data.GetEntry(item.Key);
                    string file = small != null || !item.Key.StartsWith(Manual, StringComparison.Ordinal) ? null : Path.Combine(game, item.Key.Substring(Manual.Length).Replace('/', Path.DirectorySeparatorChar));
                    if (small == null && (file == null || !File.Exists(file))) { bad.Add(item.Key + " — нет файла"); continue; }
                    ZipArchiveEntry to = outer.CreateEntry(Root + item.Key, small != null ? CompressionLevel.Optimal : CompressionLevel.NoCompression);
                    using (Stream from = small != null ? small.Open() : File.OpenRead(file))
                    using (Stream into = to.Open())
                    using (var h = SHA256.Create())
                    {
                        var b = new byte[1 << 20];
                        int n;
                        while ((n = from.Read(b, 0, b.Length)) > 0) { h.TransformBlock(b, 0, n, null, 0); into.Write(b, 0, n); }
                        h.TransformFinalBlock(b, 0, 0);
                        if (Hex(h.Hash) != item.Value) { bad.Add(item.Key + " — файл изменён"); }
                    }
                    if (++done % 100 == 0) { Console.WriteLine(done + " из " + sums.Count); }
                }
                using (Stream from = data.GetEntry("SHA256SUMS.txt").Open())
                using (Stream into = outer.CreateEntry(Root + "SHA256SUMS.txt").Open()) { from.CopyTo(into); }
            }
        }
        if (bad.Count > 0)
        {
            File.Delete(part);
            Console.WriteLine("Не совпали файлы (" + bad.Count + "), установщик не собран:");
            foreach (string s in bad.Take(30)) { Console.WriteLine("  " + s); }
            return 2;
        }
        if (File.Exists(zip)) { File.Delete(zip); }
        File.Move(part, zip);
        string sum;
        using (var h = SHA256.Create()) using (var f = File.OpenRead(zip)) { sum = Hex(h.ComputeHash(f)); }
        File.WriteAllText(zip + ".sha256", sum + "  " + Name + "\n", new UTF8Encoding(false));
        File.Copy(Path.Combine(here, "ElvenWatcherLauncher.exe"), Path.Combine(dir, "ElvenWatcherLauncher.exe"), true);
        Console.WriteLine("Готово: " + dir);
        Console.WriteLine("Перетащите три файла из этой папки на открывшуюся страницу GitHub, дождитесь загрузки и нажмите Publish release.");
        if (open)
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/IElderWolf/ElvenWatcherMods/releases/new?tag=v1.4.0&target=tweaks-1.29-sprites&title=" + Uri.EscapeDataString("Elven Watcher Mods v1.4.0")) { UseShellExecute = true }); } catch { }
            try { Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch { }
        }
        return 0;
    }
}
