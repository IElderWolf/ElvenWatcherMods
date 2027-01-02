using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using Boot;
using HarmonyLib;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Half a minute of measuring, on request: how long the frames are and which systems of the game they go to. The game times its
    // systems itself while loading; here the same clock is switched on again. Outside the half minute nothing is hooked or counted.
    internal static class Measure
    {
        private const float Long = 30f, Before = 3f;
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal class Share { internal string Name; internal double Sum, Worst; internal int Calls; internal long Garbage; }

        private static readonly Dictionary<string, Share> Shares = new Dictionary<string, Share>();
        private static readonly Dictionary<Type, string[]> Names = new Dictionary<Type, string[]>();
        private static readonly List<float> Frames = new List<float>();
        private static Harmony _harmony;
        private static bool _running, _was;
        private static long _memory, _garbage, _frameStart, _mine;
        private static double _systems, _toEnd;
        private static int _monsters, _shots, _cleanings, _cleaned;
        private static float _cleanTime;

        internal static bool Running { get { return _running; } }

        private static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        internal static IEnumerator Run(Action<string> say)
        {
            if (_running) { yield break; }
            _running = true;
            say("Замер начнётся через 3 секунды. Играйте как обычно.");
            yield return new WaitForSecondsRealtime(Before);
            string trouble = Begin();
            if (trouble == null)
            {
                float until = Time.realtimeSinceStartup + Long;
                var end = new WaitForEndOfFrame();
                yield return null;
                while (Time.realtimeSinceStartup < until)
                {
                    Frame();
                    yield return end;
                    _toEnd += Ms(Stopwatch.GetTimestamp() - _frameStart);
                    yield return null;
                }
            }
            Stop();
            _running = false;
            if (trouble == null)
            {
                try
                {
                    string text = Report();
                    Plugin.Log.LogInfo(text);
                    File.AppendAllText(Path.Combine(Paths.BepInExRootPath, "ElvenWatcherPerf.txt"), text + "\n\n", new UTF8Encoding(false));
                }
                catch (Exception e) { trouble = e.Message; }
            }
            if (trouble != null) { Plugin.Log.LogWarning("Замер не получился: " + trouble); }
            say(trouble == null ? "Замер готов, он записан в лог." : "Замер не получился, подробности в логе.");
        }

        private static string Begin()
        {
            try
            {
                Shares.Clear();
                Frames.Clear();
                _systems = _toEnd = 0.0;
                _garbage = _mine = 0L;
                _monsters = _shots = _cleaned = 0;
                _cleanTime = 0f;
                _cleanings = GC.CollectionCount(0);
                _memory = GC.GetTotalMemory(false);
                MethodInfo end = typeof(LoadHitchProbe).GetMethod("End", Any), set = typeof(LoadHitchProbe).GetProperty("Enabled", Any).GetSetMethod(true);
                _harmony = new Harmony("user.elvenwatcher.tweaks.measure");
                _harmony.Patch(end, new HarmonyMethod(typeof(Measure).GetMethod("Ended", Any)));
                _was = LoadHitchProbe.Enabled;
                set.Invoke(null, new object[] { true });
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        private static void Stop()
        {
            try
            {
                typeof(LoadHitchProbe).GetProperty("Enabled", Any).GetSetMethod(true).Invoke(null, new object[] { _was });
                if (_harmony != null) { _harmony.UnpatchSelf(); _harmony = null; }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Счётчик не выключился: " + e.Message); }
        }

        internal static void Mine(long since) { if (since != 0L) { _mine += Stopwatch.GetTimestamp() - since; } }

        internal static long Now { get { return _running ? Stopwatch.GetTimestamp() : 0L; } }

        private static void Frame()
        {
            _frameStart = Stopwatch.GetTimestamp();
            Frames.Add(Time.unscaledDeltaTime * 1000f);
            int cleanings = GC.CollectionCount(0);
            if (cleanings != _cleanings) { _cleaned += cleanings - _cleanings; _cleanings = cleanings; _cleanTime += Time.unscaledDeltaTime * 1000f; }
            Battlefield.BattlefieldTransferCmpt field = Companions.Battle;
            if (field == null || !field.isOpen) { return; }
            _monsters += field.gladiators == null ? 0 : field.gladiators.Count;
            _shots += field.projectiles == null ? 0 : field.projectiles.Count;
        }

        // In place of the game's own count, which keeps only what is slow while loading.
        private static bool Ended(long begin, object owner, string suffix)
        {
            if (begin == 0L || owner == null) { return false; }
            double ms = Ms(Stopwatch.GetTimestamp() - begin);
            long memory = GC.GetTotalMemory(false), more = Math.Max(0L, memory - _memory);
            _memory = memory;
            string[] names;
            Type t = owner.GetType();
            if (!Names.TryGetValue(t, out names)) { Names[t] = names = new[] { t.Name, t.Name + ":Late", t.Name + ":Radio" }; }
            Add(names[suffix == null ? 0 : suffix == ":Late" ? 1 : 2], ms, more);
            _systems += ms;
            _garbage += more;
            return false;
        }

        internal static void Add(string name, double ms, long garbage)
        {
            Share s;
            if (!Shares.TryGetValue(name, out s)) { Shares[name] = s = new Share { Name = name }; }
            s.Sum += ms;
            s.Calls++;
            s.Garbage += garbage;
            if (ms > s.Worst) { s.Worst = ms; }
        }

        private static string F(double v) { return v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }

        private static string Report()
        {
            int n = Math.Max(1, Frames.Count);
            float[] sorted = Frames.OrderBy(x => x).ToArray();
            double total = Frames.Sum(x => (double)x), frame = total / n;
            var b = new StringBuilder();
            b.AppendLine("=== Замер нагрузки, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", Tweaks " + typeof(Plugin).Assembly.GetName().Version.ToString(3) + " ===");
            b.AppendLine(SystemInfo.processorType + " | " + SystemInfo.graphicsDeviceName + " | " + Screen.width + "x" + Screen.height + " | vSync " + QualitySettings.vSyncCount + ", предел " + Application.targetFrameRate + " | монстры x" + F(Spawns.Times.Value));
            b.AppendLine("Кадров " + Frames.Count + ", FPS " + F(1000.0 / frame) + "; кадр в среднем " + F(frame) + " мс, 99% быстрее " + F(At(sorted, 0.99)) + ", худший " + F(At(sorted, 1.0)) + "; дольше 33 мс: " + Frames.Count(x => x > 33.4f) + ", дольше 50 мс: " + Frames.Count(x => x > 50f));
            b.AppendLine("Из кадра: системы игры " + F(_systems / n) + ", прочее до конца кадра (анимация, интерфейс, отрисовка) " + F(Math.Max(0.0, (_toEnd - _systems) / n)) + ", ожидание видеокарты и экрана " + F(Math.Max(0.0, frame - _toEnd / n)) + " мс; окно и обновление этого мода " + F(Ms(_mine) / n));
            b.AppendLine("В бою в среднем: существ " + _monsters / n + ", снарядов " + _shots / n + "; мусор " + F(_garbage / 1048576.0 / (total / 1000.0)) + " МБ/с, уборок памяти " + _cleaned + (_cleaned > 0 ? ", кадр с уборкой " + F(_cleanTime / _cleaned) + " мс" : ""));
            b.AppendLine("Самые дорогие (мс на кадр | худший раз | мусор КБ на кадр):");
            foreach (Share s in Shares.Values.OrderByDescending(x => x.Sum).Take(25)) { b.AppendLine("  " + F(s.Sum / n) + " | " + F(s.Worst) + " | " + F(s.Garbage / 1024.0 / n) + "  " + s.Name); }
            b.AppendLine("Больше всего мусора (КБ на кадр):");
            foreach (Share s in Shares.Values.OrderByDescending(x => x.Garbage).Take(10)) { b.AppendLine("  " + F(s.Garbage / 1024.0 / n) + "  " + s.Name); }
            b.AppendLine("Самые долгие разовые (мс):");
            foreach (Share s in Shares.Values.OrderByDescending(x => x.Worst).Take(8)) { b.AppendLine("  " + F(s.Worst) + "  " + s.Name); }
            return b.ToString().TrimEnd();
        }

        internal static float At(float[] sorted, double part) { return sorted.Length == 0 ? 0f : sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * part))]; }
    }
}
