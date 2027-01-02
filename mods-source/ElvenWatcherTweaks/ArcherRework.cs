using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield.Projectile.Node;
using BepInEx.Configuration;
using SpellSystem.Definition;
using SpellSystem.Node;

namespace ElvenWatcherTweaks
{
    // The weaker skills of the bow with better numbers; three of them also get something they lacked. Works on copies that
    // replace the game's tables in memory, so without the mod everything is as before.
    internal static class ArcherRework
    {
        internal static ConfigEntry<bool> Enabled;
        internal static bool Ready;

        internal static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("NewSkills", "ArcherRework", false, Lang.T("Усиленные навыки лучника. Вступает в силу после перезапуска игры."));
        }

        // What to change in a description: numbers as they stand there, and a sentence to add.
        private class Words
        {
            internal string Key;
            internal string[] From = new string[0], To = new string[0];
            internal string More = "";
        }

        private static readonly List<Words> Texts = new List<Words>();
        private static readonly Dictionary<string, string> Written = new Dictionary<string, string>();

        private static string Pct(float part) { return Math.Round(part * 100f, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%"; }

        internal static void Install(Dictionary<int, AbilityDefinition> abilities, Dictionary<int, ModifierDefinition> modifiers)
        {
            if (Ready || !Enabled.Value) { return; }
            var a = new Dictionary<int, AbilityDefinition>();
            var m = new Dictionary<int, ModifierDefinition>();
            Texts.Clear();
            Func<int, AbilityDefinition> take = n => { AbilityDefinition copy; if (!a.TryGetValue(n, out copy)) { a[n] = copy = NewSkills.Copy(abilities[n]); } return copy; };
            Action<int, string[], string[], string> say = (n, from, to, more) => Texts.Add(new Words { Key = abilities[n].abilityUiDescribeKey, From = from, To = to, More = more });

            // Forked Arrow: chance and damage of the extra arrow.
            int[] oldChance = { 15, 30, 45 }, chance = { 25, 40, 60 };
            float[] oldFork = { 0.4f, 0.5f, 0.6f }, fork = { 0.5f, 0.65f, 0.8f };
            for (int i = 0; i < 3; i++)
            {
                AbilityDefinition x = take(374 + i);
                List<SendRandomRequestNode> rolls = NewSkills.Nodes<SendRandomRequestNode>(x).Where(r => (int)r.percent == oldChance[i]).ToList();
                if (rolls.Count == 0) { throw new InvalidOperationException("не найден шанс второй стрелы"); }
                foreach (SendRandomRequestNode r in rolls) { r.percent = chance[i]; }
                SwapHit(x, oldFork[i], fork[i]);
                say(374 + i, new[] { oldChance[i] + "%", Pct(oldFork[i]) }, new[] { chance[i] + "%", Pct(fork[i]) }, "");
            }

            Numbers(take, say, new[] { 377, 378, 379 }, new[] { 2f, 2.5f, 3f }, new[] { 2.5f, 3.2f, 4f });                     // Explosive Arrow
            Numbers(take, say, new[] { 383, 384, 385, 386, 387 }, new[] { 1.6f, 1.9f, 2.1f, 2.4f, 2.7f }, new[] { 2.5f, 3.1f, 3.6f, 4.2f, 4.8f }); // Piercer Shot
            foreach (int n in new[] { 383, 384, 385, 386, 387 }) { NewSkills.Cost(take(n), 18); }

            // Multishot: the arrows belong to a hidden companion ability of each level.
            float[] oldMulti = { 0.5f, 0.6f, 0.7f, 0.85f, 1f }, multi = { 0.7f, 0.75f, 0.8f, 0.95f, 1.1f };
            for (int i = 0; i < 5; i++)
            {
                SwapHit(take(abilities[394 + i].impliedSymbols[0].number), oldMulti[i], multi[i]);
                say(394 + i, new[] { Pct(oldMulti[i]) }, new[] { Pct(multi[i]) }, "");
            }

            // Pulse Blast now also hurts whom it pushes.
            float[] pulse = { 1.5f, 1.8f, 2f, 2.5f, 3f };
            for (int i = 0; i < 5; i++)
            {
                AddHit(take(427 + i), abilities, n => n is AppendStrickenMoveRequestNode, pulse[i], false);
                say(427 + i, new string[0], new string[0], " Deals DMG equal to C[6]" + Pct(pulse[i]) + "C[E] of C[5]ATKC[E].");
            }

            // Toxic Trap: poison has a fixed strength, so later it means little; the gas itself now scales with ATK.
            float[] gas = { 0.12f, 0.16f, 0.2f };
            for (int i = 0; i < 3; i++)
            {
                AddHit(take(435 + i), abilities, n => n is AddModifierNode, gas[i], true);
                say(435 + i, new string[0], new string[0], " The gas also deals DMG equal to C[6]" + Pct(gas[i]) + "C[E] of C[5]ATKC[E] each time.");
            }

            // Evasive Step: the blast of the scarecrow.
            float[] oldCrow = { 1f, 1.25f, 1.5f }, crow = { 2f, 2.5f, 3f };
            for (int i = 0; i < 3; i++)
            {
                int changed = 0;
                foreach (GolemFactoryNode f in NewSkills.Nodes<GolemFactoryNode>(take(570 + i)).Where(f => Same(f.ownerAttackRatio, oldCrow[i]))) { f.ownerAttackRatio = crow[i]; changed++; }
                if (changed == 0) { throw new InvalidOperationException("не найдено пугало"); }
                say(570 + i, new[] { Pct(oldCrow[i]) }, new[] { Pct(crow[i]) }, "");
            }

            // Revenge Arrow: cheaper, longer tracking, and more attack while it lasts.
            float[] oldTrack = { 0.3f, 0.5f, 0.7f }, track = { 0.6f, 0.9f, 1.2f }, attack = { 0.15f, 0.2f, 0.25f };
            for (int i = 0; i < 3; i++)
            {
                NewSkills.Cost(take(567 + i), 50);
                ModifierDefinition buff = m[910 + i] = NewSkills.Copy(modifiers[910 + i]);
                EnableProjectileHomingNode homing = buff.sensorDefinitions.SelectMany(s => s.behaviourNodes).OfType<EnableProjectileHomingNode>().Single();
                homing.seconds = track[i];
                NewSkills.InsertAfter(buff, homing, NewSkills.AttackShare(modifiers, attack[i]));
                string was = Seconds(oldTrack[i]), now = Seconds(track[i]);
                say(567 + i, new[] { was + "s", was + "秒" }, new[] { now + "s", now + "秒" }, " Also increases C[5]ATKC[E] by C[6]" + Pct(attack[i]) + "C[E].");
            }

            foreach (KeyValuePair<int, AbilityDefinition> x in a) { abilities[x.Key] = x.Value; }
            foreach (KeyValuePair<int, ModifierDefinition> x in m) { modifiers[x.Key] = x.Value; }
            Ready = true;
        }

        private static string Seconds(float s) { return s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); }

        private static bool Same(float a, float b) { return Math.Abs(a - b) < 0.001f; }

        private static void Numbers(Func<int, AbilityDefinition> take, Action<int, string[], string[], string> say, int[] skills, float[] was, float[] now)
        {
            for (int i = 0; i < skills.Length; i++)
            {
                SwapHit(take(skills[i]), was[i], now[i]);
                say(skills[i], new[] { Pct(was[i]) }, new[] { Pct(now[i]) }, "");
            }
        }

        // Changes only hits of the expected strength: if the game's numbers are other ones, the rework stays off as a whole.
        private static void SwapHit(AbilityDefinition a, float was, float now)
        {
            int changed = 0;
            foreach (SendDamageNode d in NewSkills.Nodes<SendDamageNode>(a))
            {
                var value = d.damage as SingleSpellArgument;
                if (value == null || value.argument.stablePropertyKey != StablePropertyKey.Damage || !Same(value.argument.applyStablePropertyKeyValue, was)) { continue; }
                NewSkills.SetShare(value, now);
                changed++;
            }
            // Two are possible: the arrow itself and the second hit of the Keen Blade weapon effect, which repeats it.
            if (changed < 1 || changed > 2) { throw new InvalidOperationException("в умении " + a.abilityNumber + " ожидался удар " + Pct(was) + ", найдено " + changed); }
        }

        private static void AddHit(AbilityDefinition a, Dictionary<int, AbilityDefinition> abilities, Predicate<BaseSpellAssemblyNode> before, float strength, bool gentle)
        {
            SendDamageNode hit = NewSkills.Copy(NewSkills.Nodes<SendDamageNode>(abilities[449]).Single());
            NewSkills.SetShare((SingleSpellArgument)hit.damage, strength);
            if (gentle) { hit.enableInterruptOnMonster = false; hit.disableStaggerOnMonster = true; }
            AbilitySensorDefinition sensor = a.sensorDefinitions.Single(s => s.eventCondition is SpellSystem.Condition.OnThisProjectileHitToEntityEventCondition && ((SpellSystem.Condition.OnThisProjectileHitToEntityEventCondition)s.eventCondition).layer == 1);
            int at = sensor.behaviourNodes.FindIndex(before);
            if (at < 0) { throw new InvalidOperationException("в умении " + a.abilityNumber + " не найдено место удара"); }
            sensor.behaviourNodes.Insert(at, hit);
        }

        internal static void AddTexts(LocalizationContainerCmpt loc)
        {
            if (!Ready || loc == null) { return; }
            foreach (KeyValuePair<string, Dictionary<string, string>> language in loc.dictionary)
            {
                foreach (Words w in Texts)
                {
                    string text, done, id = language.Key + "/" + w.Key;
                    if (!language.Value.TryGetValue(w.Key, out text) || string.IsNullOrEmpty(text) || (Written.TryGetValue(id, out done) && done == text)) { continue; }
                    language.Value[w.Key] = Written[id] = Rewrite(text, w.From, w.To) + w.More;
                }
            }
        }

        // All numbers at once, so that a new number is not taken for an old one.
        internal static string Rewrite(string text, string[] from, string[] to)
        {
            for (int i = 0; i < from.Length; i++) { text = text.Replace("C[6]" + from[i] + "C[E]", "C[6]\u0001" + i + "\u0001C[E]"); }
            for (int i = 0; i < from.Length; i++) { text = text.Replace("\u0001" + i + "\u0001", to[i]); }
            return text;
        }
    }
}
