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
    /// Барсук — плотный и упрямый зверь осенних лесов и каменистых склонов.
    /// </summary>
    public class Badger : Monster
    {
        public const string Key = "badger";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Badger()
        {
            _def = new MonsterData.Def
            {
                Key = "badger",
                Name = "Барсук",
                Ch = "k",
                Hp = 16,
                Atk = 5,
                Df = 2,
                Xp = 14,
                Color = new Microsoft.Xna.Framework.Color(110,105,100),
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
    
        public Badger()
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
