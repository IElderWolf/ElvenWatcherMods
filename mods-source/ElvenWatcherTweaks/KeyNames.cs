using System;
using HarmonyLib;
using UI.NekokoUI.GameOptions;

namespace ElvenWatcherTweaks
{
    // The game reads keys by their place on the keyboard, in any layout, but shows their names in the current Windows
    // layout: with Russian on, Q becomes Й. Letters and digits are now always named as on an English keyboard; for all
    // other keys the game has fixed names of its own.
    [HarmonyPatch(typeof(KeyBindingRuntime), "GetDisplayText", new[] { typeof(string) })]
    internal static class EnglishKeyNames
    {
        private const string Keyboard = "<Keyboard>/";

        private static bool Prefix(string path, ref string __result)
        {
            if (path == null || path.Length != Keyboard.Length + 1 || !path.StartsWith(Keyboard, StringComparison.Ordinal)) { return true; }
            __result = path.Substring(Keyboard.Length).ToUpperInvariant();
            return false;
        }
    }
}
