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
    /// Некромант — заклинатель глубин, бьёт издалека (ranged).
    /// </summary>
    public class Necromancer : Monster
    {
        public const string Key = "necromancer";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Necromancer()
        {
            _def = new MonsterData.Def
            {
                Key = "necromancer",
                Name = "Некромант",
                Ch = "C",
                Hp = 80,
                Atk = 17,
                Df = 3,
                Xp = 70,
                Color = new Microsoft.Xna.Framework.Color(110,90,150),
                MinDepth = 18,
                Ability = "ranged",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public Necromancer()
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
