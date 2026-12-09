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

        /// <summary>Стихия сущности. У монстров берётся из бестиария,
        /// у игрока заменяется стихией оружия/брони (см. Elements).</summary>
        public Aethelgard.Data.Element Element = Aethelgard.Data.Element.Neutral;

        /// <summary>
        /// Элитная особь (статы ×2, золото ×3): флаг ставит MonsterFactory.ApplyElite
        /// в момент спавна. По нему CombatSystem выдаёт бонусное золото и
        /// гарантированный дроп (панцирь элитной черепахи).
        /// </summary>
        public bool Elite;

        // ── Чемпионские модификаторы (#7, волна чемпионов) ──
        /// <summary>Бит-флаги чемпиона: 0 = обычная особь. Биты см. константы
        /// ниже. Ставит MonsterFactory (ролл 10% при спавне не-элитки/не-босса)
        /// или вручную любой системой (мини-боссы и т.п.) — поведение
        /// (CombatSystem) и рендер (обводка) работают с ЛЮБОЙ сущностью.</summary>
        public int Champion = 0;

        /// <summary>Щитоносец: 40% шанс полностью заблокировать любой удар.</summary>
        public const int ChampionShield = 1;
        /// <summary>Вампир: лечится на 50% нанесённого игроку урона.</summary>
        public const int ChampionVampire = 2;
        /// <summary>Взрыв: при смерти взрывается — урон игрокам в радиусе 2.</summary>
        public const int ChampionBlast = 4;
        /// <summary>Стая: при первом ударе зовёт 2 таких же мобов рядом.</summary>
        public const int ChampionPack = 8;

        /// <summary>Внутренний маркер «усиление уже применено» (HP ×1.5 + префикс
        /// имени, MonsterFactory.ApplyChampion). Едет в MonsterSave вместе с
        /// флагами — после загрузки повторное усиление не срабатывает.</summary>
        public const int ChampionBoosted = 0x100;

        /// <summary>Флаги чемпиона без служебного маркера усиления.</summary>
        public int ChampionFlags => Champion & (ChampionShield | ChampionVampire
            | ChampionBlast | ChampionPack);

        /// <summary>Стая уже звала подкрепление (первый удар засчитан).
        /// Транзиент — после загрузки чемпион может позвать ещё раз.</summary>
        public bool PackCalled;
    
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

        // ── Спутники игрока (Dungeon.Companions) ──
        /// <summary>Сущность — спутник, а не монстр/NPC.</summary>
        public bool IsCompanion;
        /// <summary>Тип спутника: spirit / undead / beast (см. CompanionSystem).</summary>
        public string CompanionKind = "";
    
        // Поведенческие флаги монстров (python: passive/flees/ranged/healer)
        public bool Passive;
        public bool Flees;
        public bool Ranged;
        public bool Healer;
    
        public Entity() { }

        /// <summary>
        /// Лениво применить чемпионское усиление (HP ×1.5 + префикс имени),
        /// если флаги чемпиона ещё не усилены (нет маркера ChampionBoosted).
        /// Ленивость нужна потому, что MonsterFactory.Create вызывается ДО
        /// Spawn/InitFromDef, который перезаписывает статы и имя; боевой слой
        /// (CombatSystem) зовёт это при первом контакте. Идемпотентно.
        /// </summary>
        public void EnsureChampion()
        {
            if (Champion != 0 && (Champion & ChampionBoosted) == 0)
                MonsterFactory.ApplyChampion(this);
        }
    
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
