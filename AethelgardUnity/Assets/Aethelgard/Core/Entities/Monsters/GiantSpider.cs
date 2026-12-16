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
    /// Паук-гигант — ядовитая тварь глубоких залов подземелья (poison).
    /// </summary>
    public class GiantSpider : Monster
    {
        public const string Key = "giant_spider";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static GiantSpider()
        {
            _def = new MonsterData.Def
            {
                Key = "giant_spider",
                Name = "Паук-гигант",
                Ch = "X",
                Hp = 90,
                Atk = 17,
                Df = 3,
                Xp = 60,
                Color = new Microsoft.Xna.Framework.Color(80,60,110),
                MinDepth = 15,
                Ability = "poison",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public GiantSpider()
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
