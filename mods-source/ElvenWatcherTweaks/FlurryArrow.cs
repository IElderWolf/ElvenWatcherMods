using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield.Appearance;
using Battlefield.Projectile;
using HarmonyLib;
using SpellSystem.Definition;
using SpellSystem.Node;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // The bursts of Focused Flurry have arrows of their own: the plain arrow of the bow, smaller and blue. They fly the same way.
    // The game keeps used arrows and shoots them again, so an arrow gets its own colours back before its next flight.
    internal static class FlurryArrow
    {
        internal const int Number = 990301, Skill = Flurry.Shot;
        private const int Plain = 184; // the arrow of the game's Multishot, which the burst is made from
        internal const float Size = 0.75f;

        private static readonly Dictionary<Sprite, Sprite> Blue = new Dictionary<Sprite, Sprite>(), Usual = new Dictionary<Sprite, Sprite>();
        private static bool _failed;

        // After the arrows got their longer way, before the game turns the tables into running rules.
        internal static void Make(Dictionary<int, ProjectileDefinition> arrows)
        {
            if (arrows.ContainsKey(Number)) { return; }
            ProjectileDefinition a = NewSkills.Copy(arrows[Plain]);
            a.number = Number;
            a.title = "Focused Flurry";
            arrows[Number] = a;
        }

        internal static void Use(Dictionary<int, AbilityDefinition> abilities, Dictionary<int, ProjectileDefinition> arrows)
        {
            if (!arrows.ContainsKey(Number)) { return; }
            for (int i = 0; i < 3; i++)
            {
                AbilityDefinition a;
                if (!abilities.TryGetValue(Skill + i, out a)) { continue; }
                foreach (InstantiateProjectileNode shot in NewSkills.Nodes<InstantiateProjectileNode>(a).Where(n => n.ammoName == Plain)) { shot.ammoName = Number; shot.scale *= Size; }
            }
        }

        internal static void Restore(GolemHandle handle)
        {
            Sprite usual;
            if (handle == null || handle.sp == null || handle.sp.sprite == null || !Usual.TryGetValue(handle.sp.sprite, out usual)) { return; }
            handle.sp.sprite = usual;
        }

        internal static void Dress(GolemAppearanceCmpt look, GolemHandle handle)
        {
            if (_failed || handle == null || handle.sp == null || handle.sp.sprite == null) { return; }
            try
            {
                Sprite usual = handle.sp.sprite, blue;
                if (!Blue.TryGetValue(usual, out blue) || blue == null)
                {
                    blue = Blue[usual] = Repaint(usual);
                    Usual[blue] = usual;
                }
                handle.sp.sprite = look.originalSprite = blue;
            }
            catch (Exception e) { _failed = true; Plugin.Log.LogWarning("Стрелы Focused Flurry остались обычного цвета: " + e.Message); }
        }

        private static Sprite Repaint(Sprite s)
        {
            Color[] pixels;
            int w, h;
            NewSkills.Read(s, out pixels, out w, out h);
            Vector2 pivot = s.pivot - s.textureRectOffset;
            return NewSkills.Paint(pixels, w, h, "EW_FlurryArrow", Ice, s.pixelsPerUnit, new Vector2(pivot.x / w, pivot.y / h));
        }

        private static readonly float[] At = { 0f, 0.5f, 0.72f, 0.86f, 1f };
        private static readonly Color[] Shades = { new Color(0.04f, 0.10f, 0.42f), new Color(0.10f, 0.36f, 0.86f), new Color(0.22f, 0.62f, 1f), new Color(0.58f, 0.88f, 1f), new Color(0.93f, 0.99f, 1f) };

        // Light and shadow of the drawing stay, every colour turns into a shade of blue.
        internal static Color Ice(Color c)
        {
            float v = Mathf.Clamp01(c.r * 0.299f + c.g * 0.587f + c.b * 0.114f);
            int i = 0;
            while (i < At.Length - 2 && v > At[i + 1]) { i++; }
            float t = (v - At[i]) / (At[i + 1] - At[i]);
            Color a = Shades[i], b = Shades[i + 1];
            return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, c.a);
        }
    }

    [HarmonyPatch(typeof(NekokoNodeFunction), "SetProjectileAppearance")]
    internal static class FlurryArrowLook
    {
        private static void Prefix(GolemHandle handle)
        {
            FlurryArrow.Restore(handle);
            IceTrail.Off(handle);
        }

        private static void Postfix(GolemAppearanceCmpt appearance, ProjectileDefinition ammoDef, GolemHandle handle)
        {
            if (ammoDef.number != FlurryArrow.Number) { return; }
            FlurryArrow.Dress(appearance, handle);
            IceTrail.Put(handle);
        }
    }
}
