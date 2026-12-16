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
    /// Огр — тяжёлый громила подземных глубин: много HP и крепкая шкура.
    /// </summary>
    public class Ogre : Monster
    {
        public const string Key = "ogre";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Ogre()
        {
            _def = new MonsterData.Def
            {
                Key = "ogre",
                Name = "Огр",
                Ch = "J",
                Hp = 130,
                Atk = 19,
                Df = 7,
                Xp = 65,
                Color = new Microsoft.Xna.Framework.Color(160,140,100),
                MinDepth = 16,
                Ability = null,
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public Ogre()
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
