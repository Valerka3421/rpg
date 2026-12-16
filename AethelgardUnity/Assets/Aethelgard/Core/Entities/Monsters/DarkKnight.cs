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
    /// Тёмный рыцарь — закованный в броню страж глубин (bleeding).
    /// </summary>
    public class DarkKnight : Monster
    {
        public const string Key = "dark_knight";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static DarkKnight()
        {
            _def = new MonsterData.Def
            {
                Key = "dark_knight",
                Name = "Тёмный рыцарь",
                Ch = "N",
                Hp = 105,
                Atk = 20,
                Df = 6,
                Xp = 70,
                Color = new Microsoft.Xna.Framework.Color(70,70,90),
                MinDepth = 17,
                Ability = "bleeding",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public DarkKnight()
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
