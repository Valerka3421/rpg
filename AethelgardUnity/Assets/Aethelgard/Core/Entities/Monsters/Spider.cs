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
    /// Паук — ядовитый обитатель тёмных лесов и руин (poison).
    /// </summary>
    public class Spider : Monster
    {
        public const string Key = "spider";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Spider()
        {
            _def = new MonsterData.Def
            {
                Key = "spider",
                Name = "Паук",
                Ch = "x",
                Hp = 10,
                Atk = 3,
                Df = 0,
                Xp = 9,
                Color = new Microsoft.Xna.Framework.Color(90,80,120),
                MinDepth = 1,
                Ability = "poison",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = true,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public Spider()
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
