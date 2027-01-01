using System;
using System.Collections.Generic;
using System.Linq;
using Battlefield;
using Battlefield.Movement;
using Battlefield.Projectile;
using Battlefield.Projectile.Node;
using HarmonyLib;
using Nekoko;
using SpellSystem;
using SpellSystem.Condition;
using SpellSystem.Definition;
using SpellSystem.Node;
using UnityEngine;

namespace ElvenWatcherTweaks
{
    // The second set of new skills: sword, bow and staff. Made like the first one, from parts of the game's own skills.
    internal static class MoreSkills
    {
        private const int Paralysis = 42, SlowDown = 23, Freeze = 52, Burn = 2;
        private const int Leap = 990134;
        internal const float LeapFar = 6f, MeteorFar = 9f, RainFar = 10f, RainWide = 2.2f;

        internal static bool IsLeap(int spell) { return spell >= Leap && spell < Leap + 3; }

        private static string[] Each(Func<int, string> line) { return NewSkills.Each(line); }
        private static string Pct(float part) { return NewSkills.Num(NewSkills.Pct(part)); }
        private static string Num(object what) { return NewSkills.Num(Convert.ToString(what, System.Globalization.CultureInfo.InvariantCulture)); }
        private static string Atk { get { return NewSkills.Word("ATK"); } }
        private static string Passive { get { return NewSkills.Word("Passive.") + " "; } }

        internal static NewSkill[] Sword()
        {
            float[] quake = { 1.2f, 1.6f, 2f }, leap = { 2.5f, 3.25f, 4f };
            int[] slow = { 8, 10, 12 };
            return new[]
            {
                new NewSkill
                {
                    Key = "EW_Earthquake", Job = 1, Node = "堅硬鎧甲", Picture = "破碎斬擊", Hue = 0.08f, Id = 990131, Base = new[] { 356, 357, 358 },
                    Cooldown = new[] { 16f, 15f, 14f }, Sp = new[] { 35, 35, 35 }, Title = "Earthquake",
                    Text = Each(i => "Smash the ground: two rings of spikes burst out around you. Each spike deals DMG equal to " + Pct(quake[i]) + " of " + Atk + ", throws enemies back and inflicts " + Num(slow[i] + " stacks") + " of " + NewSkills.Bad("SPD Down") + " for " + Num("4s") + "."),
                    Change = (a, i) => { MakeQuake(a); NewSkills.Hit(a, quake[i]); NewSkills.AfterDamage(a, NewSkills.Donor(355, SlowDown), slow[i], 4f); }
                },
                new NewSkill
                {
                    Key = "EW_LeapSlam", Job = 1, Node = "堅硬鎧甲", Picture = "護衛", Hue = 0.9f, Id = Leap, Base = new[] { 356, 357, 358 },
                    Cooldown = new[] { 10f, 9f, 8f }, Sp = new[] { 20, 20, 20 }, Title = "Leap Slam",
                    Text = Each(i => "Leap to the cursor, up to " + Num(LeapFar + " tiles") + " away, and crash down, dealing DMG equal to " + Pct(leap[i]) + " of " + Atk + " to enemies around the landing point, knocking them back and briefly inflicting " + NewSkills.Bad("Paralysis") + "."),
                    Change = (a, i) => { MakeLeap(a); NewSkills.Hit(a, leap[i]); }
                },
                new NewSkill
                {
                    Key = Executioner.Key, Job = 1, Node = "堅硬鎧甲", Picture = "末日審判", Hue = 0.45f, Id = Executioner.Id, Base = new[] { 328, 329, 330 }, Passive = true,
                    Cooldown = new float[3], Sp = new int[3], Title = "Executioner",
                    Text = Each(i => Passive + "Sword hits on enemies below " + Pct(Executioner.Below) + " " + NewSkills.Word("HP") + " use " + Num("+" + NewSkills.Pct(Executioner.Bonus[i])) + " " + Atk + ". Every enemy slain with the sword restores " + Pct(Executioner.Heal[i]) + " of your max " + NewSkills.Word("HP") + "."),
                    Change = (a, i) => FrostShot.MakePassive(a)
                },
                new NewSkill
                {
                    Key = SecondWind.Key, Job = 1, Node = "堅硬鎧甲", Picture = "生命凝聚", Hue = 0.12f, Id = SecondWind.Id, Base = new[] { 328, 329, 330 }, Passive = true,
                    Cooldown = new float[3], Sp = new int[3], Title = "Second Wind",
                    Text = Each(i => Passive + "When a hit leaves you below " + Pct(SecondWind.Below) + " " + NewSkills.Word("HP") + ", gain " + Num("+" + NewSkills.Pct(SecondWind.Defence[i])) + " " + NewSkills.Word("DEF") + " and restore " + Pct(SecondWind.Heal[i]) + " of max " + NewSkills.Word("HP") + " every second for " + Num(SecondWind.Lasts + "s") + ". Works once in " + Num(SecondWind.Rest[i] + "s") + "."),
                    Change = (a, i) => FrostShot.MakePassive(a)
                }
            };
        }

