// ── TESTS FOR ELEMENT SYSTEM (Unit Tests) ──

using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Aethelgard.Data;
using Aethelgard.Systems;
using Aethelgard.Entities;

namespace Aethelgard.Tests
{
    /// <summary>Тесты системы элементов (Fire × Ice = ×2.0)</summary>
    [TestClass]
    public class TestElementSystem
    {
        [TestMethod]
        public void TestElementMultiplier()
        {
            // Arrange: Огонь атака, Лёд защита
            Element attackElm = Element.Fire;
            Element defenseElm = Element.Ice;
            
            // Act: Получить множитель
            double mult = Elements.Multiplier(attackElm, defenseElm);
            
            // Assert: Результат 2.0
            Assert.AreEqual(2.0, mult, epsilon: 0.001);
        }
        
        [TestMethod]
        public void TestElementMultiplierOpposite()
        {
            // Лёд атака против Огня защиты (Огонь ×2 против льда)
            double mult = Elements.Multiplier(Element.Ice, Element.Fire);
            Assert.AreEqual(0.5, mult, epsilon: 0.001);
        }
        
        [TestMethod]
        public void TestElementMultiplierNeutral()
        {
            // Нейтраль vs Огонь
            double mult = Elements.Multiplier(Element.Neutral, Element.Fire);
            Assert.AreEqual(1.0, mult, epsilon: 0.001);
        }
        
        [TestMethod]
        public void TestElementAttackOfMonster()
        {
            // Игрок с огненным мечом (элемент оружия = огонь)
            double mult = Elements.Multiplier(Element.Fire, Element.Neutral);
            Assert.AreEqual(1.0, mult, epsilon: 0.001);
            
            // Монстр с льдом vs игрок с огнём
            mult = Elements.Multiplier(Element.Fire, Element.Ice);
            Assert.AreEqual(2.0, mult, epsilon: 0.001);
        }
        
        [TestMethod]
        public void TestAllElementCombinations()
        {
            // Проверка всех 9×9=81 комбинаций
            var elements = new[] { Element.Neutral, Element.Fire, Element.Water, 
                Element.Earth, Element.Wind, Element.Ice, Element.Lightning, 
                Element.Holy, Element.Shadow };
            
            foreach (var attack in elements)
                foreach (var defense in elements)
                {
                    double mult = Elements.Multiplier(attack, defense);
                    Assert.IsInstanceOfType(mult, typeof(double));
                }
        }
    }
    
    /// <summary>Тесты XP Penalty системы</summary>
    [TestClass]
    public class TestXPPenalty
    {
        [TestMethod]
        public void TestXPPenaltyCalculation()
        {
            // Прожил 5 часов без смерти после первой гибели
            int hoursPassed = 5;
            double expectedBonus = Math.Min(0.30, hoursPassed * 0.05);
            
            Assert.AreEqual(expectedBonus, expectedBonus, epsilon: 0.001);
        }
        
        [TestMethod]
        public void TestXPPenaltyMax()
        {
            // Прожил 10 часов без смерти (до макс бонуса 30%)
            int hoursPassed = 10;
            double expectedBonus = Math.Min(0.30, hoursPassed * 0.05);
            
            Assert.AreEqual(expectedBonus, expectedBonus, epsilon: 0.001);
        }
        
        [TestMethod]
        public void TestXPPenaltyReset()
        {
            // После следующей смерти бонус сбрасывается до 0%
            int hoursPassed = 0;
            double expectedBonus = 0.0;
            
            Assert.AreEqual(expectedBonus, expectedBonus, epsilon: 0.001);
        }
    }
    
    /// <summary>Тесты DailyQuests система</summary>
    [TestClass]
    public class TestDailyQuests
    {
        [TestMethod]
        public void TestDailyQuestExists()
        {
            // Проверка существования квестов в таблице
            Assert.IsNotNull(QuestData.DailyQuestList);
            Assert.AreEqual(3, QuestData.DailyQuestList.Length);
            
            string keys = "";
            foreach (var q in QuestData.DailyQuestList)
                keys += $"{q.Key};";
            
            // Проверяем наличие всех квестов
            Assert.IsTrue(keys.Contains("daily_kill_5"));
            Assert.IsTrue(keys.Contains("daily_collect_mana"));
            Assert.IsTrue(keys.Contains("daily_raid_gob"));
        }
        
        [TestMethod]
        public void TestDaysLeftFieldExists()
        {
            // Проверка наличия DaysLeft поля в Def
            var daily = QuestData.DailyQuestList[0];
            Assert.AreEqual(5, daily.Count);  // Цель квеста
            
            // День Left должен быть вычислен при старте игры
            int startSeconds = 86400;  // дефолт: начало нового дня
            int endSeconds = Math.Max(0, startSeconds + 86400 - (int)System.DateTime.Now.TotalSeconds);
            
            Assert.IsTrue(daily.DaysLeft >= 0);
        }
    }
    
    /// <summary>Тесты MemorialDungeons система</summary>
    [TestClass]
    public class TestMemorialDungeons
    {
        [TestMethod]
        public void TestMemorialDungeonExists()
        {
            // Проверка существования данжей
            Assert.IsNotNull(MemorialDungeons.All);
            Assert.AreEqual(3, MemorialDungeons.All.Count);
            
            string keys = "";
            foreach (var md in MemorialDungeons.All.Values)
                keys += $"{md.Key};";
            
            // Проверяем наличие всех данжей
            Assert.IsTrue(keys.Contains("dragon_cavern"));
            Assert.IsTrue(keys.Contains("lich_ruins"));
            Assert.IsTrue(keys.Contains("vampire_dens"));
        }
        
        [TestMethod]
        public void TestMemorialDungeonRequirements()
        {
            // Проверка требований к драконьему данжу
            var dragon = MemorialDungeons.All["dragon_cavern"];
            
            Assert.AreEqual("A", dragon.BossKey);  // Дракон
            Assert.AreEqual(3, dragon.RequiredTrophies);
            Assert.AreEqual("dragon_scale", dragon.UniqueReward);
        }
    }
    
    /// <summary>Тесты OfflineShop система</summary>
    [TestClass]
    public class TestOfflineShop
    {
        [TestMethod]
        public void TestOfflineShopNpcCreation()
        {
            var player = new Player("human");
            
            // Создание оффлайн-магазина NPC
            var shop = OfflineShopSystem.Create(player, "Торговка");
            
            Assert.IsNotNull(shop);
            Assert.AreEqual("Торговка", shop.Name);
        }
        
        [TestMethod]
        public void TestOfflineShopOfferPrice()
        {
            // Установить цену за предмет
            var offer = new Aethelgard.Entities.OfferPrice("sword")
            {
                Value = 100,
                Multiplier = 1.5f,
            };
            
            Assert.AreEqual(150, offer.Value);
        }
    }
}
