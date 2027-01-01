using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield.Appearance;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // What flies behind an arrow - ribbons, sparks, glow - in the colours of ice. Used arrows are shot again by other skills, so
    // everything changed here is remembered and put back before the next flight.
    internal static class IceTrail
    {
        private class Part
        {
            internal Renderer Look;
            internal Material[] Usual, Cold;
            internal Gradient Ribbon, ColdRibbon;
            internal ParticleSystem Sparks;
            internal ParticleSystem.MinMaxGradient Start, ColdStart, Life, ColdLife, Tail, ColdTail;
            internal Material TailUsual, TailCold;
            internal Color Tint;
        }

        private static readonly Dictionary<GolemHandle, List<Part>> Known = new Dictionary<GolemHandle, List<Part>>();
        private static readonly HashSet<GolemHandle> Now = new HashSet<GolemHandle>();
        private static readonly Dictionary<Material, Material> Cold = new Dictionary<Material, Material>();
        private static readonly Dictionary<Texture, Texture> Grey = new Dictionary<Texture, Texture>();
        private static bool _failed, _told;

        internal static void Put(GolemHandle arrow)
        {
            if (_failed || arrow == null || !Now.Add(arrow)) { return; }
            try
            {
                List<Part> parts;
                if (!Known.TryGetValue(arrow, out parts)) { Known[arrow] = parts = Find(arrow); }
                foreach (Part p in parts) { Set(p, true); }
            }
            catch (Exception e) { Fail(e); }
        }

        internal static void Off(GolemHandle arrow)
        {
            if (arrow == null || !Now.Remove(arrow)) { return; }
            List<Part> parts;
            if (!Known.TryGetValue(arrow, out parts)) { return; }
            try { foreach (Part p in parts) { Set(p, false); } }
            catch (Exception e) { Fail(e); }
        }

        private static void Fail(Exception e)
        {
            _failed = true;
            Plugin.Log.LogWarning("След стрел Focused Flurry остался обычного цвета: " + e.Message);
        }

        private static List<Part> Find(GolemHandle arrow)
        {
            var parts = new List<Part>();
            foreach (Renderer r in arrow.GetComponentsInChildren<Renderer>(true))
            {
                if (r == arrow.sp || r == arrow.shadowSp) { continue; } // the arrow itself is painted elsewhere
                var p = new Part { Look = r };
                var sprite = r as SpriteRenderer;
                if (sprite != null) { p.Tint = sprite.color; parts.Add(p); continue; }
                p.Usual = r.sharedMaterials;
                p.Cold = p.Usual.Select(Freeze).ToArray();
                var trail = r as TrailRenderer;
                var line = r as LineRenderer;
                if (trail != null) { p.Ribbon = trail.colorGradient; }
                if (line != null) { p.Ribbon = line.colorGradient; }
                if (p.Ribbon != null) { p.ColdRibbon = Paint(p.Ribbon, Ice); }
                var dust = r as ParticleSystemRenderer;
                if (dust != null)
                {
                    p.Sparks = r.GetComponent<ParticleSystem>();
                    p.TailUsual = dust.trailMaterial;
                    p.TailCold = Freeze(p.TailUsual);
                }
                if (p.Sparks != null)
                {
                    // one of the colours that are multiplied together is ice, the others only lose their own hue
                    p.Start = p.Sparks.main.startColor;
                    p.ColdStart = Paint(p.Start, Ice);
                    p.Life = p.Sparks.colorOverLifetime.color;
                    p.ColdLife = Paint(p.Life, Plain);
                    p.Tail = p.Sparks.trails.colorOverLifetime;
                    p.ColdTail = Paint(p.Tail, Plain);
                }
                parts.Add(p);
            }
            if (!_told)
            {
                _told = true;
                Plugin.Log.LogInfo("След стрел Focused Flurry: " + (parts.Count == 0 ? "отдельных частей нет" : string.Join("; ", parts.Select(p => p.Look.GetType().Name + " " + p.Look.name + (p.Usual == null ? "" : " [" + string.Join(", ", p.Usual.Select(m => m == null ? "-" : m.name + "/" + m.shader.name).ToArray()) + "]")).ToArray())));
            }
            return parts;
        }

        private static void Set(Part p, bool ice)
        {
            if (p.Look == null) { return; }
            var sprite = p.Look as SpriteRenderer;
            if (sprite != null) { sprite.color = ice ? Ice(p.Tint) : p.Tint; return; }
            p.Look.sharedMaterials = ice ? p.Cold : p.Usual;
            var trail = p.Look as TrailRenderer;
            var line = p.Look as LineRenderer;
            if (trail != null) { trail.colorGradient = ice ? p.ColdRibbon : p.Ribbon; }
            if (line != null) { line.colorGradient = ice ? p.ColdRibbon : p.Ribbon; }
            if (p.Sparks == null) { return; }
            var dust = (ParticleSystemRenderer)p.Look;
            if (p.TailUsual != null) { dust.trailMaterial = ice ? p.TailCold : p.TailUsual; }
            ParticleSystem.MainModule main = p.Sparks.main;
            main.startColor = ice ? p.ColdStart : p.Start;
            ParticleSystem.ColorOverLifetimeModule life = p.Sparks.colorOverLifetime;
            if (life.enabled) { life.color = ice ? p.ColdLife : p.Life; }
            ParticleSystem.TrailModule tail = p.Sparks.trails;
            if (tail.enabled) { tail.colorOverLifetime = ice ? p.ColdTail : p.Tail; }
        }

        // --- colours ---

        // Strength and transparency stay (glowing colours are stronger than 1), the hue becomes a pale icy blue.
        internal static Color Ice(Color c)
        {
            float v = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), t = Mathf.Clamp01(v);
            return new Color(v * (0.30f + 0.25f * t), v * (0.74f + 0.14f * t), v, c.a);
        }

        internal static Color Plain(Color c)
        {
            float v = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return new Color(v * 0.88f, v * 0.97f, v, c.a);
        }

        private static Gradient Paint(Gradient g, Func<Color, Color> how)
        {
            if (g == null) { return null; }
            var n = new Gradient { mode = g.mode };
            n.SetKeys(g.colorKeys.Select(k => new GradientColorKey(how(k.color), k.time)).ToArray(), g.alphaKeys);
            return n;
        }

        private static ParticleSystem.MinMaxGradient Paint(ParticleSystem.MinMaxGradient g, Func<Color, Color> how)
        {
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Color: return new ParticleSystem.MinMaxGradient(how(g.color));
                case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(how(g.colorMin), how(g.colorMax));
                case ParticleSystemGradientMode.TwoGradients: return new ParticleSystem.MinMaxGradient(Paint(g.gradientMin, how), Paint(g.gradientMax, how));
                default: return new ParticleSystem.MinMaxGradient(Paint(g.gradient, how)) { mode = g.mode };
            }
        }

        private static readonly string[] NotPictures = { "norm", "bump", "mask", "noise", "flow", "distort", "dissol", "ramp" };

        private static Material Freeze(Material m)
        {
            if (m == null) { return null; }
            Material n;
            if (Cold.TryGetValue(m, out n) && n != null) { return n; }
            n = new Material(m) { name = m.name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            Shader s = m.shader;
            for (int i = 0; i < s.GetPropertyCount(); i++)
            {
                string name = s.GetPropertyName(i), low = name.ToLowerInvariant();
                UnityEngine.Rendering.ShaderPropertyType kind = s.GetPropertyType(i);
                if (kind == UnityEngine.Rendering.ShaderPropertyType.Color) { n.SetColor(name, Plain(m.GetColor(name))); }
                else if (kind == UnityEngine.Rendering.ShaderPropertyType.Texture && !NotPictures.Any(low.Contains))
                {
                    var t = m.GetTexture(name) as Texture2D;
                    if (t != null) { n.SetTexture(name, Bleach(t)); }
                }
            }
            return Cold[m] = n;
        }

        // The drawing without its own hue, so that it takes on the ice. Big sheets are left as they are.
        private static Texture Bleach(Texture2D t)
        {
            Texture ready;
            if (Grey.TryGetValue(t, out ready) && ready != null) { return ready; }
            if (t.width * t.height > 1024 * 1024) { return Grey[t] = t; }
            RenderTexture old = RenderTexture.active, r = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var n = new Texture2D(t.width, t.height, TextureFormat.RGBA32, t.mipmapCount > 1) { filterMode = t.filterMode, wrapModeU = t.wrapModeU, wrapModeV = t.wrapModeV, name = t.name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            try
            {
                Graphics.Blit(t, r);
                RenderTexture.active = r;
                n.ReadPixels(new Rect(0f, 0f, t.width, t.height), 0, 0);
            }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(r); }
            Color32[] px = n.GetPixels32();
            for (int i = 0; i < px.Length; i++) { byte v = Math.Max(px[i].r, Math.Max(px[i].g, px[i].b)); px[i] = new Color32(v, v, v, px[i].a); }
            n.SetPixels32(px);
            n.Apply(true, true);
            return Grey[t] = n;
        }
    }
}