        internal static NewSkill[] Bow()
        {
            float[] crystal = { 5f, 7f, 9f }, rain = { 0.9f, 1.1f, 1.3f }, back = { 2f, 2.6f, 3.2f };
            int[] stun = { 8, 10, 12 }, arrows = { 12, 15, 18 }, slow = { 8, 10, 12 };
            return new[]
            {
                new NewSkill
                {
                    Key = "EW_CrystalArrow", Job = 2, Node = "穿透矢", Picture = "強矢", Hue = 0.5f, Id = 990143, Base = new[] { 388, 389, 390 },
                    Cooldown = new[] { 40f, 36f, 32f }, Sp = new[] { 50, 50, 50 }, Title = "Crystal Arrow",
                    Text = Each(i => "Shoot a huge arrow of ice. It shatters on the first enemy and deals DMG equal to " + Pct(crystal[i]) + " of " + Atk + " to everyone around, inflicting " + Num(stun[i] + " stacks") + " of " + NewSkills.Bad("Paralysis") + " and " + Num("30 stacks") + " of " + NewSkills.Bad("Freeze") + "."),
                    Change = (a, i) =>
                    {
                        InstantiateProjectileNode shot = NewSkills.Nodes<InstantiateProjectileNode>(a).Single();
                        shot.ammoName = MoreArrows.Crystal;
                        shot.layer = 0; // the blast hurts, not the arrow
                        shot.scale = 2f;
                        NewSkills.Hit(a, crystal[i]);
                        OnHit(a).behaviourNodes.OfType<AppendStrickenMoveRequestNode>().Single().fDist = 1f;
                        NewSkills.AfterDamage(a, NewSkills.Donor(352, Paralysis), stun[i], 0f);
                        NewSkills.AfterDamage(a, NewSkills.Donor(501, Freeze), 30, 0f);
                    }
                },
                new NewSkill
                {
                    Key = "EW_RainOfArrows", Job = 2, Node = "穿透矢", Picture = "連續射擊", Hue = 0.3f, Id = 990146, Base = new[] { 388, 389, 390 },
                    Cooldown = new[] { 16f, 15f, 14f }, Sp = new[] { 30, 32, 34 }, Title = "Rain of Arrows",
                    Text = Each(i => "Shoot " + Num(arrows[i].ToString()) + " arrows into the sky. They fly over the front ranks and rain down around the cursor. Each deals DMG equal to " + Pct(rain[i]) + " of " + Atk + " to everyone where it lands."),
                    Change = (a, i) => { MakeRain(a, arrows[i]); NewSkills.Hit(a, rain[i]); OnHit(a).behaviourNodes.RemoveAll(n => n is AppendStrickenMoveRequestNode); }
                },
                new NewSkill
                {
                    Key = "EW_RetreatingShot", Job = 2, Node = "穿透矢", Picture = "追風", Hue = 0.55f, Id = 990149, Base = new[] { 388, 389, 390 },
                    Cooldown = new[] { 9f, 8f, 7f }, Sp = new[] { 15, 15, 15 }, Title = "Retreating Shot",
                    Text = Each(i => "Shoot an arrow and leap back " + Num("5 tiles") + "; nothing can hit you in the air. The arrow deals DMG equal to " + Pct(back[i]) + " of " + Atk + " and inflicts " + Num(slow[i] + " stacks") + " of " + NewSkills.Bad("SPD Down") + " for " + Num("3s") + "."),
                    Change = (a, i) => { MakeRetreat(a); NewSkills.Hit(a, back[i]); NewSkills.AfterDamage(a, NewSkills.Donor(355, SlowDown), slow[i], 3f); }
                },
                new NewSkill
                {
                    Key = EagleEye.Key, Job = 2, Node = "穿透矢", Picture = "麻痺陷阱", Hue = 0.6f, Id = EagleEye.Id, Base = new[] { 404, 405, 406 }, Passive = true,
                    Cooldown = new float[3], Sp = new int[3], Title = "Eagle Eye",
                    Text = Each(i => Passive + "The farther the enemy, the harder your arrows hit: " + Num("+" + NewSkills.Pct(EagleEye.PerTile[i])) + " " + Atk + " for every tile beyond " + Num(EagleEye.From) + ", up to " + Num("+" + NewSkills.Pct(EagleEye.Most[i])) + "."),
                    Change = (a, i) => FrostShot.MakePassive(a)
                }
            };
        }

