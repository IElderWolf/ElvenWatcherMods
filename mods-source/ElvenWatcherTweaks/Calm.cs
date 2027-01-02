using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElvenWatcherTweaks
{
    // The neighbouring outfit mods look for something to dress by going through every texture and every object of the game, one to
    // four times a second. Here they are switched to rest, and woken only when there is something new: a texture, a drawing of the
    // heroine that appeared, another scene, outfit or hair colour. What they do when woken stays entirely theirs.
    internal static class Calm
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        internal static ConfigEntry<bool> Enabled;

        internal class Neighbour
        {
            internal BaseUnityPlugin Mod;
            internal Action Work;
            internal FieldInfo Next; // its own "not before" mark

            internal void Wake()
            {
                if (Mod == null) { return; }
                Next.SetValue(Mod, 0f);
                Work();
            }
        }

        // looking through textures
        private static readonly List<Neighbour> Painters = new List<Neighbour>();
        // looking through the big drawings
        private static readonly List<Neighbour> Scenes = new List<Neighbour>();

        private static bool _ready, _failed, _resting;
        private static object _heroine;
        private static FieldInfo _applied;
        private static readonly HashSet<string> Names = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<int> Seen = new HashSet<int>();
        private static readonly List<Texture2D> Ours = new List<Texture2D>();
        private static readonly Dictionary<int, int> Left = new Dictionary<int, int>(); // how many times the neighbours have passed it by: after three it is not theirs in this outfit
        private static ulong _count, _memory;
        private static float _nextCheck, _nextScan, _lastScan, _nextLook, _wakeUntil, _nextWake, _lastWake;
        private static double _cost;
        private static int _scans, _marks;
        private static bool _lookSheets = true, _lookDrawings = true;
        private static FieldInfo _portrait;
        private static BaseUnityPlugin _portraitMod;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Performance", "CalmOutfitMods", true, Lang.T("Моды на наряды ищут, что переодеть, только когда появилось что-то новое, а не несколько раз в секунду."));
        }

        internal static void Tick()
        {
            if (_failed) { return; }
            try
            {
                if (!_ready) { Find(); }
                if (_resting != Enabled.Value) { Rest(Enabled.Value); }
                if (!_resting) { return; }
                float now = Time.realtimeSinceStartup;
                if (now >= _nextCheck) { _nextCheck = now + 1f; Textures(now); }
                Portrait(now);
                if (now >= _nextLook) { _nextLook = now + 0.25f; Drawings(now); }
            }
            catch (Exception e)
            {
                _failed = true;
                try { Rest(false); } catch (Exception) { }
                Plugin.Log.LogError("Моды на наряды снова работают по-старому: " + e);
            }
        }

        private static Neighbour Take(string id)
        {
            PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue(id, out info) || info.Instance == null) { return null; }
            Type t = info.Instance.GetType();
            MethodInfo update = t.GetMethod("Update", Any, null, Type.EmptyTypes, null);
            FieldInfo next = t.GetField("nextScan", Any);
            if (update == null || next == null || next.FieldType != typeof(float)) { Plugin.Log.LogInfo(info.Metadata.Name + ": устроен иначе, не трогаю."); return null; }
            return new Neighbour { Mod = info.Instance, Work = (Action)Delegate.CreateDelegate(typeof(Action), info.Instance, update), Next = next };
        }

        // Once, when all mods are loaded.
        private static void Find()
        {
            _ready = true;
            PluginInfo heroine;
            if (!Chainloader.PluginInfos.TryGetValue("user.elvenwatcher.heroineoutfits", out heroine) || heroine.Instance == null) { return; }
            _heroine = heroine.Instance;
            _applied = heroine.Instance.GetType().GetField("_applied", Any);
            foreach (string field in new[] { "_outfit", "_hair" })
            {
                FieldInfo f = heroine.Instance.GetType().GetField(field, Any);
                var entry = f == null ? null : f.GetValue(heroine.Instance) as ConfigEntry<string>;
                if (entry != null) { entry.SettingChanged += (o, e) => Look(); }
            }
            if (_applied != null && typeof(HashSet<Texture2D>).IsAssignableFrom(_applied.FieldType))
            {
                foreach (string id in new[] { "user.elvenwatcher.lowhealth", "user.elvenwatcher.extraheroine" })
                {
                    Neighbour n = Take(id);
                    FieldInfo f = n == null ? null : n.Mod.GetType().GetField("names", Any);
                    var names = f == null ? null : f.GetValue(n.Mod) as HashSet<string>;
                    if (names == null) { continue; }
                    Names.UnionWith(names);
                    Painters.Add(n);
                }
            }
            if (Hook())
            {
                Neighbour portrait = Take("user.elvenwatcher.portraithairfix"), scene = Take("user.elvenwatcher.sceneoutfits");
                if (portrait != null) { _hairOnly = portrait; Scenes.Add(portrait); _portraitMod = portrait.Mod; _portrait = portrait.Mod.GetType().GetField("replacement", Any); }
                if (scene != null)
                {
                    Scenes.Add(scene);
                    Masks.Install(scene.Mod);
                    _sceneMod = scene.Mod;
                    _dressGraphic = Dresser(scene.Mod, "ApplyStartingGraphic");
                    _dressRenderer = Dresser(scene.Mod, "ApplyStartingRenderer");
                }
            }
            SceneManager.sceneLoaded += (s, m) => Look();
            foreach (string id in new[] { "user.elvenwatcher.heroineoutfits", "user.elvenwatcher.swordmouseaim" })
            {
                PluginInfo info; // they only ever draw one line of text at a fixed place, which needs no layout pass
                if (Chainloader.PluginInfos.TryGetValue(id, out info) && info.Instance != null) { info.Instance.useGUILayout = false; }
            }
            Plugin.Log.LogInfo("Моды на наряды работают по событиям: " + string.Join(", ", Painters.Concat(Scenes).Select(n => n.Mod.Info.Metadata.Name).ToArray()));
        }

        private static void Rest(bool rest)
        {
            _resting = rest;
            Look();
            foreach (Neighbour n in Painters.Concat(Scenes)) { if (n.Mod != null) { n.Mod.enabled = !rest; } }
        }

        // --- sheets of the heroine ---

        // The engine counts its textures anyway; asking for the count costs nothing, unlike asking for the textures.
        private static void Textures(float now)
        {
            if (Painters.Count == 0) { return; }
            if (_lookSheets) { _nextScan = 0f; Left.Clear(); }
            ulong count = Texture.nonStreamingTextureCount, memory = Texture.totalTextureMemory;
            bool changed = _lookSheets || count != _count || memory != _memory;
            if ((changed && now >= _nextScan) || now - _lastScan > 30f)
            {
                _lookSheets = false;
                _count = count;
                _memory = memory;
                _lastScan = now;
                Scan();
                _nextScan = now + Pause(_cost);
            }
            var applied = (HashSet<Texture2D>)_applied.GetValue(_heroine);
            bool work = false;
            for (int i = Ours.Count - 1; i >= 0; i--)
            {
                Texture2D t = Ours[i];
                if (t == null) { Ours.RemoveAt(i); continue; }
                if (!applied.Contains(t) && Passed(t) < 3) { work = true; }
            }
            if (!work) { return; }
            foreach (Neighbour n in Painters) { n.Wake(); }
            foreach (Texture2D t in Ours) { if (!applied.Contains(t)) { Left[t.GetInstanceID()] = Passed(t) + 1; } }
        }

        private static int Passed(Texture2D t)
        {
            int n;
            return Left.TryGetValue(t.GetInstanceID(), out n) ? n : 0;
        }

        private static void Look() { _lookSheets = _lookDrawings = true; _stale = Time.realtimeSinceStartup + 0.5f; }

        // The dearer the search on this computer, the rarer it is: at most about a thousandth of the time.
        internal static float Pause(double milliseconds) { return Mathf.Clamp((float)milliseconds, 2f, 20f); }

        private static void Scan()
        {
            Stopwatch w = Stopwatch.StartNew();
            Texture2D[] all = Resources.FindObjectsOfTypeAll<Texture2D>();
            foreach (Texture2D t in all)
            {
                if (!Seen.Add(t.GetInstanceID())) { continue; } // reading a name makes garbage, so once for each
                if (Names.Contains(t.name)) { Ours.Add(t); }
            }
            _cost = w.Elapsed.TotalMilliseconds;
            _scans++;
            if (_scans == 2 || _scans == 20) { Plugin.Log.LogInfo("Перебор текстур: " + all.Length + " шт., " + _cost.ToString("0.0") + " мс; за " + (int)Time.realtimeSinceStartup + " с - " + _scans + " раз."); }
        }

        // --- big drawings ---

        private static readonly List<Behaviour> Drawn = new List<Behaviour>();
        private static readonly HashSet<int> Known = new HashSet<int>();
        private static bool _born;

        private static bool Hook()
        {
            var harmony = new Harmony("user.elvenwatcher.tweaks.calm");
            var born = new HarmonyMethod(typeof(Calm).GetMethod("Born", Any));
            Type graphic = Type.GetType("Spine.Unity.SkeletonGraphic, spine-unity"), renderer = Type.GetType("Spine.Unity.SkeletonRenderer, spine-unity");
            MethodInfo a = graphic == null ? null : AccessTools.DeclaredMethod(graphic, "Awake"), b = graphic == null ? null : AccessTools.DeclaredMethod(graphic, "Initialize", new[] { typeof(bool) });
            MethodInfo c = renderer == null ? null : AccessTools.DeclaredMethod(renderer, "Awake"), d = renderer == null ? null : AccessTools.DeclaredMethod(renderer, "Initialize", new[] { typeof(bool), typeof(bool) });
            if (a == null || b == null || c == null || d == null) { return false; }
            foreach (MethodInfo m in new[] { a, b, c, d }) { harmony.Patch(m, null, born); }
            foreach (Type t in new[] { graphic, renderer }) { foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(t)) { Born(o as Behaviour); } } // those that were there before
            return true;
        }

        // Opening a house in the town shows and hides many drawings at once. To let the neighbours search the whole scene for them, as
        // they do by themselves, costs the very frames in which the window opens; so they are handed only the drawings that are new.
        private static Neighbour _hairOnly;
        private static BaseUnityPlugin _sceneMod;
        private static MethodInfo _dressGraphic, _dressRenderer;
        private static readonly Dictionary<int, float> Fresh = new Dictionary<int, float>(); // when a new drawing was first seen on the screen
        private static readonly HashSet<int> Served = new HashSet<int>();
        private static readonly object[] One = new object[1];

        private static MethodInfo Dresser(BaseUnityPlugin mod, string name)
        {
            MethodInfo m = mod.GetType().GetMethod(name, Any);
            return m != null && !m.IsStatic && m.GetParameters().Length == 1 ? m : null;
        }

        private static bool Direct { get { return _sceneMod == null || (_dressGraphic != null && _dressRenderer != null); } }

        // For a little over a second, because a drawing may get its picture some frames after it appears.
        private static void Serve(float now)
        {
            bool portrait = false;
            for (int i = Drawn.Count - 1; i >= 0; i--)
            {
                Behaviour d = Drawn[i];
                if (d == null) { Drawn.RemoveAt(i); continue; }
                int id = d.GetInstanceID();
                if (Served.Contains(id) || !d.isActiveAndEnabled) { continue; }
                float since;
                if (!Fresh.TryGetValue(id, out since)) { Fresh[id] = since = now; }
                if (now - since > 1.2f) { Fresh.Remove(id); Served.Add(id); }
                var graphic = d as UnityEngine.UI.Graphic;
                if (_sceneMod != null)
                {
                    One[0] = d;
                    try { (graphic != null ? _dressGraphic : _dressRenderer).Invoke(_sceneMod, One); }
                    catch (TargetInvocationException e)
                    {
                        Served.Add(id);
                        Plugin.Log.LogWarning("Рисунок " + d.name + " остался как был: " + e.InnerException.Message);
                    }
                    One[0] = null;
                }
                if (graphic != null && !portrait)
                {
                    portrait = Big(d);
                }
            }
            if (portrait && _hairOnly != null) { _hairOnly.Wake(); Slim(); }
        }

        private static readonly List<Behaviour> Bigs = new List<Behaviour>();
        private static float _stale; // the look has changed: the portrait has to be dressed anew, not before this time; 0 when it is done

        // The portrait on the character page. Once dressed it shows a picture of the mod that dresses it, under another name.
        private static bool Big(Behaviour d)
        {
            var graphic = d as UnityEngine.UI.Graphic;
            Texture t = graphic == null ? null : graphic.mainTexture;
            if (t == null || !PortraitName(t.name)) { return false; }
            if (!Bigs.Contains(d)) { Bigs.Add(d); }
            return true;
        }

        internal static bool PortraitName(string name) { return name == "H001" || name == "ElvenWatcher_PortraitOverride"; }

        // That mod passes by what is not on the screen. If the outfit was changed with the page closed, it is woken in the very frame the
        // page opens, or the old outfit would be seen there.
        private static void Portrait(float now)
        {
            if (_stale <= 0f || now < _stale || _hairOnly == null) { return; }
            for (int i = Bigs.Count - 1; i >= 0; i--)
            {
                if (Bigs[i] == null) { Bigs.RemoveAt(i); continue; }
                if (!Bigs[i].isActiveAndEnabled) { continue; }
                _stale = 0f;
                _hairOnly.Wake();
                Slim();
                return;
            }
        }

        private static void Born(Behaviour __instance)
        {
            if (__instance == null) { return; }
            if (Known.Add(__instance.GetInstanceID())) { Drawn.Add(__instance); }
            _born = true;
            Served.Remove(__instance.GetInstanceID());
            Fresh.Remove(__instance.GetInstanceID());
        }

        private static void Drawings(float now)
        {
            bool look = _lookDrawings;
            _lookDrawings = false;
            if (Scenes.Count == 0) { return; }
            if (Direct)
            {
                if (look) { _wakeUntil = now + 1.2f; Served.Clear(); Fresh.Clear(); }
                // the whole search only after another scene, outfit or hair colour, and once in a minute for what has slipped through
                if (now <= _wakeUntil || (now - _lastWake > 60f && !Fighting))
                {
                    if (now < _nextWake) { return; }
                    _lastWake = now;
                    _nextWake = now + 0.5f;
                    foreach (Neighbour n in Scenes) { n.Wake(); }
                    Slim();
                    foreach (Behaviour d in Drawn) { if (d != null && d.isActiveAndEnabled) { Big(d); } }
                    return;
                }
                Serve(now);
                return;
            }
            int marks = 17;
            for (int i = Drawn.Count - 1; i >= 0; i--)
            {
                Behaviour d = Drawn[i];
                if (d == null) { Drawn.RemoveAt(i); continue; }
                if (d.isActiveAndEnabled) { marks = marks * 31 + d.GetInstanceID(); }
            }
            if (look || _born || marks != _marks) { _wakeUntil = now + 1.2f; _nextWake = 0f; }
            _born = false;
            _marks = marks;
            bool rare = now - _lastWake > 5f && !Fighting;
            if (!(now <= _wakeUntil && now >= _nextWake) && !rare) { return; }
            _lastWake = now;
            _nextWake = now + 0.25f;
            foreach (Neighbour n in Scenes) { n.Wake(); }
            Slim();
        }

        private static bool Fighting { get { return Companions.Battle != null && Companions.Battle.isOpen; } }

        // The dressed portrait stays twice in memory, for the card and for the processor; the second copy is never used.
        private static void Slim()
        {
            var t = _portrait == null || _portraitMod == null ? null : _portrait.GetValue(_portraitMod) as Texture2D;
            if (t != null && t.isReadable) { t.Apply(false, true); }
        }

        // For every material it meets, the scene mod asks the disk whether there is a mask of that name. The list of masks is enough.
        internal static class Masks
        {
            private static readonly HashSet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            internal static void Install(BaseUnityPlugin mod)
            {
                string dir = Path.Combine(Path.GetDirectoryName(mod.Info.Location), "assets", "masks");
                MethodInfo m = mod.GetType().GetMethod("Replacement", Any);
                if (m == null || m.ReturnType != typeof(Texture2D) || m.GetParameters().Length != 3 || !typeof(Texture).IsAssignableFrom(m.GetParameters()[0].ParameterType) || !Directory.Exists(dir)) { return; }
                foreach (string f in Directory.GetFiles(dir, "*.png")) { All.Add(Path.GetFileNameWithoutExtension(f)); }
                new Harmony("user.elvenwatcher.tweaks.calm").Patch(m, new HarmonyMethod(typeof(Masks).GetMethod("Before", Any)));
            }

            private static bool Before(Texture __0, ref Texture2D __result)
            {
                if (__0 != null && All.Contains(__0.name)) { return true; }
                __result = null;
                return false;
            }
        }
    }

    // The engine prepares and runs OnGUI of every component several times a frame, even when it draws nothing. So the windows are
    // drawn by a component of their own, which is switched on only while there is something to see.
    internal class Painter : MonoBehaviour
    {
        internal Action Draw;

        private void OnGUI() { if (Draw != null) { Draw(); } }
    }
}
