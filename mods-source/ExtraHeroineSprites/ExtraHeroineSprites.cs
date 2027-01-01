using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

[BepInPlugin("user.elvenwatcher.extraheroine", "Elven Watcher Extra Heroine Sprites", "1.0.0")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed class ExtraHeroineSprites : BaseUnityPlugin
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    readonly HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
    object heroine;
    FieldInfo appliedField, sheetsField, outfitField, hairField;
    MethodInfo apply;
    float nextScan;

    void Awake()
    {
        try
        {
            Type type = Type.GetType("HeroineOutfits.Plugin, HeroineOutfits", true);
            heroine = type.GetField("Instance", Flags).GetValue(null);
            if (heroine == null) throw new InvalidOperationException("HeroineOutfits is not ready");
            appliedField = type.GetField("_applied", Flags);
            sheetsField = type.GetField("_sheets", Flags);
            outfitField = type.GetField("_outfit", Flags);
            hairField = type.GetField("_hair", Flags);
            apply = type.GetMethod("Apply", Flags);
            var masks = (Dictionary<string, byte[]>)type.GetMethod("get_Masks", Flags).Invoke(heroine, null);
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(Path.GetDirectoryName(Info.Location), "hair.masks")), Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "EWO1") throw new InvalidDataException("Invalid masks");
                int count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                    masks[name] = r.ReadBytes(r.ReadInt32());
                    names.Add(name);
                }
            }
            Logger.LogInfo("Extra heroine masks loaded: " + names.Count);
        }
        catch (Exception e) { heroine = null; Logger.LogError(e); }
    }

    void Update()
    {
        if (heroine == null || Time.realtimeSinceStartup < nextScan) return;
        nextScan = Time.realtimeSinceStartup + 1f;
        string outfit = ((ConfigEntry<string>)outfitField.GetValue(heroine)).Value;
        string hair = ((ConfigEntry<string>)hairField.GetValue(heroine)).Value;
        if (string.IsNullOrEmpty(outfit) && string.IsNullOrEmpty(hair)) return;
        var applied = (HashSet<Texture2D>)appliedField.GetValue(heroine);
        var sheets = (Dictionary<string, byte[]>)sheetsField.GetValue(heroine);
        foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            if (t == null || !names.Contains(t.name) || applied.Contains(t)) continue;
            if (!sheets.ContainsKey(t.name) && string.IsNullOrEmpty(hair)) continue;
            try { apply.Invoke(heroine, new object[] { t }); }
            catch (Exception e) { Logger.LogError(e); }
        }
    }
}