        internal static NewSkill[] Staff()
        {
            float[] nova = { 1.4f, 1.8f, 2.2f }, swarm = { 0.8f, 0.9f, 1f }, ball = { 0.55f, 0.7f, 0.85f }, meteor = { 4f, 5.5f, 7f }, ground = { 0.15f, 0.2f, 0.25f }, chain = { 1.5f, 1.9f, 2.3f }, shard = { 0.35f, 0.45f, 0.55f }, ice = { 0.5f, 0.65f, 0.8f }, reap = { 1.4f, 1.8f, 2.2f }, drain = { 0.15f, 0.2f, 0.25f };
            int[] stun = { 6, 8, 10 }, birds = { 6, 8, 10 }, burn = { 3, 4, 5 };
            return new[]
            {
                new NewSkill
                {
                    Key = "EW_FrostNova", Job = 3, Node = "魔法風暴", Picture = "冰雪風暴", Hue = 0.06f, Id = 990155, Base = new[] { 468, 469, 470 },
                    Cooldown = new[] { 14f, 13f, 12f }, Sp = new[] { 25, 25, 25 }, Title = "Frost Nova",
                    Text = Each(i => "A burst of cold around you deals DMG equal to " + Pct(nova[i]) + " of " + Atk + " and inflicts " + Num(stun[i] + " stacks") + " of " + NewSkills.Bad("Paralysis") + " and " + Num("40 stacks") + " of " + NewSkills.Bad("Freeze") + "."),
                    Change = (a, i) => { MakeNova(a); NewSkills.Hit(a, nova[i]); NewSkills.AfterDamage(a, NewSkills.Donor(352, Paralysis), stun[i], 0f); NewSkills.AfterDamage(a, NewSkills.Donor(501, Freeze), 40, 0f); }
                },
                new NewSkill
                {
                    Key = "EW_FireSwarm", Job = 3, Node = "魔法風暴", Picture = "火焰導彈", Hue = 0.93f, Id = 990158, Base = new[] { 468, 469, 470 },
                    Cooldown = new[] { 12f, 11f, 10f }, Sp = new[] { 26, 28, 30 }, Title = "Fire Swarm",
                    Text = Each(i => "Release " + Num(birds[i].ToString()) + " fire missiles in all directions; they turn and chase the nearest enemies. Each deals DMG equal to " + Pct(swarm[i]) + " of " + Atk + " and inflicts " + Num(burn[i] + " stacks") + " of " + NewSkills.Bad("Burn") + "."),
                    Change = (a, i) => { MakeSwarm(a, birds[i]); NewSkills.Hit(a, swarm[i]); NewSkills.AfterDamage(a, NewSkills.Donor(504, Burn), burn[i], 0f); }
                },
                new NewSkill
                {
                    Key = "EW_BallLightning", Job = 3, Node = "魔法風暴", Picture = "電動魔棒", Hue = 0.15f, Id = 990161, Base = new[] { 465, 466, 467 },
                    Cooldown = new[] { 15f, 14f, 13f }, Sp = new[] { 32, 34, 36 }, Title = "Ball Lightning",
                    Text = Each(i => "Send out a slow orb that discharges " + Num(MoreArrows.Discharges + " times") + " on its way. Each discharge deals DMG equal to " + Pct(ball[i]) + " of " + Atk + " around the orb and inflicts " + Num("2 stacks") + " of " + NewSkills.Bad("Paralysis") + "."),
                    Change = (a, i) => { MakeBall(a); NewSkills.Hit(a, ball[i]); NewSkills.AfterDamage(a, NewSkills.Donor(352, Paralysis), 2, 0f); }
                },
                new NewSkill
                {
                    Key = "EW_Meteor", Job = 3, Node = "魔法風暴", Picture = "火球流星雨", Hue = 0.95f, Id = 990164, Base = new[] { 465, 466, 467 },
                    Cooldown = new[] { 18f, 17f, 16f }, Sp = new[] { 40, 42, 44 }, Title = "Meteor",
                    Text = Each(i => "Call down a meteor at the cursor, up to " + Num(MeteorFar + " tiles") + " away. It deals DMG equal to " + Pct(meteor[i]) + " of " + Atk + ", inflicts " + Num("6 stacks") + " of " + NewSkills.Bad("Burn") + " and leaves " + NewSkills.Word("burning ground") + " for " + Num("5s") + ", dealing DMG equal to " + Pct(ground[i]) + " of " + Atk + " every " + Num("0.3s") + "."),
                    Change = (a, i) => MakeMeteor(a, meteor[i], ground[i])
                },
                new NewSkill
                {
                    Key = "EW_ChainLightning", Job = 3, Node = "魔法風暴", Picture = "能量引爆", Hue = 0.1f, Id = Chain.Id, Base = new[] { 465, 466, 467 },
                    Cooldown = new[] { 8f, 7f, 6f }, Sp = new[] { 18, 20, 22 }, Title = "Chain Lightning",
                    Text = Each(i => "A bolt deals DMG equal to " + Pct(chain[i]) + " of " + Atk + " and inflicts " + Num("3 stacks") + " of " + NewSkills.Bad("Paralysis") + ", then the lightning leaps to the nearest other enemy within " + Num(Chain.Far + " tiles") + ", up to " + Num(Chain.Leaps[i] + " times") + "."),
                    Change = (a, i) => MakeChain(a, i, chain[i])
                },
                new NewSkill
                {
                    Key = "EW_FrozenOrb", Job = 3, Node = "魔法風暴", Picture = "冰凍導彈", Hue = 0.05f, Id = 990176, Base = new[] { 465, 466, 467 },
                    Cooldown = new[] { 16f, 15f, 14f }, Sp = new[] { 34, 36, 38 }, Title = "Frozen Orb",
                    Text = Each(i => "Send out a slow orb of ice that scatters " + Num(MoreArrows.Shards.ToString()) + " shards on its way; they seek out enemies. Each shard deals DMG equal to " + Pct(shard[i]) + " of " + Atk + " and inflicts " + Num("12 stacks") + " of " + NewSkills.Bad("Freeze") + ". At the end the orb bursts with the same force."),
                    Change = (a, i) => { MakeBall(a); NewSkills.Nodes<InstantiateProjectileNode>(a).Single().ammoName = MoreArrows.IceOrb; NewSkills.Hit(a, shard[i]); NewSkills.AfterDamage(a, NewSkills.Donor(501, Freeze), 12, 0f); }
                },
                new NewSkill
                {
                    Key = "EW_Blizzard", Job = 3, Node = "魔法風暴", Picture = "魔法風暴PLUS", Hue = 0.9f, Id = 990179, Base = new[] { 465, 466, 467 },
                    Cooldown = new[] { 20f, 19f, 18f }, Sp = new[] { 42, 44, 46 }, Title = "Blizzard",
                    Text = Each(i => "Ice falls around the cursor for " + Num("4s") + ", up to " + Num(MeteorFar + " tiles") + " away: " + Num(MoreArrows.Flakes + " blasts") + ", each dealing DMG equal to " + Pct(ice[i]) + " of " + Atk + " and inflicting " + Num("10 stacks") + " of " + NewSkills.Bad("Freeze") + "."),
                    Change = (a, i) => { MakeBlizzard(a); NewSkills.Hit(a, ice[i]); NewSkills.AfterDamage(a, NewSkills.Donor(501, Freeze), 10, 0f); }
                },
                new NewSkill
                {
                    Key = "EW_SoulReap", Job = 3, Node = "魔法風暴", Picture = "血祭", Hue = 0.8f, Id = 990182, Base = new[] { 465, 466, 467 },
                    Cooldown = new[] { 12f, 11f, 10f }, Sp = new[] { 22, 24, 26 }, Title = "Soul Reap",
                    Text = Each(i => "A wave passes through enemies, deals DMG equal to " + Pct(reap[i]) + " of " + Atk + " and heals you for " + Pct(drain[i]) + " of the damage dealt."),
                    Change = (a, i) =>
                    {
                        Quicken(Cast(a).behaviourNodes, 1.5f);
                        OnHit(a).behaviourNodes.OfType<AppendStrickenMoveRequestNode>().Single().fDist = 1f;
                        NewSkills.Hit(a, reap[i]);
                        foreach (SendDamageNode d in NewSkills.Nodes<SendDamageNode>(a))
                        {
                            d.openVampireCount = true;
                            d.vampireSpellTarget = SpellGladiatorTarget.Owner;
                            d.vampireAdjustment = AdjustmentFactor.Percent;
                            d.vampirePercentValue = new SingleSpellArgument(drain[i]);
                        }
                    }
                },
                new NewSkill
                {
                    Key = Surge.Key, Job = 3, Node = "魔法風暴", Picture = "靈魂鏈接", Hue = 0.25f, Id = Surge.Id, Base = new[] { 468, 469, 470 },
                    Cooldown = new[] { 30f, 28f, 26f }, Sp = new[] { 30, 30, 30 }, Title = "Arcane Surge",
                    Text = Each(i => "Increases " + Atk + " by " + Pct(Surge.Attack[i]) + " and " + NewSkills.Word("ATK SPD") + " by " + Pct(Surge.Speed[i]) + ". Lasts " + Num(Surge.Lasts[i] + "s") + "."),
                    Change = (a, i) => Surge.Change(a, i)
                },
                new NewSkill
                {
                    Key = ArcaneFlow.Key, Job = 3, Node = "魔法風暴", Picture = "吸精術", Hue = 0.3f, Id = ArcaneFlow.Id, Base = new[] { 468, 469, 470 }, Passive = true,
                    Cooldown = new float[3], Sp = new int[3], Title = "Arcane Flow",
                    Text = Each(i => Passive + "Every enemy slain by your hits restores " + Pct(ArcaneFlow.Gain[i]) + " of max " + NewSkills.Word("SP") + "."),
                    Change = (a, i) => FrostShot.MakePassive(a)
                },
                new NewSkill
                {
                    Key = ManaShield.Key, Job = 3, Node = "魔法風暴", Picture = "粒子爆破", Hue = 0.12f, Id = ManaShield.Id, Base = new[] { 468, 469, 470 }, Passive = true,
                    Cooldown = new float[3], Sp = new int[3], Title = "Mana Shield",
                    Text = Each(i => Passive + Pct(ManaShield.Share[i]) + " of the damage from hits is taken from " + NewSkills.Word("SP") + " instead of " + NewSkills.Word("HP") + ": damage worth " + Num("1%") + " of max HP costs " + Num("1%") + " of max SP. Without SP the shield does not work."),
                    Change = (a, i) => FrostShot.MakePassive(a)
                },
                new NewSkill
                {
                    Key = Mastery.Key, Job = 3, Node = "魔法風暴", Picture = "連續施法", Hue = 0.4f, Id = Mastery.Id, Base = new[] { 468, 469, 470 }, Passive = true,
                    Cooldown = new float[3], Sp = new int[3], Title = "Elemental Mastery",
                    Text = Each(i => Passive + "Your hits use " + Num("+" + NewSkills.Pct(Mastery.Bonus[i])) + " " + Atk + " against enemies that are " + NewSkills.Bad("frozen") + ", " + NewSkills.Bad("slowed") + ", " + NewSkills.Bad("burning") + ", " + NewSkills.Bad("poisoned") + ", " + NewSkills.Bad("bound") + " or " + NewSkills.Bad("paralyzed") + "."),
                    Change = (a, i) => FrostShot.MakePassive(a)
                }
            };
        }

