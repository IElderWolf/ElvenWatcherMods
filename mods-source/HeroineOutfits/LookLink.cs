using System;
using System.Reflection;
using UnityEngine;

namespace ElvenWatcherMods
{
    // Takes the window style from Elven Watcher Tweaks when that mod is installed; otherwise everything stays plain.
    internal static class LookLink
    {
        private static bool _searched;
        private static Func<GUISkin, GUISkin> _skin;
        private static Func<float> _scale;

        private static void Search()
        {
            if (_searched) { return; }
            _searched = true;
            BepInEx.PluginInfo info;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("user.elvenwatcher.tweaks", out info) || info.Instance == null) { return; }
            MethodInfo skin = info.Instance.GetType().GetMethod("GameSkin", new[] { typeof(GUISkin) }), scale = info.Instance.GetType().GetMethod("GameScale", Type.EmptyTypes);
            if (skin == null || scale == null) { return; }
            _skin = (Func<GUISkin, GUISkin>)Delegate.CreateDelegate(typeof(Func<GUISkin, GUISkin>), skin);
            _scale = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), scale);
        }

        internal static void Message(string text, float y)
        {
            Search();
            float s = _scale != null ? _scale() : Mathf.Max(1f, Screen.height / 1080f * 1.25f);
            Matrix4x4 old = GUI.matrix;
            GUISkin plain = GUI.skin;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            if (_skin != null) { GUI.skin = _skin(plain); }
            GUI.Box(new Rect(Screen.width / s / 2f - 170f, y, 340f, 28f), text);
            GUI.skin = plain;
            GUI.matrix = old;
        }
    }
}
