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
    /// Рысь — опасный хищник сосновых боров и каменистых склонов (bleeding).
    /// </summary>
    public class Lynx : Monster
    {
        public const string Key = "lynx";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Lynx()
        {
            _def = new MonsterData.Def
            {
                Key = "lynx",
                Name = "Рысь",
                Ch = "y",
                Hp = 20,
                Atk = 6,
                Df = 2,
                Xp = 18,
                Color = new Microsoft.Xna.Framework.Color(180,150,100),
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
    
        public Lynx()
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