        // --- how they are made ---

        private static AbilitySensorDefinition Cast(AbilityDefinition a) { return a.sensorDefinitions.First(s => s.eventCondition is OnThisSpellCastToEntityEventCondition); }

        private static AbilitySensorDefinition OnHit(AbilityDefinition a) { return a.sensorDefinitions.Single(s => s.eventCondition is OnThisProjectileHitToEntityEventCondition); }

        // The wind-up before the first projectile goes faster, the drawing together with it.
        private static void Quicken(List<BaseSpellAssemblyNode> nodes, float k)
        {
            nodes.OfType<PlayGolemAnimaNode>().Single().speed *= k;
            int shot = nodes.FindIndex(n => n is InstantiateProjectileNode);
            foreach (GolemWaitNode w in nodes.Take(shot).OfType<GolemWaitNode>()) { w.duration /= k; }
        }

        private static GolemWaitNode Pause(GolemWaitNode like, float seconds)
        {
            GolemWaitNode w = NewSkills.Copy(like);
            w.duration = seconds;
            return w;
        }

        private static void MakeQuake(AbilityDefinition a)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes;
            Quicken(nodes, 1.35f);
            int first = nodes.FindIndex(n => n is InstantiateProjectileNode), last = nodes.FindLastIndex(n => n is InstantiateProjectileNode);
            var spike = (InstantiateProjectileNode)nodes[first];
            GolemWaitNode wait = nodes.OfType<GolemWaitNode>().Last();
            nodes.RemoveRange(first, last - first + 1);
            var rings = new List<BaseSpellAssemblyNode>();
            Ring(rings, spike, 6, 1.9f, 0f);
            rings.Add(Pause(wait, 0.14f));
            Ring(rings, spike, 10, 3.9f, 18f);
            nodes.InsertRange(first, rings);
        }

