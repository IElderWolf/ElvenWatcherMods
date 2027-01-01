using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Spine.Unity;
using UnityEngine;

[BepInPlugin("user.elvenwatcher.portraithairfix", "Elven Watcher Portrait Hair Fix", "1.0.0")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed class PortraitHairFix : BaseUnityPlugin
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static;
    private object plugin;
    private FieldInfo outfitField, hairField, sheetsField;
    private MethodInfo masksMethod, decode, tint, findHair;
    private Texture2D replacement;
    private string look;
    private byte[] original;
    private float nextScan;
    private sealed class Binding
    {
        public Texture source, previousOverride, previousMapping;
        public bool hadMapping;
    }
    private readonly Dictionary<SkeletonGraphic, Binding> bound =
        new Dictionary<SkeletonGraphic, Binding>();

    private void Awake()
    {
        try
        {
            Type t = Type.GetType("HeroineOutfits.Plugin, HeroineOutfits", true);
            plugin = t.GetField("Instance", Flags).GetValue(null);
            outfitField = t.GetField("_outfit", Flags);
            hairField = t.GetField("_hair", Flags);
            sheetsField = t.GetField("_sheets", Flags);
            masksMethod = t.GetMethod("get_Masks", Flags);
            decode = t.GetMethod("Decode", Flags);
            tint = t.GetMethod("Tint", Flags);
            findHair = t.Assembly.GetType("HeroineOutfits.HairColour", true).GetMethod("Find", Flags);
            original = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Info.Location), "H001.png"));
            if (plugin == null) throw new InvalidOperationException("HeroineOutfits is not ready");
        }
        catch (Exception e) { plugin = null; Logger.LogError(e); }
    }

    private void Update()
    {
        if (plugin == null || Time.realtimeSinceStartup < nextScan) return;
        nextScan = Time.realtimeSinceStartup + 0.5f;
        string outfit = ((ConfigEntry<string>)outfitField.GetValue(plugin)).Value ?? "";
        string hair = ((ConfigEntry<string>)hairField.GetValue(plugin)).Value ?? "";
        string key = outfit + "\n" + hair;
        if (outfit.Length == 0 && hair.Length == 0) { Clear(); return; }
        try
        {
            foreach (SkeletonGraphic graphic in Resources.FindObjectsOfTypeAll<SkeletonGraphic>())
            {
                if (graphic == null || !graphic.gameObject.scene.IsValid() || !graphic.isActiveAndEnabled) continue;
                Binding binding;
                if (!bound.TryGetValue(graphic, out binding))
                {
                    Texture source = graphic.mainTexture;
                    if (source == null || source.name != "H001") continue;
                    binding = new Binding { source = source, previousOverride = graphic.OverrideTexture };
                    binding.hadMapping = graphic.CustomTextureOverride.TryGetValue(source, out binding.previousMapping);
                    bound.Add(graphic, binding);
                }
                if (replacement == null || look != key)
                {
                    var sheets = (Dictionary<string, byte[]>)sheetsField.GetValue(plugin);
                    byte[] image = original;
                    if (outfit.Length != 0 && !sheets.TryGetValue("H001", out image)) continue;
                    var pixels = (Color32[])decode.Invoke(null, new object[] { image, 2048, 2048 });
                    if (pixels == null) continue;
                    object colour = findHair.Invoke(null, new object[] { hair });
                    if (colour != null)
                    {
                        var masks = (Dictionary<string, byte[]>)masksMethod.Invoke(plugin, null);
                        var mask = (Color32[])decode.Invoke(null, new object[] { masks["H001"], 2048, 2048 });
                        if (mask != null) tint.Invoke(null, new object[] { pixels, mask, colour, true });
                    }
                    var fresh = new Texture2D(2048, 2048, TextureFormat.RGBA32, false);
                    fresh.name = "ElvenWatcher_PortraitOverride";
                    fresh.hideFlags = HideFlags.HideAndDontSave;
                    fresh.SetPixels32(pixels);
                    fresh.Apply(false, false);
                    Texture2D old = replacement;
                    replacement = fresh;
                    look = key;
                    foreach (var item in bound)
                    {
                        if (item.Key == null) continue;
                        item.Key.OverrideTexture = replacement;
                        item.Key.CustomTextureOverride[item.Value.source] = replacement;
                    }
                    if (old != null) Destroy(old);
                    Logger.LogInfo("Portrait texture updated: " + outfit + ", hair " + hair);
                }
                graphic.OverrideTexture = replacement;
                graphic.CustomTextureOverride[binding.source] = replacement;
            }
        }
        catch (Exception e) { Logger.LogError(e); nextScan = Time.realtimeSinceStartup + 5f; }
    }

    private void Clear()
    {
        foreach (var item in bound)
        {
            if (item.Key == null) continue;
            if (item.Key.OverrideTexture == replacement) item.Key.OverrideTexture = item.Value.previousOverride;
            if (item.Value.hadMapping) item.Key.CustomTextureOverride[item.Value.source] = item.Value.previousMapping;
            else item.Key.CustomTextureOverride.Remove(item.Value.source);
        }
        bound.Clear();
        if (replacement != null) Destroy(replacement);
        replacement = null;
        look = null;
    }
    private void OnDestroy() { Clear(); }
}
