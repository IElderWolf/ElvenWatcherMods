using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

[BepInPlugin("user.elvenwatcher.lowhealth", "Elven Watcher Low Health Outfits", "1.0.0")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed class LowHealthSupport : BaseUnityPlugin
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static;
    private readonly HashSet<string> names = new HashSet<string>(StringComparer.Ordinal)
    {
        "射手血量25%以下", "戰士血量25%以下", "法師血量25%",
        "戰士放傷害技能4", "戰士集氣4", "弓箭放傷害技能4",
        "弓箭集氣4", "法師放傷害技能4", "法師集氣4"
    };
    private object heroine;
    private FieldInfo appliedField, sheetsField, outfitField, hairField;
    private MethodInfo apply;
    private float nextScan;

    private void Awake()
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
            string path = Path.Combine(Path.GetDirectoryName(Info.Location), "hair.masks");
            using (var reader = new BinaryReader(File.OpenRead(path), Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "EWO1")
                    throw new InvalidDataException("Invalid hair masks");
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    string name = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                    masks[name] = reader.ReadBytes(reader.ReadInt32());
                }
            }
            Logger.LogInfo("Low-health masks loaded.");
        }
        catch (Exception e) { heroine = null; Logger.LogError(e); }
    }

    private void Update()
    {
        if (heroine == null || Time.realtimeSinceStartup < nextScan) return;
        nextScan = Time.realtimeSinceStartup + 1f;
        var outfit = (ConfigEntry<string>)outfitField.GetValue(heroine);
        var hair = (ConfigEntry<string>)hairField.GetValue(heroine);
        if (string.IsNullOrEmpty(outfit.Value) && string.IsNullOrEmpty(hair.Value)) return;
        var applied = (HashSet<Texture2D>)appliedField.GetValue(heroine);
        var sheets = (Dictionary<string, byte[]>)sheetsField.GetValue(heroine);
        foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            if (texture == null || !names.Contains(texture.name) || applied.Contains(texture)) continue;
            if (!sheets.ContainsKey(texture.name) && string.IsNullOrEmpty(hair.Value)) continue;
            try
            {
                apply.Invoke(heroine, new object[] { texture });
                Logger.LogInfo("Low-health sheet processed: " + texture.name);
            }
            catch (Exception e) { Logger.LogError(e); }
        }
    }
}