        private static void Ring(List<BaseSpellAssemblyNode> to, InstantiateProjectileNode one, int count, float far, float turn)
        {
            for (int i = 0; i < count; i++)
            {
                InstantiateProjectileNode n = NewSkills.Copy(one);
                n.targetDist = far;
                n.targetOffsetAngle = turn + i * 360f / count;
                to.Add(n);
            }
        }

        // The flight is that of the game's Guardian, the rest of the order comes from the big sword skills.
        private static void MakeLeap(AbilityDefinition a)
        {
            List<BaseSpellAssemblyNode> own = Cast(a).behaviourNodes, guardian = NewSkills.Ability(371).sensorDefinitions[0].behaviourNodes;
            AppendJumpRequestNode jump = NewSkills.Copy(guardian.OfType<AppendJumpRequestNode>().Single());
            jump.fDist = LeapFar;
            InstantiateProjectileNode crash = NewSkills.Copy(guardian.OfType<InstantiateProjectileNode>().First(n => n.ammoName == 167));
            crash.scale = 1.8f;
            List<ControlColliderNode> body = guardian.OfType<ControlColliderNode>().ToList();
            List<GolemWaitNode> waits = guardian.OfType<GolemWaitNode>().ToList();
            Cast(a).behaviourNodes = new List<BaseSpellAssemblyNode>
            {
                own.OfType<ApplyAttackSpeedToGolemNode>().Single(), own.OfType<AppendGladiatorFlagNode>().Single(), own.OfType<StartSpellCooldownNode>().Single(), own.OfType<SendSkillPointModificationNode>().Single(),
                own.OfType<LockOnTargetNode>().First(), own.OfType<LockOnTargetNode>().Last(),
                NewSkills.Copy(guardian.OfType<PlayGolemAnimaNode>().Single()), NewSkills.Copy(waits[0]), NewSkills.Copy(guardian.OfType<InstantiateEffectNode>().Single()),
                NewSkills.Copy(guardian.OfType<AddModifierNode>().Single()), NewSkills.Copy(body.First(b => !b.turnOn)), jump, NewSkills.Copy(body.First(b => b.turnOn)),
                own.OfType<ScreenTintNode>().Single(), crash, NewSkills.Copy(guardian.OfType<RemoveSpecificModifierNode>().Single()), NewSkills.Copy(waits[waits.Count - 1]),
                own.OfType<RemoveGladiatorFlagNode>().Single(), own.OfType<ResetSpellVariableNode>().Single()
            };
            AbilitySensorDefinition broken = a.sensorDefinitions.First(s => s.eventCondition is OnThisSpellEndBreakEventCondition);
            broken.behaviourNodes.Add(NewSkills.Copy(guardian.OfType<RemoveSpecificModifierNode>().Single()));
            broken.behaviourNodes.Add(NewSkills.Copy(body.First(b => b.turnOn)));
        }

