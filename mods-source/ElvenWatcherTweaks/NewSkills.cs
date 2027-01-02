using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.Player;
using BepInEx.Configuration;
using HarmonyLib;
using Nekoko;
using Orz.IO;
using SpellSystem;
using SpellSystem.Condition;
using SpellSystem.Definition;
using SpellSystem.Node;
using UI.NekokoUI.Inventory;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // New skills for the sword and the bow, put together from parts of the game's own skills: each one is a copy of an
    // existing skill with other numbers, effects or arrows. They live only in memory; the save keeps just their names and levels.
    internal class NewSkill
    {
        internal string Key;          // name in the save
        internal int Job;             // 1 sword, 2 bow, 3 staff
        internal string Node;         // the node of the skill page that is copied
        internal string Picture;      // the node whose icon is used, when it is not the copied one
        internal float Hue;           // shift of the icon colour, 0..1
        internal int Id;              // first of three ability numbers
        internal int[] Base;          // the skill each level is copied from
        internal float[] Cooldown;
        internal int[] Sp;
        internal string Title;
        internal string[] Text;
        internal bool Passive;        // works without a button
        internal Action<AbilityDefinition, int> Change;

        internal string Icon { get { return Key + "_icon"; } }
    }

    internal static class NewSkills
    {
        private const int Paralysis = 42, SlowDown = 23, GuardianShield = 125, BloodBuff = 105;
        private const int LifeBuff = 990200, CryBuff = 990210;
        internal static readonly int[] Price = { 3, 5, 7 };

        internal static ConfigEntry<bool> Enabled;
        internal static bool Ready; // the definitions are in place in this session

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("NewSkills", "Enabled", true, Lang.T("Новые навыки воина и лучника. Вступает в силу после перезапуска игры."));
        }

        private static readonly float[] LifeSpeed = { 0.10f, 0.15f, 0.20f }, LifeHeal = { 0.03f, 0.04f, 0.05f }, LifeTime = { 12f, 14f, 16f };
        private static readonly float[] ThunderHit = { 3f, 4f, 5f }, FanHit = { 0.9f, 1.1f, 1.3f }, WhirlHit = { 0.6f, 0.75f, 0.9f }, WhirlHeal = { 0.05f, 0.075f, 0.1f };
        private static readonly int[] ThunderStun = { 6, 8, 10 }, FanArrows = { 5, 7, 9 }, FanSlow = { 6, 8, 10 };
        private static readonly float[] CryAttack = { 0.15f, 0.2f, 0.3f }, CryDefence = { 0.3f, 0.45f, 0.6f }, CryTime = { 10f, 12f, 14f }, SwordHit = { 3f, 4f, 5f };

        internal static readonly NewSkill[] All = First().Concat(MoreSkills.Sword()).Concat(MoreSkills.Bow()).Concat(MoreSkills.Staff()).OrderBy(s => s.Passive).ToArray();

        private static NewSkill[] First()
        {
            return new[]
        {
            new NewSkill
            {
                Key = "EW_ArrowsOfLife", Job = 2, Node = "暗殺", Hue = 0.33f, Id = 990101, Base = new[] { 424, 425, 426 },
                Cooldown = new[] { 30f, 28f, 26f }, Sp = new[] { 30, 30, 30 }, Title = "Arrows of Life",
                Text = Each(i => "Increases " + Word("ATK SPD") + " by " + Num(Pct(LifeSpeed[i])) + " and every hit restores " + Word("HP") + " equal to " + Num(Pct(LifeHeal[i])) + " of " + Word("ATK") + ". Lasts " + Num(LifeTime[i] + "s") + "."),
                Change = (a, i) => { AddModifierNode add = Nodes<AddModifierNode>(a).First(n => n.target == SpellGladiatorTarget.Owner); add.modifierNumber = LifeBuff + i; add.duration = LifeTime[i]; }
            },
            new NewSkill
            {
                Key = "EW_ThunderArrow", Job = 2, Node = "火藥箭", Hue = 0.5f, Id = 990104, Base = new[] { 377, 378, 379 },
                Cooldown = new[] { 12f, 11f, 10f }, Sp = new[] { 22, 24, 26 }, Title = "Thunder Arrow",
                Text = Each(i => "Arrow explodes on hit, dealing DMG equal to " + Num(Pct(ThunderHit[i])) + " of " + Word("ATK") + " and inflicting " + Num(ThunderStun[i] + " stacks") + " of " + Bad("Paralysis") + "."),
                Change = (a, i) => { Hit(a, ThunderHit[i]); AfterDamage(a, Donor(352, Paralysis), ThunderStun[i], 0f); }
            },
            new NewSkill
            {
                Key = "EW_ArrowFan", Job = 2, Node = "鋒矢", Hue = 0.6f, Id = 990107, Base = new[] { 391, 392, 393 },
                Cooldown = new[] { 9f, 8f, 7f }, Sp = new[] { 18, 20, 22 }, Title = "Arrow Fan",
                Text = Each(i => "Shoot " + Num(FanArrows[i].ToString()) + " arrows in a wide fan. Each deals DMG equal to " + Num(Pct(FanHit[i])) + " of " + Word("ATK") + " and inflicts " + Num(FanSlow[i] + " stacks") + " of " + Bad("SPD Down") + " for " + Num("4s") + "."),
                Change = (a, i) =>
                {
                    Hit(a, FanHit[i]);
                    Fan(a, FanArrows[i], 8f);
                    Remove(a, n => n is AddModifierNode);
                    AfterDamage(a, Donor(355, SlowDown), FanSlow[i], 4f);
                }
            },
            new NewSkill
            {
                Key = Flurry.Key, Job = 2, Node = "多重矢", Hue = 0.45f, Id = Flurry.Id, Base = new[] { 396, 397, 398 },
                Cooldown = new[] { 10f, 9f, 8f }, Sp = new[] { 20, 20, 20 }, Title = "Focused Flurry",
                Text = Each(i => "Basic Attacks that hit grant " + Num("1 stack") + " of " + Word("Focus") + ", up to " + Num(Flurry.Full.ToString()) + ". At " + Num(Flurry.Full + " stacks") + ", spend them all: for " + Num(Flurry.Lasts[i] + "s") + ", increases " + Word("ATK SPD") + " by " + Num(Pct(Flurry.Speed[i])) + " and each Basic Attack fires a burst of " + Num(Flurry.Arrows + " arrows") + ", small and blue, straight ahead. Each arrow deals DMG equal to " + Num(Pct(Flurry.Hit[i])) + " of " + Word("ATK") + ". Forked Arrow cannot trigger during this effect."),
                Change = (a, i) => Flurry.Change(a, i, _abilities, _modifiers)
            },
            new NewSkill
            {
                Key = FrostShot.Key, Job = 2, Node = "寒冰箭矢", Hue = 0.07f, Id = FrostShot.Id, Base = new[] { 404, 405, 406 }, Passive = true,
                Cooldown = new float[3], Sp = new int[3], Title = "Frost Shot",
                Text = Each(i => Word("Passive.") + " Basic Attacks and arrow skills slow enemies by " + Num(Pct(FrostShot.Layers[i] * FrostShot.PerLayer)) + " for " + Num(FrostShot.Lasts + "s") + ", or by " + Num(Pct(FrostShot.Layers[i] * 2 * FrostShot.PerLayer)) + " on a critical hit. Arrows hit " + Bad("slowed") + " or " + Bad("frozen") + " enemies with " + Num("+" + Pct(FrostShot.Bonus[i])) + " " + Word("ATK") + "."),
                Change = (a, i) => FrostShot.Change(a, i, _modifiers)
            },
            new NewSkill
            {
                Key = "EW_BloodWhirl", Job = 1, Node = "旋風斬", Hue = 0.95f, Id = 990110, Base = new[] { 299, 300, 301 },
                Cooldown = new[] { 12f, 11f, 10f }, Sp = new[] { 20, 22, 24 }, Title = "Blood Whirlwind",
                Text = Each(i => "Spin and slash " + Num((5 + i * 2) + " times") + ". Each hit deals DMG equal to " + Num(Pct(WhirlHit[i])) + " of " + Word("ATK") + " and heals you for " + Num(Pct(WhirlHeal[i])) + " of the damage dealt."),
                Change = (a, i) =>
                {
                    Hit(a, WhirlHit[i]);
                    foreach (SendDamageNode d in Nodes<SendDamageNode>(a))
                    {
                        d.openVampireCount = true;
                        d.vampireSpellTarget = SpellGladiatorTarget.Owner;
                        d.vampireAdjustment = AdjustmentFactor.Percent;
                        d.vampirePercentValue = new SingleSpellArgument(WhirlHeal[i]);
                    }
                }
            },
            new NewSkill
            {
                Key = OpenWounds.Key, Job = 1, Node = "嗜血狂暴", Hue = 0.93f, Id = OpenWounds.Id, Base = new[] { 328, 329, 330 }, Passive = true,
                Cooldown = new float[3], Sp = new int[3], Title = "Open Wounds",
                Text = Each(i => Word("Passive.") + " Sword hits inflict " + Num("1 stack") + " of " + Bad("Bleed") + " for " + Num(OpenWounds.Lasts + "s") + ", up to " + Num(OpenWounds.Full.ToString()) + ". Each stack deals DMG equal to " + Num(Pct(OpenWounds.PerStack[i])) + " of " + Word("ATK") + " every second and ignores " + Word("DEF") + ". When an enemy has " + Num(OpenWounds.Full + " stacks") + ", gain " + Word("Blood Might") + " for " + Num(OpenWounds.Lasts + "s") + ": " + Num("+" + Pct(OpenWounds.Attack[i])) + " " + Word("ATK") + " and your hits inflict all " + Num(OpenWounds.Full + " stacks") + " at once."),
                Change = (a, i) => OpenWounds.Change(a, i, _modifiers)
            },
            new NewSkill
            {
                Key = "EW_WarCry", Job = 1, Node = "咆嘯", Hue = 0.15f, Id = 990113, Base = new[] { 347, 348, 349 },
                Cooldown = new[] { 30f, 28f, 26f }, Sp = new[] { 30, 30, 30 }, Title = "War Cry",
                Text = Each(i => "You and nearby " + Word("allies") + " gain " + Num("+" + Pct(CryAttack[i])) + " " + Word("ATK") + " and " + Num("+" + Pct(CryDefence[i])) + " " + Word("DEF") + " for " + Num(CryTime[i] + "s") + ". Also removes " + Word("debuffs") + "."),
                Change = MakeWarCry
            },
            new NewSkill
            {
                Key = "EW_LesserJudgment", Job = 1, Node = "狂暴", Hue = 0.55f, Id = 990116, Base = new[] { 365, 366, 367 },
                Cooldown = new[] { 14f, 13f, 12f }, Sp = new[] { 30, 30, 30 }, Title = "Lesser Judgment",
                Text = Each(i => "Summon a sword from above to strike forward, dealing DMG equal to " + Num(Pct(SwordHit[i])) + " of " + Word("ATK") + " and briefly inflicting " + Bad("Paralysis") + "."),
                Change = (a, i) =>
                {
                    Hit(a, SwordHit[i]);
                    foreach (InstantiateAnticipateAndProjectileNode n in Nodes<InstantiateAnticipateAndProjectileNode>(a)) { n.Xscale *= 0.75f; n.Yscale *= 0.75f; n.ammoScale *= 0.75f; n.targetDist *= 0.8f; }
                }
            }
        };
        }

        // --- texts in the game's own markup ---

        internal static string[] Each(Func<int, string> line) { return new[] { line(0), line(1), line(2) }; }

        internal static string Pct(float part) { return (part * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%"; }

        internal static string Num(string s) { return "C[6]" + s + "C[E]"; }

        internal static string Word(string s) { return "C[5]" + s + "C[E]"; }

        internal static string Bad(string s) { return "C[7]" + s + "C[E]"; }

        // --- building blocks ---

        private static Dictionary<int, AbilityDefinition> _abilities;
        private static Dictionary<int, ModifierDefinition> _modifiers;

        internal static T Copy<T>(T source)
        {
            var box = new ProtobufSerializer();
            T copy = box.Deserialize<T>(box.Serialize(source));
            if (copy == null) { throw new InvalidOperationException("не скопировалось: " + typeof(T).Name); }
            return copy;
        }

        internal static IEnumerable<T> Nodes<T>(AbilityDefinition a) where T : BaseSpellAssemblyNode { return a.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<T>(); }

        internal static void Remove(AbilityDefinition a, Predicate<BaseSpellAssemblyNode> what) { foreach (AbilitySensorDefinition s in a.sensorDefinitions) { s.behaviourNodes.RemoveAll(what); } }

        internal static void Hit(AbilityDefinition a, float partOfAttack)
        {
            int changed = 0;
            foreach (SendDamageNode d in Nodes<SendDamageNode>(a))
            {
                var value = (SingleSpellArgument)d.damage;
                SpellArgument argument = value.argument;
                if (argument.stablePropertyKey != StablePropertyKey.Damage) { continue; }
                argument.applyStablePropertyKeyValue = partOfAttack;
                value.argument = argument;
                changed++;
            }
            if (changed == 0) { throw new InvalidOperationException("нет удара в умении " + a.abilityNumber); }
        }

        internal static AbilityDefinition Ability(int number) { return _abilities[number]; }

        internal static AddModifierNode Donor(int ability, int modifier) { return Copy(Nodes<AddModifierNode>(_abilities[ability]).First(n => n.modifierNumber == modifier)); }

        // Puts an effect on whoever the skill has just hit.
        internal static void AfterDamage(AbilityDefinition a, AddModifierNode effect, int layers, float seconds)
        {
            effect.layer = layers;
            if (seconds > 0f) { effect.useCustomizeDuration = true; effect.duration = seconds; }
            foreach (OverrideModifierDefinition o in effect.overrideModifierDefinitions) { o.modifyLayerAmount = layers; }
            foreach (AbilitySensorDefinition s in a.sensorDefinitions)
            {
                int at = s.behaviourNodes.FindIndex(n => n is SendDamageNode);
                if (at >= 0) { s.behaviourNodes.Insert(at + 1, Copy(effect)); }
            }
        }

        internal static void Fan(AbilityDefinition a, int arrows, float step)
        {
            foreach (AbilitySensorDefinition s in a.sensorDefinitions)
            {
                int at = s.behaviourNodes.FindIndex(n => n is InstantiateProjectileNode);
                if (at < 0) { continue; }
                var arrow = (InstantiateProjectileNode)s.behaviourNodes[at];
                s.behaviourNodes.RemoveAll(n => n is InstantiateProjectileNode);
                for (int i = 0; i < arrows; i++)
                {
                    InstantiateProjectileNode one = Copy(arrow);
                    one.targetOffsetAngle = (i - (arrows - 1) / 2f) * step;
                    s.behaviourNodes.Insert(at + i, one);
                }
            }
        }

        private static void MakeWarCry(AbilityDefinition a, int i)
        {
            AbilityDefinition guardian = _abilities[373];
            // The roar's own wave goes; the invisible circle that finds allies comes from Guardian.
            AbilitySensorDefinition cast = a.sensorDefinitions.First(s => s.behaviourNodes.Any(n => n is InstantiateProjectileNode));
            int at = cast.behaviourNodes.FindIndex(n => n is InstantiateProjectileNode);
            InstantiateProjectileNode circle = Copy(Nodes<InstantiateProjectileNode>(guardian).First(n => n.ammoName == 168));
            circle.scale = 4f;
            cast.behaviourNodes[at] = circle;
            cast.behaviourNodes.RemoveAll(n => n is InstantiateEffectNode && ((InstantiateEffectNode)n).effect == "Howl1");
            a.sensorDefinitions.RemoveAll(s => s.behaviourNodes.Any(n => n is SendDamageNode));

            AbilitySensorDefinition onAlly = Copy(guardian.sensorDefinitions.First(s => s.behaviourNodes.Any(n => n is AddModifierNode && ((AddModifierNode)n).modifierNumber == GuardianShield)));
            AddModifierNode gift = onAlly.behaviourNodes.OfType<AddModifierNode>().First(n => n.modifierNumber == GuardianShield);
            gift.modifierNumber = CryBuff + i;
            gift.duration = CryTime[i];
            a.sensorDefinitions.Add(onAlly);
            AddModifierNode self = Copy(gift);
            self.target = SpellGladiatorTarget.Owner;
            cast.behaviourNodes.Insert(cast.behaviourNodes.IndexOf(circle), self);
        }

        internal static ModifyStablePropertyNode Property(ModifierDefinition m, StablePropertyKey key) { return m.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<ModifyStablePropertyNode>().First(n => n.propertyKey == key); }

        private static void Share(ModifyStablePropertyNode node, float value) { SetShare((SingleSpellArgument)node.spellArgument, value); }

        internal static void SetShare(SingleSpellArgument single, float value)
        {
            SpellArgument argument = single.argument;
            argument.applyStablePropertyKeyValue = value;
            single.argument = argument;
        }

        private static void MakeModifiers()
        {
            for (int i = 0; i < 3; i++)
            {
                ModifierDefinition life = Copy(_modifiers[BloodBuff]);
                life.modifierNumber = LifeBuff + i;
                Share(Property(life, StablePropertyKey.AttackSpeed), LifeSpeed[i]);
                Share(Property(life, StablePropertyKey.StealHealth), LifeHeal[i]);
                _modifiers[life.modifierNumber] = life;

                ModifierDefinition cry = Copy(_modifiers[GuardianShield]);
                cry.modifierNumber = CryBuff + i;
                cry.miscTag = life.miscTag; // shown among the active effects
                ModifyStablePropertyNode defence = Property(cry, StablePropertyKey.Defense);
                Share(defence, CryDefence[i]);
                InsertAfter(cry, defence, AttackShare(_modifiers, CryAttack[i]));
                _modifiers[cry.modifierNumber] = cry;
            }
        }

        // "+x% ATK", shaped after the game's own "+x% DEF".
        internal static ModifyStablePropertyNode AttackShare(Dictionary<int, ModifierDefinition> modifiers, float part)
        {
            ModifyStablePropertyNode attack = Copy(Property(modifiers[GuardianShield], StablePropertyKey.Defense));
            attack.propertyKey = StablePropertyKey.Damage;
            var single = (SingleSpellArgument)attack.spellArgument;
            SpellArgument argument = single.argument;
            argument.stablePropertyKey = StablePropertyKey.Damage;
            argument.applyStablePropertyKeyValue = part;
            single.argument = argument;
            return attack;
        }

        internal static void InsertAfter(ModifierDefinition m, BaseSpellAssemblyNode after, BaseSpellAssemblyNode added)
        {
            foreach (var s in m.sensorDefinitions)
            {
                int at = s.behaviourNodes.IndexOf(after);
                if (at >= 0) { s.behaviourNodes.Insert(at + 1, added); return; }
            }
            throw new InvalidOperationException("не найдено место для усиления");
        }

        internal static void Cost(AbilityDefinition a, int sp)
        {
            int changed = 0;
            foreach (UnstablePropertyValidator v in a.validator.OfType<UnstablePropertyValidator>().Where(v => v.unstablePropertyKey == UnstablePropertyKey.SkillPoint)) { SetNumber((SingleSpellArgument)v.spellArgument, sp); changed++; }
            foreach (SendSkillPointModificationNode n in Nodes<SendSkillPointModificationNode>(a).Where(n => n.modificationType == ModificationType.Decrease)) { SetNumber((SingleSpellArgument)n.sp, sp); changed++; }
            if (changed != 2) { throw new InvalidOperationException("цена умения " + a.abilityNumber + " не найдена"); }
        }

        private static void SetNumber(SingleSpellArgument value, float number)
        {
            SpellArgument argument = value.argument;
            argument.numberValue = number;
            value.argument = argument;
        }

        // Everything is built first and added only when all of it worked.
        internal static void Install(Dictionary<int, AbilityDefinition> abilities, Dictionary<int, ModifierDefinition> modifiers)
        {
            if (Ready || !Enabled.Value) { return; }
            _abilities = new Dictionary<int, AbilityDefinition>(abilities);
            _modifiers = new Dictionary<int, ModifierDefinition>(modifiers);
            MakeModifiers();
            SecondWind.MakeModifiers(_modifiers);
            Surge.MakeModifiers(_modifiers);
            foreach (NewSkill skill in All)
            {
                for (int i = 0; i < 3; i++)
                {
                    AbilityDefinition a = Copy(_abilities[skill.Base[i]]);
                    a.abilityNumber = skill.Id + i;
                    a.abilityTitle = skill.Title + " " + (i + 1);
                    a.abilityCoolDown = skill.Cooldown[i];
                    a.abilityUiTitleKey = skill.Key + "_T" + (i + 1);
                    a.abilityUiDescribeKey = skill.Key + "_D" + (i + 1);
                    a.abilityActiveIconName = skill.Icon;
                    a.abilityDisableIconName = skill.Icon + "_off";
                    Cost(a, skill.Sp[i]);
                    skill.Change(a, i);
                    if (_abilities.ContainsKey(a.abilityNumber)) { throw new InvalidOperationException("номер умения занят: " + a.abilityNumber); }
                    _abilities[a.abilityNumber] = a;
                }
            }
            foreach (KeyValuePair<int, ModifierDefinition> m in _modifiers) { if (!modifiers.ContainsKey(m.Key)) { modifiers[m.Key] = m.Value; } }
            foreach (KeyValuePair<int, AbilityDefinition> a in _abilities) { if (!abilities.ContainsKey(a.Key)) { abilities[a.Key] = a.Value; } }
            Ready = true;
        }

        internal static AbilityProgressionDefinition Progression(NewSkill skill)
        {
            return new AbilityProgressionDefinition
            {
                tier = AbilityTier.Advanced,
                levels = Enumerable.Range(0, 3).Select(i => new AbilityLevelRow { abilityId = skill.Id + i, cooldownSec = skill.Cooldown[i], spCost = skill.Sp[i], upgradePoint = Price[i] }).ToList(),
                mutexWith = new List<string>(),
                noBinding = skill.Passive,
                spellGuiKind = skill.Passive ? BattlefieldPanel.SpellGuiKind.None : SpellGuiKindNormal
            };
        }

        private static BattlefieldPanel.SpellGuiKind SpellGuiKindNormal { get { return BattlefieldPanel.SpellGuiKind.Normal; } }

        internal static void AddTexts(LocalizationContainerCmpt loc)
        {
            if (!Ready || loc == null) { return; }
            foreach (Dictionary<string, string> words in loc.dictionary.Values)
            {
                foreach (NewSkill skill in All)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        words[skill.Key + "_T" + (i + 1)] = skill.Title + " Lv." + (i + 1);
                        words[skill.Key + "_D" + (i + 1)] = skill.Text[i];
                    }
                }
                words[Flurry.NotReady] = "Not enough Focus";
            }
        }

        // --- skill page ---

        internal static void AddNodes(InventoryHandle handle, SpriteContainerCmpt sprites)
        {
            foreach (SkillTreePadHandle pad in handle.skillTreeInventoryPanelHandle.skillTreePadHandles)
            {
                foreach (NewSkill skill in All.Where(s => s.Job == pad.skillTreeType))
                {
                    if (pad.skillHandles.Any(h => h != null && h.abilityKey == skill.Key)) { continue; }
                    AbilityNodeHandle source = pad.skillHandles.First(h => h != null && h.abilityKey == skill.Node);
                    GameObject copy = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent);
                    copy.name = skill.Key;
                    AbilityNodeHandle node = copy.GetComponent<AbilityNodeHandle>();
                    node.abilityKey = skill.Key;
                    Sprite on, off;
                    Icons(skill, skill.Picture == null ? source : pad.skillHandles.First(h => h != null && h.abilityKey == skill.Picture), sprites, out on, out off);
                    if (node.activeImg != null) { node.activeImg.sprite = on; }
                    if (node.unActiveImg != null) { node.unActiveImg.sprite = off; }
                    pad.skillHandles.Add(node);
                }
            }
        }

        // The icon of the copied node in another colour, so that the two can be told apart.
        private static void Icons(NewSkill skill, AbilityNodeHandle source, SpriteContainerCmpt sprites, out Sprite on, out Sprite off)
        {
            if (sprites.spriteDictionary.TryGetValue(skill.Icon, out on) && sprites.spriteDictionary.TryGetValue(skill.Icon + "_off", out off) && on != null && off != null) { return; }
            Sprite original = source.activeImg.sprite;
            on = off = original;
            try
            {
                Color[] pixels;
                int w, h;
                Read(original, out pixels, out w, out h);
                on = Paint(pixels, w, h, skill.Icon, c => Shift(c, skill.Hue), original.pixelsPerUnit);
                off = Paint(pixels, w, h, skill.Icon + "_off", c => { float g = c.grayscale * 0.7f; return new Color(g, g, g, c.a); }, original.pixelsPerUnit);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Значок навыка " + skill.Title + " остался обычным: " + e.Message); }
            SkillLook.Icon(sprites, skill.Icon, on);
            SkillLook.Icon(sprites, skill.Icon + "_off", off);
        }

        internal static Color Shift(Color c, float by)
        {
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            Color r = Color.HSVToRGB(Mathf.Repeat(h + by, 1f), s, v);
            r.a = c.a;
            return r;
        }

        internal static void Read(Sprite sprite, out Color[] pixels, out int w, out int h)
        {
            Rect part = sprite.packed && sprite.packingMode == SpritePackingMode.Tight ? sprite.rect : sprite.textureRect;
            Texture2D sheet = sprite.texture;
            RenderTexture canvas = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            try
            {
                Graphics.Blit(sheet, canvas);
                RenderTexture.active = canvas;
                w = Mathf.RoundToInt(part.width);
                h = Mathf.RoundToInt(part.height);
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(part.x, part.y, w, h), 0, 0);
                pixels = copy.GetPixels();
                UnityEngine.Object.Destroy(copy);
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(canvas);
            }
        }

        internal static Sprite Paint(Color[] pixels, int w, int h, string name, Func<Color, Color> how, float pixelsPerUnit, Vector2? pivot = null)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            t.SetPixels(pixels.Select(how).ToArray());
            t.Apply(false, false);
            Sprite s = Sprite.Create(t, new Rect(0f, 0f, w, h), pivot ?? new Vector2(0.5f, 0.5f), pixelsPerUnit);
            s.name = name;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }
    }

    // The game turns all definitions into running rules here, once, after loading.
    [HarmonyPatch(typeof(AbilitySub), "LoadSpellSensor")]
    internal static class NewSkillDefinitions
    {
        private static void Prefix(GlobalDefinitionContainerCmpt ____globalDefinitionContainer)
        {
            try
            {
                NewSkills.Install(____globalDefinitionContainer.abilityDict, ____globalDefinitionContainer.modifierDict);
                if (NewSkills.Ready) { Plugin.Log.LogInfo("Новые навыки добавлены: " + NewSkills.All.Length); }
            }
            catch (Exception e) { Plugin.Log.LogError("Новые навыки не добавлены: " + e); }
            try
            {
                ArcherRework.Install(____globalDefinitionContainer.abilityDict, ____globalDefinitionContainer.modifierDict);
                if (ArcherRework.Ready) { Plugin.Log.LogInfo("Навыки лучника усилены."); }
            }
            catch (Exception e) { Plugin.Log.LogError("Навыки лучника остались обычными: " + e); }
            try
            {
                PassiveTaunt.Install(____globalDefinitionContainer.abilityDict);
                NewSkillProgress.Add();
                if (PassiveTaunt.Ready) { Plugin.Log.LogInfo("Таунт воина теперь пассивный."); }
            }
            catch (Exception e) { Plugin.Log.LogError("Таунт воина остался обычным: " + e); }
            try { Flurry.Finish(____globalDefinitionContainer.abilityDict); }
            catch (Exception e) { Plugin.Log.LogError("Focused Flurry не работает: " + e); }
            LongArrows.Install(____globalDefinitionContainer);
            try { MoreArrows.Check(____globalDefinitionContainer.abilityDict, ____globalDefinitionContainer.projectileDict); }
            catch (Exception e) { Plugin.Log.LogError("Снаряды новых навыков не проверены: " + e); }
            try { FlurryArrow.Use(____globalDefinitionContainer.abilityDict, ____globalDefinitionContainer.projectileDict); }
            catch (Exception e) { Plugin.Log.LogError("Focused Flurry стреляет обычными стрелами: " + e); }
            try { Reach.InstallSkills(____globalDefinitionContainer.abilityDict, ____globalDefinitionContainer.modifierDict); }
            catch (Exception e) { Plugin.Log.LogError("Дальность меча и время навыков остались обычными: " + e); }
            Plugin.Log.LogInfo("Дальность: стрелы x" + Reach.ArrowsNow + ", меч x" + Reach.SwordNow + "; Spirit Step+ 10 сек: " + Reach.StepNow + "; Revenge Arrow 30 сек: " + Reach.RevengeNow);
            SkillLook.Settled = true;
            SkillLook.KeepTexts();
        }
    }

    [HarmonyPatch(typeof(PlayerProfileCmpt), "InjectAbilityProgressDefinition")]
    internal static class NewSkillProgress
    {
        internal static PlayerProfileCmpt Profile;

        private static void Postfix(PlayerProfileCmpt __instance) { Profile = __instance; Add(); }

        // Whichever of the two start-up steps comes second completes the work.
        internal static void Add()
        {
            if (Profile == null) { return; }
            PassiveTaunt.Change(Profile.warriorAbilitys);
            if (!NewSkills.Ready) { return; }
            foreach (NewSkill skill in NewSkills.All) { (skill.Job == 1 ? Profile.warriorAbilitys : skill.Job == 2 ? Profile.shooterAbilitys : Profile.magicianAbilitys)[skill.Key] = NewSkills.Progression(skill); }
        }
    }

    // The game keeps loading after the skill page is built: it then empties its tables of texts and pictures and fills them
    // anew, without ours. So both are looked after for as long as the game runs.
    internal static class SkillLook
    {
        private const string Mark = "ElvenWatcherTweaks_texts";

        internal static LocalizationContainerCmpt Words;
        internal static bool Settled; // all skills are changed by now, so their texts are final
        private static SpriteContainerCmpt _sprites;
        private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>();
        private static float _next;

        internal static void Icon(SpriteContainerCmpt sprites, string name, Sprite sprite)
        {
            _sprites = sprites;
            Icons[name] = sprite;
            sprites.spriteDictionary[name] = sprite;
        }

        internal static void Tick()
        {
            if (Time.unscaledTime < _next) { return; }
            _next = Time.unscaledTime + 0.25f;
            int texts = KeepTexts(), icons = KeepIcons();
            if (texts + icons > 0) { Plugin.Log.LogInfo("Описания навыков обновлены, языков: " + texts + "; значков возвращено: " + icons); }
        }

        internal static int KeepTexts()
        {
            if (!Settled || Words == null || Words.dictionary == null) { return 0; }
            int missing = Words.dictionary.Values.Count(d => !d.ContainsKey(Mark));
            if (missing == 0) { return 0; }
            NewSkills.AddTexts(Words);
            ArcherRework.AddTexts(Words);
            PassiveTaunt.AddTexts(Words);
            Reach.AddTexts(Words);
            SpecimenMarks.AddTexts(Words);
            foreach (Dictionary<string, string> d in Words.dictionary.Values) { d[Mark] = "1"; }
            return missing;
        }

        internal static int KeepIcons()
        {
            if (_sprites == null) { return 0; }
            int back = 0;
            foreach (KeyValuePair<string, Sprite> i in Icons)
            {
                Sprite now;
                if (_sprites.spriteDictionary.TryGetValue(i.Key, out now) && now != null) { continue; }
                _sprites.spriteDictionary[i.Key] = i.Value;
                back++;
            }
            return back;
        }
    }

    [HarmonyPatch(typeof(InventoryControllerSub), "InjectSkillTreeHandle")]
    internal static class NewSkillNodes
    {
        private static void Prefix(InventoryHandle handle, SpriteContainerCmpt ____spriteContainer, LocalizationContainerCmpt ____localizationContainer, GlobalDefinitionContainerCmpt ____globalDefinitionContainer)
        {
            try
            {
                if (!NewSkills.Ready) { NewSkills.Install(____globalDefinitionContainer.abilityDict, ____globalDefinitionContainer.modifierDict); }
                NewSkillProgress.Add();
                SkillLook.Words = ____localizationContainer;
                SkillLook.KeepTexts();
                if (!NewSkills.Ready || NewSkillProgress.Profile == null) { return; }
                NewSkills.AddNodes(handle, ____spriteContainer);
                SkillPages.Build(handle);
            }
            catch (Exception e) { Plugin.Log.LogError("Страница навыков не дополнена: " + e); }
        }
    }

    [HarmonyPatch]
    internal static class NewSkillTexts
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(LocalizationContainerCmpt), "Read");
            yield return AccessTools.DeclaredMethod(typeof(LocalizationContainerCmpt), "ReadAll");
        }

        private static void Postfix(LocalizationContainerCmpt __instance)
        {
            SkillLook.Words = __instance;
            SkillLook.KeepTexts();
        }
    }
}
