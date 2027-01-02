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

        // the long frames one by one, with what took the time in them
        private const float Slow = 30f;
        private static readonly List<string> Hitches = new List<string>();
        private static readonly List<KeyValuePair<string, double>> This = new List<KeyValuePair<string, double>>();
        private static double _thisSystems, _thisToEnd;
        private static float _started;

        // parts of the engine's side of a frame, timed by hooks
        private static readonly Dictionary<MethodBase, string> Parts = new Dictionary<MethodBase, string>();

        private static void Part(string type, string method, Type[] args, string name)
        {
            Type t = Type.GetType(type);
            MethodInfo m = t == null ? null : args == null ? AccessTools.DeclaredMethod(t, method) : AccessTools.DeclaredMethod(t, method, args);
            if (m == null) { return; }
            Parts[m] = name;
            _harmony.Patch(m, new HarmonyMethod(typeof(Measure).GetMethod("PartBegins", Any)), new HarmonyMethod(typeof(Measure).GetMethod("PartEnds", Any)));
        }

        private static void PartBegins(out long __state) { __state = Stopwatch.GetTimestamp(); }

        private static void PartEnds(long __state, MethodBase __originalMethod)
        {
            string name;
            if (Parts.TryGetValue(__originalMethod, out name)) { Count(name, Ms(Stopwatch.GetTimestamp() - __state)); }
        }

        // Something that is not a system of the game.
        internal static void Count(string name, double ms)
        {
            if (!_running) { return; }
            Add(name, ms, 0L);
            if (ms > 2.0) { This.Add(new KeyValuePair<string, double>(name, ms)); }
        }

        internal static void Since(string name, long since) { if (since != 0L) { Count(name, Ms(Stopwatch.GetTimestamp() - since)); } }

        internal static bool Running { get { return _running; } }

        private static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        internal static IEnumerator Run(Action<string> say)
        {
            if (_running) { yield break; }
            _running = true;
            say(Lang.T("Замер начнётся через 3 секунды. Играйте как обычно."));
            yield return new WaitForSecondsRealtime(Before);
            string trouble = Begin();
            if (trouble == null)
            {
                float until = Time.realtimeSinceStartup + Long;
                var end = new WaitForEndOfFrame();
                yield return null;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return end;
                    _thisToEnd = Ms(Stopwatch.GetTimestamp() - _frameStart);
                    _toEnd += _thisToEnd;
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
            say(trouble == null ? Lang.T("Замер готов, он записан в лог.") : Lang.T("Замер не получился, подробности в логе."));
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
                MethodInfo loop = AccessTools.DeclaredMethod(typeof(Ecs.EcsWorld), "Update");
                if (loop == null) { return Lang.T("главный цикл игры не найден"); }
                _harmony.Patch(loop, new HarmonyMethod(typeof(Measure).GetMethod("Frame", Any)) { priority = Priority.First });
                _frameStart = Stopwatch.GetTimestamp();
                Parts.Clear();
                Part("UnityEngine.UI.CanvasUpdateRegistry, UnityEngine.UI", "PerformUpdate", null, Lang.T("[интерфейс: пересборка]"));
                Part("Spine.Unity.SkeletonGraphic, spine-unity", "Initialize", new[] { typeof(bool) }, Lang.T("[рисунок Spine: создание]"));
                Part("Spine.Unity.SkeletonGraphic, spine-unity", "LateUpdate", null, Lang.T("[рисунки Spine: кадр]"));
                Hitches.Clear();
                This.Clear();
                _thisSystems = _thisToEnd = 0.0;
                _started = Time.realtimeSinceStartup;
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
            float last = Time.unscaledDeltaTime * 1000f;
            bool cleaned = GC.CollectionCount(0) != _cleanings;
            if (Frames.Count > 0 && last > Slow && Hitches.Count < 60)
            {
                Hitches.Add((Time.realtimeSinceStartup - _started).ToString("00.0") + Lang.T(" с: ") + last.ToString("0") + Lang.T(" мс; системы ") + _thisSystems.ToString("0") + Lang.T(", прочее ") + Math.Max(0.0, _thisToEnd - _thisSystems).ToString("0") + Lang.T(", вне кадра ") + Math.Max(0.0, last - _thisToEnd).ToString("0")
                    + (cleaned ? Lang.T(", уборка памяти") : "") + (This.Count == 0 ? "" : "; " + string.Join(", ", This.OrderByDescending(x => x.Value).Take(7).Select(x => x.Key + " " + x.Value.ToString("0")).ToArray())));
            }
            This.Clear();
            _thisSystems = _thisToEnd = 0.0;
            Frames.Add(last);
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
            _thisSystems += ms;
            if (ms > 2.0) { This.Add(new KeyValuePair<string, double>(names[suffix == null ? 0 : suffix == ":Late" ? 1 : 2], ms)); }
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
            b.AppendLine(Lang.T("=== Замер нагрузки, ") + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", Tweaks " + typeof(Plugin).Assembly.GetName().Version.ToString(3) + " ===");
            b.AppendLine(SystemInfo.processorType + " | " + SystemInfo.graphicsDeviceName + " | " + Screen.width + "x" + Screen.height + " | vSync " + QualitySettings.vSyncCount + Lang.T(", предел ") + Application.targetFrameRate + Lang.T(" | монстры x") + F(Spawns.Times.Value));
            b.AppendLine(Lang.T("Кадров ") + Frames.Count + ", FPS " + F(1000.0 / frame) + Lang.T("; кадр в среднем ") + F(frame) + Lang.T(" мс, 99% быстрее ") + F(At(sorted, 0.99)) + Lang.T(", худший ") + F(At(sorted, 1.0)) + Lang.T("; дольше 33 мс: ") + Frames.Count(x => x > 33.4f) + Lang.T(", дольше 50 мс: ") + Frames.Count(x => x > 50f));
            b.AppendLine(Lang.T("Из кадра: системы игры ") + F(_systems / n) + Lang.T(", прочее до конца кадра (анимация, интерфейс, отрисовка) ") + F(Math.Max(0.0, (_toEnd - _systems) / n)) + Lang.T(", ожидание видеокарты и экрана ") + F(Math.Max(0.0, frame - _toEnd / n)) + Lang.T(" мс; окно и обновление этого мода ") + F(Ms(_mine) / n));
            b.AppendLine(Lang.T("В бою в среднем: существ ") + _monsters / n + Lang.T(", снарядов ") + _shots / n + Lang.T("; мусор ") + F(_garbage / 1048576.0 / (total / 1000.0)) + Lang.T(" МБ/с, уборок памяти ") + _cleaned + (_cleaned > 0 ? Lang.T(", кадр с уборкой ") + F(_cleanTime / _cleaned) + Lang.T(" мс") : ""));
            b.AppendLine(Lang.T("Самые дорогие (мс на кадр | худший раз | мусор КБ на кадр):"));
            foreach (Share s in Shares.Values.OrderByDescending(x => x.Sum).Take(25)) { b.AppendLine("  " + F(s.Sum / n) + " | " + F(s.Worst) + " | " + F(s.Garbage / 1024.0 / n) + "  " + s.Name); }
            b.AppendLine(Lang.T("Больше всего мусора (КБ на кадр):"));
            foreach (Share s in Shares.Values.OrderByDescending(x => x.Garbage).Take(10)) { b.AppendLine("  " + F(s.Garbage / 1024.0 / n) + "  " + s.Name); }
            b.AppendLine(Lang.T("Самые долгие разовые (мс):"));
            foreach (Share s in Shares.Values.OrderByDescending(x => x.Worst).Take(8)) { b.AppendLine("  " + F(s.Worst) + "  " + s.Name); }
            b.AppendLine(Lang.T("Кадры дольше ") + Slow.ToString("0") + Lang.T(" мс:") + (Hitches.Count == 0 ? Lang.T(" не было") : ""));
            foreach (string h in Hitches) { b.AppendLine("  " + h); }
            return b.ToString().TrimEnd();
        }

        internal static float At(float[] sorted, double part) { return sorted.Length == 0 ? 0f : sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * part))]; }
    }
}
