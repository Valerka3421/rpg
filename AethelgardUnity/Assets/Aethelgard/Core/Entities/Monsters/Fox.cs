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
    /// Лиса — пугливый хищник поверхности (flees). Обитает в лесах и на лугах.
    /// </summary>
    public class Fox : Monster
    {
        public const string Key = "fox";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static Fox()
        {
            _def = new MonsterData.Def
            {
                Key = "fox",
                Name = "Лиса",
                Ch = "f",
                Hp = 10,
                Atk = 3,
                Df = 0,
                Xp = 9,
                Color = new Microsoft.Xna.Framework.Color(220,120,50),
                MinDepth = 1,
                Ability = null,
                Boss = false,
                BossDepth = 0,
                OverworldOnly = true,
                Passive = false,
                Flees = true,
                Gold = false,
            };
        }
    
        public Fox()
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