        private static void MakeRain(AbilityDefinition a, int arrows)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes;
            Quicken(nodes, 1.3f);
            int at = nodes.FindIndex(n => n is InstantiateProjectileNode);
            var shot = (InstantiateProjectileNode)nodes[at];
            GolemWaitNode wait = nodes.OfType<GolemWaitNode>().First();
            nodes.RemoveAt(at);
            shot.ammoName = MoreArrows.Falling;
            shot.layer = 0;
            var volley = new List<BaseSpellAssemblyNode>();
            for (int i = 0; i < arrows; i++)
            {
                volley.Add(NewSkills.Copy(shot));
                if (i % 2 == 1 && i < arrows - 1) { volley.Add(Pause(wait, 0.07f)); }
            }
            nodes.InsertRange(at, volley);
        }

        private static void MakeRetreat(AbilityDefinition a)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes, guardian = NewSkills.Ability(371).sensorDefinitions[0].behaviourNodes;
            Quicken(nodes, 2.2f);
            AppendJumpRequestNode jump = NewSkills.Copy(guardian.OfType<AppendJumpRequestNode>().Single());
            jump.angle = 180f;
            jump.fDist = 5f;
            jump.jumpHeight = 1.4f;
            jump.duration = 0.35f;
            jump.openGhost = true;
            ControlColliderNode off = guardian.OfType<ControlColliderNode>().First(b => !b.turnOn), on = guardian.OfType<ControlColliderNode>().First(b => b.turnOn);
            int at = nodes.FindIndex(n => n is AppendMoveRequestNode);
            nodes.RemoveAt(at);
            nodes.InsertRange(at, new BaseSpellAssemblyNode[] { NewSkills.Copy(off), jump, NewSkills.Copy(on) });
            a.sensorDefinitions.First(s => s.eventCondition is OnThisSpellEndBreakEventCondition).behaviourNodes.Add(NewSkills.Copy(on));
        }

        // Particle Burst without its barrier: a short gesture, then whatever is put in place of the barrier.
        private static InstantiateProjectileNode Gesture(AbilityDefinition a, out List<BaseSpellAssemblyNode> nodes, out int at)
        {
            nodes = Cast(a).behaviourNodes;
            nodes.OfType<ModifierCustomResetSecondCooldownNode>().Single().duration = 1f;
            nodes.RemoveAll(n => n is AddModifierNode);
            at = nodes.FindIndex(n => n is InstantiateProjectileNode);
            var shot = (InstantiateProjectileNode)nodes[at];
            shot.stickOnTarget = false;
            shot.layer = 1;
            return shot;
        }

        private static void MakeNova(AbilityDefinition a)
        {
            List<BaseSpellAssemblyNode> nodes;
            int at;
            InstantiateProjectileNode burst = Gesture(a, out nodes, out at);
            burst.ammoName = 354;
            burst.scale = 3.4f;
            OnHit(a).behaviourNodes.OfType<AppendStrickenMoveRequestNode>().Single().fDist = 1f;
        }

        private static void MakeSwarm(AbilityDefinition a, int count)
        {
            List<BaseSpellAssemblyNode> nodes;
            int at;
            InstantiateProjectileNode one = Gesture(a, out nodes, out at);
            one.ammoName = 235;
            one.cancelRotation = false;
            one.targetProjectileRotateDirection = ProjectileRotateDirection.FollowLockOn;
            nodes.RemoveAt(at);
            var swarm = new List<BaseSpellAssemblyNode>();
            Ring(swarm, one, count, 0.3f, 180f / count);
            nodes.InsertRange(at, swarm);
            OnHit(a).behaviourNodes.OfType<AppendStrickenMoveRequestNode>().Single().fDist = 1f;
        }

        private static void MakeBall(AbilityDefinition a)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes;
            Quicken(nodes, 1.4f);
            InstantiateProjectileNode orb = nodes.OfType<InstantiateProjectileNode>().Single();
            orb.ammoName = MoreArrows.Orb;
            orb.layer = 0;
            orb.scale = 1.4f;
            OnHit(a).behaviourNodes.RemoveAll(n => n is AppendStrickenMoveRequestNode);
        }

        private static void MakeMeteor(AbilityDefinition a, float hit, float ground)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes;
            Quicken(nodes, 1.6f);
            nodes.RemoveAll(n => n is AppendMoveRequestNode);
            InstantiateProjectileNode rock = nodes.OfType<InstantiateProjectileNode>().Single();
            rock.ammoName = MoreArrows.Meteor;
            rock.targetDist = MeteorFar;
            rock.cancelRotation = true;
            AbilitySensorDefinition direct = OnHit(a), fire = NewSkills.Copy(direct);
            direct.behaviourNodes.OfType<AppendStrickenMoveRequestNode>().Single().fDist = 1.5f;
            NewSkills.Hit(a, hit);
            NewSkills.AfterDamage(a, NewSkills.Donor(504, Burn), 6, 0f);
            ((OnThisProjectileHitToEntityEventCondition)fire.eventCondition).layer = 2;
            fire.behaviourNodes.RemoveAll(n => n is AppendStrickenMoveRequestNode || n is GolemImpactWaitNode || n is InstantiateEffectNode);
            var burning = new AbilityDefinition { sensorDefinitions = new List<AbilitySensorDefinition> { fire } };
            NewSkills.Hit(burning, ground);
            a.sensorDefinitions.Add(fire);
        }

        // The first hit is the bolt's own; every next one is a strike with a number one higher, so that the chain knows its length.
        private static void MakeChain(AbilityDefinition a, int level, float hit)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes;
            Quicken(nodes, 2f);
            InstantiateProjectileNode bolt = nodes.OfType<InstantiateProjectileNode>().Single();
            bolt.ammoName = MoreArrows.Bolt;
            bolt.scale = 1.1f;
            AbilitySensorDefinition first = OnHit(a);
            first.behaviourNodes.RemoveAll(n => n is AppendStrickenMoveRequestNode);
            NewSkills.Hit(a, hit);
            NewSkills.AfterDamage(a, NewSkills.Donor(352, Paralysis), 3, 0f);
            for (int i = 0; i < Chain.Leaps[level]; i++)
            {
                AbilitySensorDefinition next = NewSkills.Copy(first);
                ((OnThisProjectileHitToEntityEventCondition)next.eventCondition).layer = i + 2;
                a.sensorDefinitions.Add(next);
            }
        }

        private static void MakeBlizzard(AbilityDefinition a)
        {
            List<BaseSpellAssemblyNode> nodes = Cast(a).behaviourNodes;
            Quicken(nodes, 1.5f);
            nodes.RemoveAll(n => n is AppendMoveRequestNode);
            InstantiateProjectileNode cloud = nodes.OfType<InstantiateProjectileNode>().Single();
            cloud.ammoName = MoreArrows.Cloud;
            cloud.layer = 0;
            cloud.scale = 0.01f; // only a place where the ice comes from
            cloud.targetDist = MeteorFar;
            OnHit(a).behaviourNodes.RemoveAll(n => n is AppendStrickenMoveRequestNode);
        }

        // --- the cursor ---

        // From the heroine's hand to the cursor; with a gamepad, the aimed direction at a middle distance.
        internal static Vector3 ToCursor(SpellSensorRunData data, float far)
        {
            Vector3 way;
            if (data._controlDashboard.aimFromGamepad) { way = ((Vector3)data._controlDashboard.aimDirection).normalized * far * 0.7f; }
            else { way = Camera.main.ScreenToWorldPoint(data._controlDashboard.mousePosition) - data.owner.GetCmpt<GolemPhysicsCmpt>().firePoint.position; }
            way.z = 0f;
            return Vector3.ClampMagnitude(way, far);
        }
    }

    // Projectiles of these skills: copies of the game's own with another way to fly.
    internal static class MoreArrows
    {
        internal const int Crystal = 990302, Meteor = 990303, Falling = 990304, Landing = 990305, Orb = 990306, Bolt = 990307, Strike = 990308, IceOrb = 990309, Cloud = 990310, Discharges = 8, Shards = 16, Flakes = 20;
        private static readonly Dictionary<int, int> Plain = new Dictionary<int, int> { { Crystal, 185 }, { Meteor, 297 }, { Falling, 184 }, { Orb, 210 }, { Bolt, 208 }, { Strike, 247 }, { IceOrb, 210 }, { Cloud, 210 } };

        // After the arrows got their longer way.
        internal static void Make(Dictionary<int, ProjectileDefinition> all)
        {
            if (all.ContainsKey(Crystal)) { return; }
            var made = new Dictionary<int, ProjectileDefinition>();
            foreach (KeyValuePair<int, int> p in Plain)
            {
                ProjectileDefinition d = NewSkills.Copy(all[p.Value]);
                d.number = p.Key;
                made[p.Key] = d;
            }
            Nodes(made[Crystal]).OfType<ProjectileInstantiateProjectileNode>().Single().scale = 2.6f; // the blast

            ProjectileDefinition landing = NewSkills.Copy(all[168]); // an invisible circle
            landing.number = Landing;
            landing.projectileTriggerTarget = ProjectileTriggerTarget.Enemy | ProjectileTriggerTarget.Breakable;
            landing.enablePenetrateObject = EnablePenetrateObject.Enemy | EnablePenetrateObject.Breakable;
            made[Landing] = landing;

            ProjectileInstantiateProjectileNode child = Nodes(made[Crystal]).OfType<ProjectileInstantiateProjectileNode>().Single();
            ProjectileDefinition falling = made[Falling];
            falling.triggerSwitch = false; // passes over everyone and hurts only where it lands
            AppendProjectileMoveNode arc = Nodes(falling).OfType<AppendProjectileMoveNode>().Single();
            arc.projectileTweenType = ProjectileTweenType.Jump;
            arc.useAniCurve = false;
            arc.fDist = 6f;
            arc.duration = 0.75f;
            arc.jumpHeight = 4.5f;
            falling.sensorDefinitions.behaviourNodes = new List<BaseSpellAssemblyNode> { arc, new ProjectileWaitNode { duration = 0.75f }, Child(child, Landing, 0.65f) };

            ProjectileDefinition orb = made[Orb];
            orb.triggerSwitch = false;
            AppendProjectileMoveNode way = Nodes(orb).OfType<AppendProjectileMoveNode>().Single();
            way.useAniCurve = false;
            way.fDist = 10f;
            way.duration = Discharges * 0.4f + 0.1f;
            var steps = new List<BaseSpellAssemblyNode> { way };
            for (int i = 0; i < Discharges; i++)
            {
                steps.Add(new ProjectileWaitNode { duration = 0.4f });
                steps.Add(Child(child, 247, 1.1f));
            }
            steps.Add(new ProjectileWaitNode { duration = 0.1f });
            orb.sensorDefinitions.behaviourNodes = steps;

            ProjectileDefinition bolt = made[Bolt];
            bolt.isTriggerDisappear = true;
            Nodes(bolt).RemoveAll(n => n is ProjectileInstantiateProjectileNode);
            AppendProjectileMoveNode dart = Nodes(bolt).OfType<AppendProjectileMoveNode>().Single();
            dart.fDist = 13f;
            dart.duration = 0.5f;
            Nodes(bolt).OfType<ProjectileWaitNode>().Single().duration = 0.5f;
            made[Strike].maxHitCount = 1;

            ProjectileDefinition ice = made[IceOrb];
            ice.triggerSwitch = false;
            AppendProjectileMoveNode drift = Nodes(ice).OfType<AppendProjectileMoveNode>().Single();
            drift.useAniCurve = false;
            drift.fDist = 9f;
            drift.duration = Shards * 0.18f;
            var turn = new List<BaseSpellAssemblyNode> { drift };
            for (int i = 0; i < Shards; i++)
            {
                turn.Add(new ProjectileWaitNode { duration = 0.18f });
                turn.Add(Around(child, 234, 0.9f, i * 137.5f % 360f, 0.3f, false));
            }
            turn.Add(Child(child, 354, 2.2f));
            ice.sensorDefinitions.behaviourNodes = turn;

            ProjectileDefinition cloud = made[Cloud];
            cloud.triggerSwitch = false;
            var fall = new List<BaseSpellAssemblyNode>();
            for (int i = 0; i < Flakes; i++)
            {
                // spread evenly over the circle, in no visible order
                fall.Add(Around(child, 354, 1.3f, i * 137.5f % 360f, 3.2f * Mathf.Sqrt((i * 7 % Flakes + 0.5f) / Flakes), true));
                fall.Add(new ProjectileWaitNode { duration = 4f / Flakes });
            }
            cloud.sensorDefinitions.behaviourNodes = fall;

            foreach (KeyValuePair<int, ProjectileDefinition> p in made) { all[p.Key] = p.Value; }
        }

        private static List<BaseSpellAssemblyNode> Nodes(ProjectileDefinition p) { return p.sensorDefinitions.behaviourNodes; }

        private static ProjectileInstantiateProjectileNode Child(ProjectileInstantiateProjectileNode like, int ammo, float scale)
        {
            ProjectileInstantiateProjectileNode n = NewSkills.Copy(like);
            n.ammoName = ammo;
            n.layer = 1;
            n.scale = scale;
            n.cancelRotation = true;
            return n;
        }

        private static ProjectileInstantiateProjectileNode Around(ProjectileInstantiateProjectileNode like, int ammo, float scale, float angle, float far, bool straight)
        {
            ProjectileInstantiateProjectileNode n = Child(like, ammo, scale);
            n.targetProjectileRotateDirection = ProjectileRotateProjectileDirection.LocalRotation;
            n.targetFireAngle = angle;
            n.targetDist = far;
            n.cancelRotation = straight;
            return n;
        }

        // When the projectiles could not be made, the skills shoot the game's own.
        internal static void Check(Dictionary<int, AbilityDefinition> abilities, Dictionary<int, ProjectileDefinition> all)
        {
            foreach (NewSkill skill in NewSkills.All)
            {
                for (int i = 0; i < 3; i++)
                {
                    AbilityDefinition a;
                    if (!abilities.TryGetValue(skill.Id + i, out a)) { continue; }
                    foreach (InstantiateProjectileNode n in NewSkills.Nodes<InstantiateProjectileNode>(a).Where(n => !all.ContainsKey(n.ammoName) && Plain.ContainsKey(n.ammoName))) { n.ammoName = Plain[n.ammoName]; }
                }
            }
        }
    }

    // Arrows of the rain come down around the cursor.
    [HarmonyPatch(typeof(AppendProjectileMoveNode), "Run")]
    internal static class RainAim
    {
        private static void Postfix(SpellSensorRunData data)
        {
            if (data == null || data.projectileRequest == null || data.projectileRequest.number != MoreArrows.Falling || data.projectileRequest.projectile == null || data.owner == null) { return; }
            List<ProjectileMovementRequest> ways = data.projectileRequest.projectile.GetCmpt<ProjectileMovementCmpt>().tweens;
            if (ways.Count == 0 || Camera.main == null || data._controlDashboard == null) { return; }
            ProjectileMovementRequest way = ways[ways.Count - 1];
            Vector3 to = data.owner.GetCmpt<GolemPhysicsCmpt>().firePoint.position + MoreSkills.ToCursor(data, MoreSkills.RainFar) + (Vector3)(UnityEngine.Random.insideUnitCircle * MoreSkills.RainWide);
            to.z = way.startPosition.z;
            way.targetPosition = to;
        }
    }

    [HarmonyPatch(typeof(InstantiateProjectileNode), "Run")]
    internal static class MeteorAim
    {
        private static void Prefix(InstantiateProjectileNode __instance, SpellSensorRunData nodeData)
        {
            if ((__instance.ammoName != MoreArrows.Meteor && __instance.ammoName != MoreArrows.Cloud) || nodeData.owner == null || Camera.main == null || nodeData._controlDashboard == null) { return; }
            __instance.targetDist = MoreSkills.ToCursor(nodeData, MoreSkills.MeteorFar).magnitude;
        }
    }

    // A leap ends at the cursor when it is nearer than the longest leap.
    [HarmonyPatch(typeof(AppendJumpRequestNode), "Run")]
    internal static class LeapAim
    {
        private static void Prefix(AppendJumpRequestNode __instance, SpellSensorRunData data)
        {
            if (data.spellContext == null || !MoreSkills.IsLeap(data.spellContext.spellNumber) || Camera.main == null || data._controlDashboard == null) { return; }
            __instance.fDist = Mathf.Max(0.5f, MoreSkills.ToCursor(data, MoreSkills.LeapFar).magnitude);
        }
    }
}
