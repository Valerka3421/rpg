using System;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Systems;
using NUnit.Framework;

namespace Aethelgard.Tests
{
    /// <summary>
    /// Проверки восстановленных систем: стихии, мемориальные данжи,
    /// бонус выживания и ежедневные квесты.
    /// </summary>
    public class ElementSystemTests
    {
        [Test]
        public void Multiplier_FireBeatsIce()
        {
            Assert.AreEqual(2.0, Elements.Multiplier(Element.Fire, Element.Ice), 1e-9);
            Assert.AreEqual(0.5, Elements.Multiplier(Element.Ice, Element.Fire), 1e-9);
        }

        [Test]
        public void Multiplier_SameElementResists()
        {
            Assert.AreEqual(0.5, Elements.Multiplier(Element.Fire, Element.Fire), 1e-9);
            Assert.AreEqual(1.0, Elements.Multiplier(Element.Neutral, Element.Fire), 1e-9);
        }

        [Test]
        public void Parse_UnknownIsNeutral()
        {
            Assert.AreEqual(Element.Neutral, Elements.Parse("nonsense"));
            Assert.AreEqual(Element.Shadow, Elements.Parse("shadow"));
        }

        [Test]
        public void MonsterData_AssignsElements()
        {
            Assert.AreEqual(Element.Shadow, MonsterData.Get("skeleton")!.Element);
            Assert.AreEqual(Element.Earth, MonsterData.Get("golem")!.Element);
            Assert.AreEqual(Element.Fire, MonsterData.Get("dragonling")!.Element);
            Assert.AreEqual(Element.Neutral, MonsterData.Get("rat")!.Element);
        }

        [Test]
        public void SpawnedMonster_CopiesElement()
        {
            var skeleton = MonsterData.CreateEntity("skeleton", 1);
            Assert.AreEqual(Element.Shadow, skeleton.Element);
        }

        [Test]
        public void PlayerElements_ComeFromEquipment()
        {
            var player = new Player("warrior");
            player.Weapon = "dragon_blade";
            player.Armor = "shell_cuirass";
            Assert.AreEqual(Element.Fire, Elements.AttackElementOf(player));
            Assert.AreEqual(Element.Water, Elements.DefenseElementOf(player));

            player.Weapon = "sword";
            Assert.AreEqual(Element.Neutral, Elements.AttackElementOf(player));
        }

        [Test]
        public void ItemData_AssignsWeaponAndArmorElements()
        {
            Assert.AreEqual(Element.Fire, ItemData.Get("dragon_blade")!.Element);
            Assert.AreEqual(Element.Water, ItemData.Get("shell_cuirass")!.Element);
            Assert.AreEqual(Element.Neutral, ItemData.Get("sword")!.Element);
        }

        [Test]
        public void MemorialDungeons_CheckTrophiesAndLevel()
        {
            var player = new Player("warrior");
            player.Trophies = 3;
            player.Level = 20;
            Assert.IsTrue(MemorialDungeons.IsAccessible("dragon_cavern", player));

            player.Level = 19;
            Assert.IsFalse(MemorialDungeons.IsAccessible("dragon_cavern", player));

            player.Trophies = 5;
            player.Level = 10;
            Assert.IsTrue(MemorialDungeons.IsAccessible("lich_ruins", player));
            Assert.AreEqual("L", MemorialDungeons.ByBossKey("L")!.BossKey);
        }

        [Test]
        public void XPSurvivalBonus_GrowsWithHoursAndCaps()
        {
            var player = new Player("warrior");
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            XPSurvivalBonus.OnDeath(player, start);

            Assert.AreEqual(0.0, XPSurvivalBonus.Bonus(player, start), 1e-9);
            Assert.AreEqual(0.10, XPSurvivalBonus.Bonus(player, start.AddHours(2)), 1e-9);
            Assert.AreEqual(0.30, XPSurvivalBonus.Bonus(player, start.AddHours(100)), 1e-9);
            Assert.AreEqual(110, XPSurvivalBonus.Apply(player, 100, start.AddHours(2)));
        }

        [Test]
        public void DailyQuests_AreRegistered()
        {
            foreach (var key in QuestData.DailyQuestKeys)
            {
                Assert.IsNotNull(QuestData.Get(key), key);
                Assert.IsTrue(QuestData.Quests.ContainsKey(key), key);
            }
        }

        [Test]
        public void QuestLog_RefreshDailies_ResetsOnNewDay()
        {
            var log = new QuestLog();
            log.RefreshDailies(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
            Assert.IsTrue(log.Available.Contains("daily_kill_5"));

            log.Accept("daily_kill_5", 5);
            Assert.IsTrue(log.Active.ContainsKey("daily_kill_5"));

            log.RefreshDailies(new DateTime(2026, 1, 2, 0, 0, 1, DateTimeKind.Utc));
            Assert.IsFalse(log.Active.ContainsKey("daily_kill_5"));
            Assert.IsTrue(log.Available.Contains("daily_kill_5"));
        }

        [Test]
        public void QuestLog_AnyMonsterKillCounts()
        {
            var log = new QuestLog();
            log.RefreshDailies(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
            log.Accept("daily_kill_5", 5);

            log.UpdateKill('r');
            Assert.AreEqual(1, log.Active["daily_kill_5"].Progress);
        }

        [Test]
        public void QuestLog_RaidTargetMatchesAllThree()
        {
            var log = new QuestLog();
            log.RefreshDailies(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
            log.Accept("daily_raid_gob", 20);

            log.UpdateKill('a');
            log.UpdateKill('s');
            Assert.AreEqual(2, log.Active["daily_raid_gob"].Progress);
        }
    }
}
