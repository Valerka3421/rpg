using Microsoft.Xna.Framework;
    
    namespace Aethelgard.Entities
    {
    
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
    using Aethelgard.Audio;
    /// <summary>
    /// Универсальная сущность мира: монстр, NPC или заготовка игрока.
    /// Наследует Specific (BaseClass) — статы и статусы живут там.
    /// Сохраняет конструктор оригинала для совместимости с World/WorldGen.
    /// </summary>
    public class Entity : Specific
    {
        /// <summary>Ключ монстра в таблице данных (например "rat", "boss_goblin_king").</summary>
        public string MonsterKey = "";

        /// <summary>
        /// Элитная особь (статы ×2, золото ×3): флаг ставит MonsterFactory.ApplyElite
        /// в момент спавна. По нему CombatSystem выдаёт бонусное золото и
        /// гарантированный дроп (панцирь элитной черепахи).
        /// </summary>
        public bool Elite;
    
        /// <summary>Базовые статы на момент спавна — для корректного
        /// масштабирования под размер отряда без накопления множителей.</summary>
        public int BaseMaxHp { get; set; }
        public int BaseAtk { get; set; }
    
        // Поля охранников города
        public int HomeX, HomeY;
        public float GuardTimer;

        // ── Расписание горожанина («живой город») ──
        // Маршрут из CityDefs.NpcSchedules (дом → работа → рынок → дом);
        // двигает статический хелпер NpcSchedule.UpdateNpcSchedule — общий
        // для SP (GameController.UpdateCitySchedules) и MP (GameCore).
        public NpcWaypoint[]? Schedule;
        public int WaypointIndex;   // текущая точка маршрута
        public float WaitTimer;     // пауза на точке, сек
        public float StepTimer;     // накопитель шага (шаг каждые 0.5 с)
        public string? ActionLabel; // занятие («куёт мечи») — рядом с именем

        // Флаги NPC
        public bool IsMerchant;
        public bool IsNpc;
        public string? NpcType;
    
        // Поведенческие флаги монстров (python: passive/flees/ranged/healer)
        public bool Passive;
        public bool Flees;
        public bool Ranged;
        public bool Healer;
    
        public Entity() { }
    
        public Entity(int x, int y, int hp, int maxHp, int atk, int df,
                      string name, char ch, Color color, int xpValue = 0,
                      bool boss = false, string? ability = null)
        {
            X = x; Y = y;
            Hp = hp; MaxHp = maxHp;
            BaseMaxHp = maxHp;
            Atk = atk; Df = df;
            BaseAtk = atk;
            Name = name; Ch = ch; Color = color;
            XpValue = xpValue;
            Boss = boss;
            Ability = ability;
        }
    }
}
