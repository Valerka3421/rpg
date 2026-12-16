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
    /// Жаба — болотная тварь с ядовитым касанием (poison).
    /// </summary>
    public class Frog : Monster
    {
        public const string Key = "frog";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Frog()
        {
            _def = new MonsterData.Def
            {
                Key = "frog",
                Name = "Жаба",
                Ch = "q",
                Hp = 8,
                Atk = 2,
                Df = 1,
                Xp = 7,
                Color = new Microsoft.Xna.Framework.Color(90,160,70),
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
    
        public Frog()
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
