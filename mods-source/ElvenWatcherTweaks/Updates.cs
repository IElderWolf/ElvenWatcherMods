using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UI.NekokoUI;
using UI.NekokoUI.MainMenu;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // Once at the start the set asks GitHub, in the background, which release is the latest. When it is newer than the installed one,
    // a small plate appears in a free corner of the title menu, and only there. Nothing is downloaded before the button is pressed;
    // then the launcher is fetched and checked, the game closes, and the launcher does the rest.
    internal static class Updates
    {
        // The release this build is meant for: for those who have no mark left by the launcher, or try a build before its release.
        internal const string Built = "v1.6.0";
        private const string Repo = "https://github.com/IElderWolf/ElvenWatcherMods", Api = "https://api.github.com/repos/IElderWolf/ElvenWatcherMods/releases/latest", LauncherName = "ElvenWatcherLauncher.exe";

        internal static ConfigEntry<bool> Enabled;

        private static readonly object Gate = new object();
        private static string _installed = Built, _latest, _message, _ready; // what the other thread has found
        private static bool _busy, _asked, _hidden;
        private static string _launcher;

        private static float _title = -1f;
        private static NekokoMainUiHandle _menu;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("Updates", "CheckAtStart", true, Lang.T("При запуске игры спрашивать GitHub, нет ли новой версии модов, и сообщать о ней в главном меню. Сам мод ничего не скачивает и не ставит."));
            try
            {
                string mark = Path.Combine(Paths.ConfigPath, "ElvenWatcherMods.version");
                if (File.Exists(mark)) { _installed = Newer(File.ReadAllText(mark).Trim(), Built); }
            }
            catch (IOException) { }
            if (Enabled.Value) { Check(false); }
        }

        internal static string Installed { get { return _installed; } }

        // --- numbers ---

        private static Version Number(string tag)
        {
            Version v;
            return tag != null && Regex.IsMatch(tag, @"\Av\d+\.\d+\.\d+\z") && Version.TryParse(tag.Substring(1), out v) ? v : null;
        }

        internal static string Newer(string a, string b)
        {
            Version x = Number(a), y = Number(b);
            return x == null ? b : y == null ? a : x > y ? a : b;
        }

        internal static bool IsNew(string latest, string installed)
        {
            Version x = Number(latest), y = Number(installed);
            return x != null && (y == null || x > y);
        }

        // The answer of GitHub: the number of the release and the checksum of the launcher in it.
        internal static bool Read(string json, out string tag, out string digest)
        {
            Match t = Regex.Match(json, "(?<!\\\\)\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            Match d = Regex.Match(json, "(?<!\\\\)\"name\"\\s*:\\s*\"" + Regex.Escape(LauncherName) + "\"(?:(?!\"browser_download_url\").)*?\"digest\"\\s*:\\s*\"sha256:([0-9a-f]{64})\"", RegexOptions.Singleline);
            tag = t.Success ? t.Groups[1].Value : null;
            digest = d.Success ? d.Groups[1].Value : null;
            return Number(tag) != null;
        }

        // --- the other thread ---

        internal static void Check(bool asked)
        {
            lock (Gate)
            {
                if (_busy) { return; }
                _busy = true;
                _asked = asked;
                _message = asked ? Lang.T("Проверяю обновления модов…") : null;
            }
            _hidden = false;
            ThreadPool.QueueUserWorkItem(o =>
            {
                string tag = null, trouble = null;
                try { tag = Latest(); if (Number(tag) == null) { trouble = "непонятный ответ GitHub"; } }
                catch (Exception e) { trouble = e.Message; }
                lock (Gate)
                {
                    _busy = false;
                    if (trouble == null) { _latest = tag; }
                    _message = !asked ? null : trouble != null ? Lang.T("Не удалось проверить обновления. Попробуйте позже.") : null;
                }
                Plugin.Log.LogInfo(trouble != null ? "Обновления не проверены: " + trouble : "Версия модов: " + _installed + ", последняя на GitHub: " + tag);
            });
        }

        // The page of the latest release sends to the page with its number. Unlike questions to the programming interface of GitHub,
        // which are counted and which the launcher needs itself, this may be asked at every start.
        internal static string Latest()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(Repo + "/releases/latest");
            request.UserAgent = "ElvenWatcherTweaks";
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 15000;
            using (WebResponse answer = request.GetResponse())
            {
                string to = answer.Headers["Location"] ?? "";
                return to.Substring(to.LastIndexOf('/') + 1);
            }
        }

        private static byte[] Get(string url, int most)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "ElvenWatcherTweaks";
            request.Timeout = request.ReadWriteTimeout = 15000;
            using (WebResponse answer = request.GetResponse())
            using (Stream from = answer.GetResponseStream())
            using (var to = new MemoryStream())
            {
                var b = new byte[16384];
                int n;
                while ((n = from.Read(b, 0, b.Length)) > 0)
                {
                    to.Write(b, 0, n);
                    if (to.Length > most) { throw new InvalidDataException("слишком большой ответ"); }
                }
                return to.ToArray();
            }
        }

        private static string Sum(byte[] data) { using (SHA256 h = SHA256.Create()) { return BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); } }

        // The launcher of that very release, kept beside the launcher's own settings.
        private static void Fetch()
        {
            lock (Gate)
            {
                if (_busy) { return; }
                _busy = true;
                _message = Lang.T("Скачиваю лаунчер…");
            }
            string root = Paths.GameRootPath;
            ThreadPool.QueueUserWorkItem(o =>
            {
                string ready = null;
                try
                {
                    string tag, digest;
                    if (!Read(Encoding.UTF8.GetString(Get(Api, 4 << 20)), out tag, out digest) || digest == null) { throw new InvalidDataException("в релизе нет лаунчера"); }
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ElvenWatcherLauncher"), file = Path.Combine(dir, LauncherName);
                    Directory.CreateDirectory(dir);
                    if (!File.Exists(file) || Sum(File.ReadAllBytes(file)) != digest)
                    {
                        byte[] data = Get(Repo + "/releases/download/" + tag + "/" + LauncherName, 20 << 20);
                        if (Sum(data) != digest) { throw new InvalidDataException("контрольная сумма лаунчера не совпала"); }
                        File.WriteAllBytes(file, data);
                    }
                    File.WriteAllText(Path.Combine(dir, "game-path.txt"), root); // so that the launcher opens with this game
                    ready = file;
                }
                catch (Exception e) { Plugin.Log.LogWarning("Лаунчер не скачан: " + e.Message); }
                lock (Gate)
                {
                    _busy = false;
                    _ready = ready;
                    _message = ready == null ? Lang.T("Не удалось скачать лаунчер. Он есть на странице релиза.") : Lang.T("Закрываю игру…");
                }
            });
        }

        // --- on the game's thread ---

        internal static void Title(NekokoMainUiHandle menu) { _menu = menu; _title = Time.unscaledTime; }

        internal static bool OnTitle { get { return _title >= 0f && Time.unscaledTime - _title < 0.3f; } }

        internal static bool Shown
        {
            get
            {
                if (_ready != null && _launcher == null) { Leave(); }
                if (_hidden) { return false; }
                return _asked || (OnTitle && Enabled.Value && IsNew(_latest, _installed));
            }
        }

        // Started through the Explorer, the launcher does not count as a part of the game, and Steam sees that the game has ended.
        private static void Leave()
        {
            _launcher = _ready;
            Application.quitting += () =>
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _launcher + "\"") { UseShellExecute = false }); }
                catch (Exception e) { Plugin.Log.LogError("Лаунчер не открылся: " + e.Message); }
            };
            Application.Quit();
        }

        private const float Width = 300f;
        private static Rect _place = new Rect(0f, 0f, Width, 74f);
        private static float _nextPlace;
        private static readonly Vector3[] Corners = new Vector3[4];

        internal static void Draw(float scale)
        {
            float w = Screen.width / scale, h = Screen.height / scale;
            if (Event.current.type == EventType.Layout && Time.unscaledTime >= _nextPlace) { _nextPlace = Time.unscaledTime + 1f; Place(w, h, scale); }
            string latest, message;
            bool busy;
            lock (Gate) { latest = _latest; message = _message; busy = _busy; }
            bool news = IsNew(latest, _installed), title = OnTitle;
            GUI.Box(_place, GUIContent.none);
            string text = message ?? (news ? Lang.T("Вышло обновление модов ") + latest + Lang.T("\nСейчас стоит ") + _installed : Lang.T("Моды обновлены, версия ") + _installed);
            if (message == null && !title) { text += Lang.T("\nОбновить можно из главного меню"); }
            GUI.Label(new Rect(_place.x + 10f, _place.y + 6f, Width - 20f, 34f), text);
            float y = _place.yMax - 30f;
            if (!busy && _ready == null)
            {
                if (title && latest != null && GUI.Button(new Rect(_place.x + 8f, y, 92f, 24f), news ? Lang.T("Обновить") : Lang.T("Лаунчер"))) { Fetch(); }
                if (latest != null && GUI.Button(new Rect(_place.x + 104f, y, 92f, 24f), Lang.T("Что нового"))) { Application.OpenURL(Repo + "/releases/tag/" + latest); }
                if (GUI.Button(new Rect(_place.x + 200f, y, 92f, 24f), news ? Lang.T("Позже") : Lang.T("Закрыть"))) { _hidden = true; _asked = false; }
            }
        }

        // The first corner where the plate covers none of the menu's buttons.
        private static void Place(float w, float h, float scale)
        {
            var taken = new List<Rect>();
            if (OnTitle && _menu != null)
            {
                Canvas canvas = _menu.GetComponentInParent<Canvas>();
                Camera eye = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
                foreach (NekokoButtonHandle b in _menu.GetComponentsInChildren<NekokoButtonHandle>())
                {
                    var r = b.transform as RectTransform;
                    if (r == null) { continue; }
                    r.GetWorldCorners(Corners);
                    Vector2 a = RectTransformUtility.WorldToScreenPoint(eye, Corners[0]), c = RectTransformUtility.WorldToScreenPoint(eye, Corners[2]);
                    taken.Add(Rect.MinMaxRect(Mathf.Min(a.x, c.x) / scale, h - Mathf.Max(a.y, c.y) / scale, Mathf.Max(a.x, c.x) / scale, h - Mathf.Min(a.y, c.y) / scale));
                }
            }
            _place = Free(taken, w, h);
        }

        internal static Rect Free(List<Rect> taken, float w, float h)
        {
            const float gap = 14f, tall = 74f;
            var corners = new[] { new Vector2(w - Width - gap, gap), new Vector2(gap, gap), new Vector2(w - Width - gap, h - tall - gap), new Vector2(gap, h - tall - gap) };
            foreach (Vector2 c in corners)
            {
                var r = new Rect(c.x, c.y, Width, tall);
                if (!taken.Exists(t => t.Overlaps(r))) { return r; }
            }
            return new Rect(corners[0].x, corners[0].y, Width, tall);
        }
    }

    [HarmonyPatch(typeof(NekokoMainMenuSub), "DoUpdate")]
    internal static class TitleMenu
    {
        private static bool _failed;

        private static void Postfix(Ecs.EntityCollector<NekokoMainUiHandle, UiDisplayCmpt> ____handleCollector)
        {
            if (_failed) { return; }
            try
            {
                if (____handleCollector.T1List.Count > 0 && ____handleCollector.T2List[0].isOn && ____handleCollector.T2List[0].isWork) { Updates.Title(____handleCollector.T1List[0]); }
            }
            catch (Exception e) { _failed = true; Plugin.Log.LogWarning("Главное меню не найдено, об обновлениях не сообщаю: " + e.Message); }
        }
    }
}
