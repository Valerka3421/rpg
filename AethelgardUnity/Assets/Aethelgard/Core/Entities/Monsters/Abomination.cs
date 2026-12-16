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
    /// Мерзость — сшитое из мёртвой плоти чудовище первых этажей «Глубин».
    /// </summary>
    public class Abomination : Monster
    {
        public const string Key = "abomination";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Abomination()
        {
            _def = new MonsterData.Def
            {
                Key = "abomination",
                Name = "Мерзость",
                Ch = "Z",
                Hp = 150,
                Atk = 24,
                Df = 8,
                Xp = 80,
                Color = new Microsoft.Xna.Framework.Color(110,130,90),
                MinDepth = 21,
                Ability = null,
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public Abomination()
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
