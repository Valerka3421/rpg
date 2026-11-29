namespace Aethelgard.Entities.Monsters
    {
    
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Aethelgard.BaseClass;
    using Aethelgard.Entities;
    using Aethelgard.Entities.Monsters;
    using Aethelgard.Structs;
    using Aethelgard.World;
    using Aethelgard.Systems;
    using Aethelgard.Data;
    using Aethelgard.Net;
    using Aethelgard.Audio;
    /// <summary>
    /// Вампир — высасывает 50% нанесённого урона (Ability «vampire»,
    /// лечение в Rules.ResolveAttack), глубокие этажи. Раньше Ability был
    /// «poison» по переносу из JSON — вампир травил вместо вампиризма
    /// (см. SharedSimulationTests.VampireMonster_LifestealsInsteadOfPoisoning).
    /// Все данные вида перенесены из data/monsters.json
    /// прямо в класс (архитектура «Пример»: данные живут в классе).
    /// </summary>
    public class Vampire : Monster
    {
        public const string Key = "vampire";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Vampire()
        {
            _def = new MonsterData.Def
            {
                Key = "vampire",
                Name = "Вампир",
                Ch = "v",
                Hp = 70,
                Atk = 14,
                Df = 5,
                Xp = 100,
                Color = new Microsoft.Xna.Framework.Color(180,50,80),
                MinDepth = 8,
                Ability = "vampire",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public Vampire()
        {
        }
    
        /// <summary>Данные вида (перенесены из таблицы монстров в класс).</summary>
        public override MonsterData.Def Def => _def;
    
        public override void Spawn(int depth, List<Entity> list)
        {
            InitFromDef(_def, depth);
            list.Add(this);
        }
    }
}
