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
    /// Зомби — восставший мертвец кладбищ и руин; встречается и наверху,
    /// и в верхних этажах подземелья.
    /// </summary>
    public class Zombie : Monster
    {
        public const string Key = "zombie";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Zombie()
        {
            _def = new MonsterData.Def
            {
                Key = "zombie",
                Name = "Зомби",
                Ch = "z",
                Hp = 22,
                Atk = 5,
                Df = 1,
                Xp = 18,
                Color = new Microsoft.Xna.Framework.Color(120,150,110),
                MinDepth = 3,
                Ability = null,
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public Zombie()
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
