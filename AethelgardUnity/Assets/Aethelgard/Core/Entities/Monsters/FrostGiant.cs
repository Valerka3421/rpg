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
    /// Ледяной великан — исполин мёрзлых залов, сковывает движения (slow).
    /// </summary>
    public class FrostGiant : Monster
    {
        public const string Key = "frost_giant";
    
        /// <summary>Данные вида до масштабирования (статический конструктор ниже).</summary>
        private static readonly MonsterData.Def _def;
    
        static FrostGiant()
        {
            _def = new MonsterData.Def
            {
                Key = "frost_giant",
                Name = "Ледяной великан",
                Ch = "F",
                Hp = 180,
                Atk = 28,
                Df = 10,
                Xp = 85,
                Color = new Microsoft.Xna.Framework.Color(170,210,235),
                MinDepth = 24,
                Ability = "slow",
                Boss = false,
                BossDepth = 0,
                OverworldOnly = false,
                Passive = false,
                Flees = false,
                Gold = true,
            };
        }
    
        public FrostGiant()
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
