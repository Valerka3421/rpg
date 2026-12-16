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

namespace Aethelgard.Entities.Monsters
{

    /// <summary>
    /// Адская гончая — быстрый огненный хищник глубоких этажей (burning).
    /// </summary>
    public class Hellhound : Monster
    {
        public const string Key = "hellhound";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Hellhound()
        {
            _def = new MonsterData.Def
            {
                Key = "hellhound",
                Name = "Адская гончая",
                Ch = "Q",
                Hp = 140,
                Atk = 32,
                Df = 5,
                Xp = 90,
                Color = new Microsoft.Xna.Framework.Color(200,70,40),
                MinDepth = 27,
                Ability = "burning",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public Hellhound()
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
