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
    /// Змея — быстрый ядовитый хищник болот, лугов и побережий (poison).
    /// </summary>
    public class Snake : Monster
    {
        public const string Key = "snake";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Snake()
        {
            _def = new MonsterData.Def
            {
                Key = "snake",
                Name = "Змея",
                Ch = "n",
                Hp = 9,
                Atk = 3,
                Df = 0,
                Xp = 9,
                Color = new Microsoft.Xna.Framework.Color(130,170,80),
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
    
        public Snake()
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
