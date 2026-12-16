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
    /// Фабрика монстров: по ключу создаёт экземпляр нужного вида.
    /// Вызывается из MonsterData.CreateEntity; реестр AllKeys используется
    /// для построения таблицы MonsterData.All прямо из классов монстров.
    /// </summary>
    public static class MonsterFactory
    {
        /// <summary>Все виды монстров (ключ таблицы → класс).</summary>
        public static readonly string[] AllKeys =
        {
            "rat", "goblin", "archer", "skeleton", "shaman", "orc", "troll",
            "demon", "vampire", "dragonling", "golem", "wraith", "zombie",
            "giant_spider", "ogre", "dark_knight", "necromancer", "wyvern",
            "abomination", "frost_giant", "hellhound", "void_wraith",
            "deer", "wolf", "bear", "slime", "boar", "crab", "murloc", "turtle",
            "fox", "hare", "badger", "frog", "snake", "spider", "raven",
            "hedgehog", "lynx",
            "boss_g_5", "boss_l_10", "boss_v_15", "boss_a_20",
        };
    
        /// <summary>Создать монстра вида key. Неизвестный ключ → null.
        /// Здесь же — ролл чемпиона (10%, флаги см. Entity.Champion*):
        /// боссы исключаются; элитки отсеиваются в MonsterData.CreateEntity /
        /// Create(key, elite) — если элитку применили позже, ApplyElite
        /// затирает чемпионские флаги (чемпион — всегда не-элитка).
        /// Флаги перезапуск Spawn не трогает; статы/имя усиливаются лениво
        /// (Entity.EnsureChampion при первом боевом контакте).</summary>
        public static Monster? Create(string key)
        {
            // Явный тип цели: без него switch с null-рукой не имеет «лучшего
            // общего типа» (CS8506).
            Monster? monster = key switch
            {
            "rat" => new Rat(),
            "goblin" => new Goblin(),
            "archer" => new Archer(),
            "skeleton" => new Skeleton(),
            "shaman" => new Shaman(),
            "orc" => new Orc(),
            "troll" => new Troll(),
            "demon" => new Demon(),
            "vampire" => new Vampire(),
            "dragonling" => new Dragonling(),
            "golem" => new Golem(),
            "wraith" => new Wraith(),
            "zombie" => new Zombie(),
            "giant_spider" => new GiantSpider(),
            "ogre" => new Ogre(),
            "dark_knight" => new DarkKnight(),
            "necromancer" => new Necromancer(),
            "wyvern" => new Wyvern(),
            "abomination" => new Abomination(),
            "frost_giant" => new FrostGiant(),
            "hellhound" => new Hellhound(),
            "void_wraith" => new VoidWraith(),
            "deer" => new Deer(),
            "wolf" => new Wolf(),
            "bear" => new Bear(),
            "slime" => new Slime(),
            "boar" => new Boar(),
            "crab" => new Crab(),
            "murloc" => new Murloc(),
            "turtle" => new Turtle(),
            "fox" => new Fox(),
            "hare" => new Hare(),
            "badger" => new Badger(),
            "frog" => new Frog(),
            "snake" => new Snake(),
            "spider" => new Spider(),
            "raven" => new Raven(),
            "hedgehog" => new Hedgehog(),
            "lynx" => new Lynx(),
            "boss_g_5" => new GoblinKing(),
            "boss_l_10" => new Lich(),
            "boss_v_15" => new VampireLord(),
            "boss_a_20" => new AncientDragon(),
            _ => null,
        };
            if (monster != null && !monster.Def.Boss) RollChampion(monster);
            return monster;
        }

        /// <summary>
        /// Перегрузка с параметром elite: создаёт монстра вида key и
        /// усиливает его до элитной особи (MonsterFactory.ApplyElite).
        /// ВНИМАНИЕ: усиление ставит статы, поэтому применять нужно ПОСЛЕ
        /// Spawn (InitFromDef перезаписывает статы по данным вида) —
        /// канонический путь MonsterData.CreateEntity(key, depth, elite).
        /// Ролл чемпиона (10%, не-босс) уже произошёл в Create(key);
        /// для элитки ApplyElite затирает чемпионские флаги.
        /// </summary>
        public static Monster? Create(string key, bool elite)
        {
            var monster = Create(key); // ролл чемпиона уже внутри Create(key)
            if (monster != null && elite) ApplyElite(monster);
            return monster;
        }

        /// <summary>Префиксы имён элитных особей по виду. Общий — «Элитный ».</summary>
        private const string ElitePrefix = "Элитный ";

        /// <summary>
        /// Усилить монстра до элитки: HP и ATK ×2 (вдвое опаснее обычной
        /// особи — заметно, но убиваемо), глиф и цвет прежние (узнаваемость
        /// вида), золото ×3 считается в CombatSystem.AwardKill по флагу Elite.
        /// Вызывается ПОСЛЕ InitFromDef (Spawn), поверх масштабирования
        /// по глубине — множитель не зависит от этажа.
        /// </summary>
        public static void ApplyElite(Monster monster)
        {
            var def = monster.Def;
            monster.MaxHp = Math.Max(1, monster.MaxHp * 2);
            monster.Hp = monster.MaxHp;
            monster.BaseMaxHp = monster.MaxHp;
            monster.Atk = monster.Atk * 2;
            monster.BaseAtk = monster.Atk;
            monster.Elite = true;
            // Чемпион — всегда не-элитка (ролл был «если НЕ elite»): если
            // флаги успели выпасть до элитного усиления, затираем их.
            monster.Champion = 0;
            monster.PackCalled = false;
            monster.Name = EliteName(def.Key, def.Name);
        }

        // ── Чемпионы (#7): ролл модификаторов и ленивое усиление ──

        private static readonly SafeRandom Rng = new();

        /// <summary>Шанс обычного спавна стать чемпионом.</summary>
        public const double ChampionChance = 0.10;

        /// <summary>Сколько модификаторов максимум на одном чемпионе.</summary>
        public const int ChampionMaxMods = 3;

        /// <summary>
        /// Ролл чемпиона: с шансом 10% сущность получает 1..3 случайных
        /// модификатора из набора (щит 1 / вампир 2 / взрыв 4 / стая 8).
        /// Ставит только флаги — усиление статов и префикс имени применяются
        /// лениво (Entity.EnsureChampion), т.к. InitFromDef (Spawn) позже
        /// перезаписывает статы и имя по данным вида.
        /// </summary>
        public static void RollChampion(Entity entity)
        {
            if (entity.Champion != 0) return;           // уже чемпион
            if (Rng.NextDouble() >= ChampionChance) return;

            // 1..3 РАЗЛИЧНЫХ модификатора: частичное перемешивание набора.
            int[] pool = { Entity.ChampionShield, Entity.ChampionVampire,
                           Entity.ChampionBlast, Entity.ChampionPack };
            int count = Math.Min(ChampionMaxMods, Rng.Next(1, pool.Length + 1));
            for (int i = 0; i < count; i++)
            {
                int j = Rng.Next(i, pool.Length);
                (pool[i], pool[j]) = (pool[j], pool[i]);
                entity.Champion |= pool[i];
            }
        }

        /// <summary>Префиксы имён чемпионов по флагу (первый по старшинству бит).</summary>
        public static string ChampionPrefix(int flags) => flags switch
        {
            Entity.ChampionShield => "Щитоносец-",
            Entity.ChampionVampire => "Кровопийца-",
            Entity.ChampionBlast => "Бурный-",
            Entity.ChampionPack => "Вожак-",
            _ => "",
        };

        /// <summary>
        /// Усилить сущность до чемпиона: HP ×1.5 и префикс имени по первому
        /// флагу. Идемпотентно: маркер Entity.ChampionBoosted (едет в сейв
        /// вместе с флагами) исключает повторное усиление после загрузки —
        /// сохранённые статы уже умножены. XP ×2 и золото ×2 считаются в
        /// CombatSystem.AwardKill по флагу Champion (Rules не трогаем).
        /// </summary>
        public static void ApplyChampion(Entity entity)
        {
            if (entity.Champion == 0) return;
            if ((entity.Champion & Entity.ChampionBoosted) != 0) return;

            entity.MaxHp = Math.Max(1, entity.MaxHp * 3 / 2);
            entity.Hp = entity.MaxHp;
            entity.BaseMaxHp = entity.MaxHp;
            entity.Name = ChampionPrefix(entity.ChampionFlags) + entity.Name;
            entity.Champion |= Entity.ChampionBoosted;
        }

        /// <summary>Имя элитной особи: персональное для rat/turtle, общий префикс для остальных.</summary>
        public static string EliteName(string key, string baseName) => key switch
        {
            "rat" => "Вожак стаи",
            "turtle" => "Гигантская черепаха",
            _ => ElitePrefix + baseName,
        };
    }
}
