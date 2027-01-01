using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.Player;
using HarmonyLib;
using Nekoko;
using TMPro;
using UI.NekokoUI;
using UI.NekokoUI.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace ElvenWatcherTweaks
{
    // Keys 1-5 on the game's own skill page: five more binding slots under RMB, Q, E and R. They join the page's list of slots, so
    // the choice of skills, the swapping and the automatic place for a newly learned skill are the game's own. Only where a choice
    // is kept differs: in the mod's settings, so that a save stays readable without the mod.
    internal static class ExtraSlots
    {
        internal static bool Ready;

        private const float GameScale = 0.68f, OwnScale = 0.60f, GameRow = -357f, OwnRow = -408.5f, OwnCentre = -201.3f, OwnStep = 62f;
        private const float SlotInColumn = -293.1f; // where the slot stands in its column; the list of skills opens above it

        private static readonly List<SkillBindingAssetHandle> Own = new List<SkillBindingAssetHandle>();
        private static readonly List<TextMeshProUGUI> Signs = new List<TextMeshProUGUI>();

        internal static int SlotOf(AbilityCorrespondButton button)
        {
            int slot = (int)button - ExtraSkills.FirstButton;
            return slot >= 0 && slot < ExtraSkills.Slots ? slot : -1;
        }

        internal static void Add(InventoryHandle bag)
        {
            SkillTreeInventoryPanelHandle panel = bag.skillTreeInventoryPanelHandle;
            List<SkillBindingAssetHandle> slots = panel.skillBindingHandles;
            if (!ExtraSkills.Enabled.Value || slots == null || slots.Any(s => s != null && Own.Contains(s))) { return; }
            if (slots.Count != 4 || slots.Any(s => s == null)) { throw new InvalidOperationException("на странице навыков ожидалось 4 кнопки, найдено " + slots.Count); }
            Own.Clear();
            Signs.Clear();
            SkillBindingAssetHandle source = slots[3];
            var made = new List<SkillBindingAssetHandle>();
            int order = slots.Max(s => s.transform.GetSiblingIndex());
            for (int i = 0; i < ExtraSkills.Slots; i++)
            {
                bool was = source.gameObject.activeSelf;
                source.gameObject.SetActive(false); // the copy does not wake up before it is cleaned
                GameObject copy;
                try { copy = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent, false); }
                finally { source.gameObject.SetActive(was); }
                copy.name = "EW_Slot" + (i + 1);
                copy.transform.SetSiblingIndex(order + 1 + i);
                SkillBindingAssetHandle slot = copy.GetComponent<SkillBindingAssetHandle>();
                slot.bindingContext = new SkillBindingContext { abilityType = PlayerAbilityType.Keyboard, correspondButton = (AbilityCorrespondButton)(ExtraSkills.FirstButton + i), skillName = "", spriteName = "" };
                slot.skillContexts.Clear();
                foreach (UI.NekokoUI.GameOptions.KeyIconView k in copy.GetComponentsInChildren<UI.NekokoUI.GameOptions.KeyIconView>(true))
                {
                    TextMeshProUGUI sign = k.text != null ? k.text : k.GetComponentInChildren<TextMeshProUGUI>(true);
                    var place = (RectTransform)k.transform;
                    // on the corner of the slot: there is no room above it
                    place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
                    place.anchoredPosition = new Vector2(-24f, SlotInColumn + 25f);
                    place.localScale = new Vector3(0.8f, 0.8f, 1f);
                    UnityEngine.Object.DestroyImmediate(k);
                    if (sign == null) { continue; }
                    sign.gameObject.SetActive(true);
                    Signs.Add(sign);
                }
                Graphic back = copy.GetComponent<Graphic>();
                if (back != null) { back.raycastTarget = false; } // the tall column must not lie over the game's row
                copy.SetActive(true);
                made.Add(slot);
            }
            Own.AddRange(made);
            for (int i = 0; i < 4; i++) { Put((RectTransform)slots[i].transform, ((RectTransform)slots[i].transform).anchoredPosition.x, GameRow, GameScale); }
            for (int i = 0; i < made.Count; i++) { Put((RectTransform)made[i].transform, OwnCentre + (i - (ExtraSkills.Slots - 1) / 2f) * OwnStep, OwnRow, OwnScale); }
            slots.AddRange(made);
            // The game switches clicks on and off only for the buttons in the window's list; a copy outside it stays off for good.
            int buttons = 0;
            foreach (SkillBindingAssetHandle slot in made)
            {
                // the slot itself and the nine ready rows of its list of skills
                foreach (NekokoButtonHandle button in slot.GetComponentsInChildren<NekokoButtonHandle>(true))
                {
                    if (button.ui == null || bag.buttonHandles.Contains(button)) { continue; }
                    NekokoUiFunc.SetWorkButtonHandle(button);
                    button.ui.isWork = bag.lastWorkState;
                    bag.buttonHandles.Add(button);
                    buttons++;
                }
            }
            Name();
            Ready = true;
            Plugin.Log.LogInfo("На страницу навыков добавлены кнопки 1-5, нажимаемых частей: " + buttons);
        }

        private static void Put(RectTransform column, float x, float y, float scale)
        {
            column.localScale = new Vector3(scale, scale, 1f);
            column.anchoredPosition = new Vector2(x, y - SlotInColumn * scale);
        }

        private static void Name()
        {
            for (int i = 0; i < Signs.Count && i < ExtraSkills.Slots; i++) { if (Signs[i] != null) { Signs[i].text = ExtraSkillsWindow.KeyName(ExtraSkills.Keys[i].Value); } }
        }

        // --- where the choice is kept ---

        // true: done here, the game has nothing to write
        internal static bool Save(List<AbilityProgressionContext> skills, int job, AbilityCorrespondButton button, string skill)
        {
            int slot = SlotOf(button);
            if (slot < 0)
            {
                // the skill goes to one of the game's buttons and leaves ours
                string[] kept = ExtraSkills.Get(job);
                int at = string.IsNullOrEmpty(skill) ? -1 : Array.IndexOf(kept, skill);
                if (at >= 0) { ExtraSkills.Set(job, at, ""); }
                return false;
            }
            foreach (AbilityProgressionContext s in skills.Where(s => s != null && s.isBound && s.abilityName == skill))
            {
                s.abilityType = PlayerAbilityType.Other;
                s.correspondButton = AbilityCorrespondButton.LeftMouse;
                s.isBound = false;
            }
            ExtraSkills.Set(job, slot, skill ?? "");
            return true;
        }

        internal static bool Clear(int job, AbilityCorrespondButton button)
        {
            int slot = SlotOf(button);
            if (slot < 0) { return false; }
            ExtraSkills.Set(job, slot, "");
            return true;
        }

        internal static void Load(SkillTreeInventoryPanelHandle panel, int job, List<AbilityProgressionContext> skills, Dictionary<string, AbilityProgressionDefinition> defs, GlobalDefinitionContainerCmpt all)
        {
            if (panel.skillTreePadIndex != job) { return; }
            Name();
            string[] kept = ExtraSkills.Get(job);
            foreach (SkillBindingAssetHandle handle in panel.skillBindingHandles)
            {
                if (handle == null) { continue; }
                int slot = SlotOf(handle.bindingContext.correspondButton);
                if (slot >= 0) { Fill(handle.bindingContext, kept[slot], skills, defs, all); }
            }
        }

        internal static void Fill(SkillBindingContext to, string name, List<AbilityProgressionContext> skills, Dictionary<string, AbilityProgressionDefinition> defs, GlobalDefinitionContainerCmpt all)
        {
            to.skillName = to.spriteName = "";
            to.skillNumber = to.level = 0;
            AbilityProgressionDefinition def;
            AbilityProgressionContext skill = string.IsNullOrEmpty(name) ? null : skills.Find(s => s != null && s.abilityName == name && s.level > 0 && !s.isBound);
            if (skill == null || !defs.TryGetValue(name, out def) || def.noBinding) { return; }
            to.skillName = name;
            to.level = Mathf.Clamp(skill.level, 0, def.MaxLevel);
            to.skillNumber = def.GetAbilityIdAtLevel(to.level);
            SpellSystem.Definition.AbilityDefinition ability;
            if (all.abilityDict.TryGetValue(to.skillNumber, out ability)) { to.spriteName = ability.abilityActiveIconName ?? ""; }
        }
    }

    // Before the game prepares the page: it then connects our slots together with its own.
    [HarmonyPatch(typeof(InventoryControllerSub), "InjectSkillTreeHandle")]
    internal static class ExtraSlotsAdd
    {
        private static void Prefix(InventoryHandle handle)
        {
            try { ExtraSlots.Add(handle); }
            catch (Exception e) { Plugin.Log.LogError("Кнопки 1-5 на страницу навыков не добавлены, они остаются в F8: " + e); }
        }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "SaveBindingToProfile")]
    internal static class ExtraSlotsSave
    {
        private static bool Prefix(int skillTreePadIndex, AbilityCorrespondButton button, string skillName, PlayerProfileCmpt ____playerProfile)
        {
            return !ExtraSlots.Save(ExtraSkills.Learned(____playerProfile, skillTreePadIndex), skillTreePadIndex, button, skillName);
        }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "ClearBindingInProfile")]
    internal static class ExtraSlotsClear
    {
        private static bool Prefix(int skillTreePadIndex, AbilityCorrespondButton button) { return !ExtraSlots.Clear(skillTreePadIndex, button); }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "LoadBindingsForPage")]
    internal static class ExtraSlotsLoad
    {
        private static void Postfix(int skillTreePadIndex, Ecs.EntityCollector<InventoryHandle, UI.NekokoUI.UiDisplayCmpt> ____inventoryCollector, PlayerProfileCmpt ____playerProfile, GlobalDefinitionContainerCmpt ____globalDefinitionContainer)
        {
            if (!ExtraSlots.Ready) { return; }
            ExtraSlots.Load(____inventoryCollector.T1List[0].skillTreeInventoryPanelHandle, skillTreePadIndex, ExtraSkills.Learned(____playerProfile, skillTreePadIndex), ExtraSkills.Defs(____playerProfile, skillTreePadIndex), ____globalDefinitionContainer);
        }
    }
}
