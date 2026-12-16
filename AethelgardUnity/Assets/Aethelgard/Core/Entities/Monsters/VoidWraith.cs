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
    /// Пустотный призрак — страж самых глубоких залов, рвёт плоть (bleeding).
    /// </summary>
    public class VoidWraith : Monster
    {
        public const string Key = "void_wraith";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static VoidWraith()
        {
            _def = new MonsterData.Def
            {
                Key = "void_wraith",
                Name = "Пустотный призрак",
                Ch = "R",
                Hp = 170,
                Atk = 36,
                Df = 8,
                Xp = 100,
                Color = new Microsoft.Xna.Framework.Color(90,80,160),
                MinDepth = 30,
                Ability = "bleeding",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public VoidWraith()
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
