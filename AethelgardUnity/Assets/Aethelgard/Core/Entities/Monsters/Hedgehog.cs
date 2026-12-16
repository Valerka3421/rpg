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
    /// Ёж — колючий зверёк с крепкой шкуркой, водится в рощах и на лугах.
    /// </summary>
    public class Hedgehog : Monster
    {
        public const string Key = "hedgehog";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Hedgehog()
        {
            _def = new MonsterData.Def
            {
                Key = "hedgehog",
                Name = "Ёж",
                Ch = "i",
                Hp = 12,
                Atk = 3,
                Df = 2,
                Xp = 11,
                Color = new Microsoft.Xna.Framework.Color(140,120,90),
                MinDepth = 1,
                Ability = null,
                Boss = false,
                BossDepth = 0,
                OverworldOnly = true,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public Hedgehog()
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
