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
    /// Виверна — крылатый огнедышащий хищник глубин (burning).
    /// </summary>
    public class Wyvern : Monster
    {
        public const string Key = "wyvern";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Wyvern()
        {
            _def = new MonsterData.Def
            {
                Key = "wyvern",
                Name = "Виверна",
                Ch = "I",
                Hp = 115,
                Atk = 21,
                Df = 5,
                Xp = 75,
                Color = new Microsoft.Xna.Framework.Color(150,90,60),
                MinDepth = 19,
                Ability = "burning",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public Wyvern()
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
