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
    /// Ворон — падальщик мёртвых земель и кладбищ, рвёт кровоточащими когтями.
    /// </summary>
    public class Raven : Monster
    {
        public const string Key = "raven";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Raven()
        {
            _def = new MonsterData.Def
            {
                Key = "raven",
                Name = "Ворон",
                Ch = "t",
                Hp = 9,
                Atk = 3,
                Df = 0,
                Xp = 9,
                Color = new Microsoft.Xna.Framework.Color(60,60,80),
                MinDepth = 1,
                Ability = "bleeding",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = true,
                Passive = false,
                Flees = false,
                Gold = false,
            };
        }
    
        public Raven()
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
