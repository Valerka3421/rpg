using System;
    using System.Collections.Generic;
    using System.Linq;

    namespace Aethelgard.Systems
    {

    using System;
    using System.Collections.Generic;
    using System.Globalization;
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
    /// Дерево навыков: классовые узлы (за очки навыков) + ремесленные ветки
    /// (уровень растёт от опыта крафта). Порт python-final core/skills.py 1:1.
    ///
    /// Модель:
    /// - «Навыки класса» — 12 узлов на архетип (warrior/mage/rogue/artisan),
    ///   открываются на уровнях 1/3/5/7/9/11/13/15/17/19/21/25.
    ///   Ветка привязана к конкретному классу: у специализаций (tier 2-3)
    ///   узлы пересобираются — порядок средних узлов перемешивается
    ///   детерминированно (ClassOrder), в узлы 3 и 6 подмешиваются 40%/60%
    ///   классовых эффектов, узел 6 усиливается профилем статов класса,
    ///   первый и последний узлы называются «Путь: …» / «Венец: …»,
    ///   остальные — из пулов имён по основному эффекту (EffectNamePools).
    ///   Эффекты масштабируются фактором тира TierScale: ×1.0 / ×1.4 / ×1.8.
    /// - «Кузнечное дело», «Алхимия», «Магическая инженерия» — общие ветки:
    ///   уровень 1..25 открывает рецепты (Recipes) и даёт craft_quality.
    ///
    /// Эффекты узлов не мутируют статы: они складываются в Aggregate и
    /// читаются Player.Recalc/Effects() и боевыми правилами, как в py.
    /// </summary>
    public static class SkillTree
    {
        public class Node
        {
            public string Key;
            public string Name;
            public string Desc;
            public int Level;           // required player level
            public Dictionary<string, double> Effects;  // stat → bonus (доли для процентов)
            public int Position;        // слот ветки 0..11 (для раскладки UI)
            public string? Perk;        // special perk flag
            public string ClassKey = "";  // класс, которому принадлежит узел (py node['class_key'])
        }

        public class CraftNode
        {
            public string Name;
            public int Level;           // уровень ветки, открывающий узел
            public Dictionary<string, double> Effects;
        }

        public class CraftBranch
        {
            public string Key;
            public string Name;
            public string Desc;
            public int Level;           // current level (1-25)
            public int Xp;              // current XP
            public int XpNext;          // XP needed for next level
            public Dictionary<int, string[]> Recipes; // level → unlocked recipe keys
            public CraftNode[] Nodes = Array.Empty<CraftNode>(); // узлы ветки (py CRAFT_TREES)
        }

        // ── Шаблоны классовых веток по архетипу — python-final _ARCHETYPE_TEMPLATES ──
        // (название, требуемый уровень, эффекты). 12 узлов на архетип:
        // 25 уровней = 25 очков, уровни 1/3/5/7/9/11/13/15/17/19/21/25.
        private static readonly
            Dictionary<string, (string Name, int Level, Dictionary<string, double> Effects)[]>
            ArchetypeTemplates = new()
        {
            ["warrior"] = new (string Name, int Level, Dictionary<string, double> Effects)[]
            {
                ("Стойка воина", 1, Eff(("atk", 1))),
                ("Боевой навык", 3, Eff(("crit", 0.02))),
                ("Закалка", 5, Eff(("hp", 6))),
                ("Крепкий хват", 7, Eff(("df", 1))),
                ("Тяжёлый шаг", 9, Eff(("df", 1))),
                ("Боевой транс", 11, Eff(("attack_speed", 0.10))),
                ("Точный удар", 13, Eff(("crit", 0.03))),
                ("Отпор", 15, Eff(("thorns", 1))),
                ("Натиск", 17, Eff(("atk", 2))),
                ("Железная кожа", 19, Eff(("df", 2))),
                ("Жажда боя", 21, Eff(("lifesteal", 0.03))),
                ("Несокрушимость", 25, Eff(("atk", 2), ("hp", 10), ("df", 2))),
            },
            ["mage"] = new (string Name, int Level, Dictionary<string, double> Effects)[]
            {
                ("Медитация", 1, Eff(("mana", 10))),
                ("Лёгкая поступь", 3, Eff(("move_speed", 0.05))),
                ("Поток силы", 5, Eff(("atk", 1))),
                ("Резонанс маны", 7, Eff(("mana", 5))),
                ("Мантия тени", 9, Eff(("dodge", 0.03))),
                ("Эфирный щит", 11, Eff(("df", 1))),
                ("Печать крита", 13, Eff(("crit", 0.04))),
                ("Разряд", 15, Eff(("atk", 1), ("crit", 0.02))),
                ("Глубокий колодец", 17, Eff(("mana", 15))),
                ("Цепная молния", 19, Eff(("atk", 2))),
                ("Источник", 21, Eff(("mana", 20))),
                ("Архимаг", 25, Eff(("atk", 3), ("crit", 0.03), ("mana", 10))),
            },
            ["rogue"] = new (string Name, int Level, Dictionary<string, double> Effects)[]
            {
                ("Ловкость", 1, Eff(("dodge", 0.03))),
                ("Тихий шаг", 3, Eff(("move_speed", 0.08))),
                ("Сноровка", 5, Eff(("atk", 1))),
                ("Лёгкая мишень", 7, Eff(("dodge", 0.02))),
                ("Хладнокровие", 9, Eff(("crit", 0.04))),
                ("Скользящий хват", 11, Eff(("attack_speed", 0.08))),
                ("Тень", 13, Eff(("dodge", 0.04))),
                ("Слабое место", 15, Eff(("crit", 0.03))),
                ("Коварство", 17, Eff(("atk", 2))),
                ("Неуловимость", 19, Eff(("dodge", 0.05))),
                ("Мародёр", 21, Eff(("gold_pct", 0.15))),
                ("Ловчий", 25, Eff(("atk", 2), ("crit", 0.04), ("dodge", 0.03))),
            },
            ["artisan"] = new (string Name, int Level, Dictionary<string, double> Effects)[]
            {
                ("Ученик", 1, Eff(("craft_xp", 0.10))),
                ("Сборщик", 3, Eff(("gold_pct", 0.05))),
                ("Выносливость", 5, Eff(("hp", 5))),
                ("Ремесленный глаз", 7, Eff(("craft_xp", 0.05))),
                ("Верный глаз", 9, Eff(("craft_quality", 1))),
                ("Смекалка", 11, Eff(("atk", 1))),
                ("Тщательность", 13, Eff(("craft_quality", 1))),
                ("Решимость", 15, Eff(("atk", 1), ("df", 1))),
                ("Мастерская", 17, Eff(("craft_xp", 0.20))),
                ("Подмастерье", 19, Eff(("craft_xp", 0.10), ("hp", 5))),
                ("Изобретательность", 21, Eff(("extra_stats", 1))),
                ("Дело жизни", 25, Eff(("craft_quality", 1), ("craft_xp", 0.30), ("hp", 10))),
            },
        };

        // Масштаб эффектов по тиру класса (py _TIER_SCALE):
        // T1 ×1.0, T2 ×1.4, T3 ×1.8 — ветка специализации сильнее базовой.
        private static readonly Dictionary<int, double> TierScale = new()
        {
            [1] = 1.0, [2] = 1.4, [3] = 1.8,
        };

        // Названия узлов по основному эффекту (py _EFFECT_NAME_POOLS):
        // специализации получают другие наборы имён, чтобы ветка не выглядела
        // копией базовой. Пулы на 4-8 имён — хватает на 12+ узлов.
        private static readonly Dictionary<string, string[]> EffectNamePools = new()
        {
            ["atk"] = new[] { "Точный удар", "Натиск", "Сокрушение", "Казнь", "Размах",
                "Пробой", "Рассечение", "Мощь", "Сила" },
            ["hp"] = new[] { "Закалка", "Стойкость", "Живучесть", "Второе дыхание",
                "Толстокожесть", "Выносливость", "Крепкое здоровье", "Гигант" },
            ["df"] = new[] { "Тяжёлый шаг", "Щит", "Бастион", "Крепость", "Отпор", "Защита",
                "Стена", "Железная кожа" },
            ["crit"] = new[] { "Печать крита", "Хладнокровие", "Смертельный глаз", "Остриё",
                "Меткий глаз", "Слабое место", "Снайпер", "Точный расчёт" },
            ["dodge"] = new[] { "Ловкость", "Тень", "Скольжение", "Уворот", "Неуловимость",
                "Воздушный шаг", "Призрак", "Танец ветра" },
            ["mana"] = new[] { "Медитация", "Поток силы", "Источник", "Резонанс", "Средоточие",
                "Печать силы", "Глубокий колодец", "Эфир" },
            ["lifesteal"] = new[] { "Жажда боя", "Кровопийца", "Вампиризм", "Пир смерти",
                "Кровавый обряд" },
            ["gold_pct"] = new[] { "Мародёр", "Делец", "Добытчик", "Золотая жила",
                "Скупой рыцарь" },
            ["xp_pct"] = new[] { "Искатель", "Бывалый", "Следопыт", "Мудрец" },
            ["craft_xp"] = new[] { "Ученик", "Мастерская", "Дело жизни", "Ремесленный глаз",
                "Подмастерье", "Эксперт" },
            ["craft_quality"] = new[] { "Верный глаз", "Изобретательность", "Ювелирная работа",
                "Тщательность", "Шедевр" },
            ["attack_speed"] = new[] { "Быстрый взмах", "Скорость", "Вихрь", "Стремительность",
                "Боевой транс" },
            ["move_speed"] = new[] { "Лёгкий шаг", "Проворство", "Стремительный", "Ветер в ногах" },
            ["quest_gold"] = new[] { "Награда", "Заказчик", "Щедрость" },
            ["quest_xp"] = new[] { "Опыт заданий", "Исполнитель", "Знаток" },
            ["smithing_xp"] = new[] { "Кузнец", "Наковальня", "Молотобоец" },
            ["alchemy_xp"] = new[] { "Алхимик", "Котёл", "Зельевар" },
            ["engineering_xp"] = new[] { "Инженер", "Руны", "Магомеханик" },
            ["thorns"] = new[] { "Шипы", "Колючий доспех", "Еж", "Отражение" },
            ["regen"] = new[] { "Регенерация", "Восстановление", "Живительная сила" },
            ["summon"] = new[] { "Спутник", "Призыв", "Фамильяр" },
            ["extra_stats"] = new[] { "Изобретательность", "Эрудиция", "Талант" },
            ["plain_weapons"] = new[] { "Любое оружие", "Универсал" },
            ["slow_hit"] = new[] { "Замедление удара", "Ледяной касание" },
            ["frenzy"] = new[] { "Исступление", "Берсерк", "Ярость" },
            ["rage"] = new[] { "Ярость", "Гнев", "Кровожадность" },
            ["fov"] = new[] { "Орлиный глаз", "Дальнозоркость", "Обзор" },
        };

        // Названия эффектов для описаний узлов (py EFFECT_NAMES).
        private static readonly Dictionary<string, string> EffectNames = new()
        {
            ["atk"] = "ATK", ["df"] = "DEF", ["hp"] = "HP", ["crit"] = "крит",
            ["dodge"] = "уклонение", ["lifesteal"] = "вампиризм", ["gold_pct"] = "золото",
            ["xp_pct"] = "опыт", ["quest_gold"] = "золото за задания",
            ["quest_xp"] = "опыт за задания", ["attack_speed"] = "скорость атаки",
            ["move_speed"] = "скорость хода", ["mana"] = "мана", ["fov"] = "обзор",
            ["craft_quality"] = "качество крафта", ["craft_xp"] = "опыт создания",
            ["smithing_xp"] = "опыт ковки", ["alchemy_xp"] = "опыт алхимии",
            ["engineering_xp"] = "опыт инженерии", ["extra_stats"] = "доп. характеристики",
            ["rage"] = "ярость", ["frenzy"] = "исступление", ["summon"] = "спутник",
            ["plain_weapons"] = "любое оружие", ["slow_hit"] = "замедление удара",
        };

        // Процентные эффекты — дробные значения (py PERCENT_EFFECTS).
        // По этому множеству различаем int/float при масштабировании и
        // в описаниях, как py делает через isinstance(value, float).
        private static readonly HashSet<string> PercentEffects = new()
        {
            "crit", "dodge", "lifesteal", "gold_pct", "xp_pct", "quest_gold",
            "quest_xp", "attack_speed", "move_speed", "craft_xp", "smithing_xp",
            "alchemy_xp", "engineering_xp", "rage", "frenzy", "slow_hit",
        };

        // Эффекты, которые не складываются, а берутся максимумом (py aggregate).
        private static readonly HashSet<string> MaxMergeEffects = new()
        {
            "summon", "plain_weapons", "extra_stats",
        };

        /// <summary>Словарь эффектов из пар в порядке объявления (py-литерал).</summary>
        private static Dictionary<string, double> Eff(params (string Key, double Val)[] pairs)
        {
            var dict = new Dictionary<string, double>();
            foreach (var (key, val) in pairs) dict[key] = val;
            return dict;
        }

        // ── Ремесленные ветки ──
        // Recipes — только реально существующие крафт-предметы (SkillReq ≈ уровень ветки);
        // Nodes — узлы ветки из python-final CRAFT_TREES (имя, уровень, эффекты).
        public static readonly Dictionary<string, CraftBranch> CraftBranches = new()
        {
            ["blacksmith"] = new()
            {
                Key="blacksmith", Name="Кузнечное дело",
                Desc="Оружие, броня, шлемы и поножи. С уровнем открываются рецепты.",
                Level=1, Xp=0, XpNext=100,
                Nodes = new[]
                {
                    new CraftNode { Name="Основы ковки", Level=1, Effects=Eff() },
                    new CraftNode { Name="Работа с костью", Level=3, Effects=Eff() },
                    new CraftNode { Name="Железо и кожа", Level=6, Effects=Eff() },
                    new CraftNode { Name="Кольчуга", Level=10, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Сталь", Level=14, Effects=Eff() },
                    new CraftNode { Name="Латы", Level=18, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Драконьи сплавы", Level=22, Effects=Eff() },
                    new CraftNode { Name="Легендарная ковка", Level=25, Effects=Eff(("craft_quality", 1)) },
                },
                // Только реально существующие крафт-предметы (SkillReq ≈ уровень ветки)
                Recipes = new()
                {
                    { 1, new[]{"wooden_club", "stone_hatchet", "mage_robe", "leather_cap"} },
                    { 3, new[]{"bone_sword", "wooden_shield"} },
                    { 6, new[]{"iron_sword", "hunting_bow", "mage_hood", "wolf_hood"} },
                    { 8, new[]{"leather_armor", "iron_helm"} },
                    { 12, new[]{"steel_sword", "battle_hammer"} },
                    { 18, new[]{"demon_blade"} },
                    { 22, new[]{"golem_hammer", "lich_robe"} },
                    { 25, new[]{"dragon_blade", "dragon_armor"} },
                },
            },
            ["alchemy"] = new()
            {
                Key="alchemy", Name="Алхимия",
                Desc="Зелья лечения, маны, баффы и яды.",
                Level=1, Xp=0, XpNext=80,
                Nodes = new[]
                {
                    new CraftNode { Name="Простые отвары", Level=1, Effects=Eff() },
                    new CraftNode { Name="Настой маны", Level=4, Effects=Eff() },
                    new CraftNode { Name="Концентрация", Level=8, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Яды", Level=10, Effects=Eff() },
                    new CraftNode { Name="Зелья силы и ловкости", Level=14, Effects=Eff() },
                    new CraftNode { Name="Каменная кожа", Level=16, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Скорость и проворность", Level=20, Effects=Eff() },
                    new CraftNode { Name="Эликсиры", Level=25, Effects=Eff(("craft_quality", 1)) },
                },
                Recipes = new()
                {
                    { 1, new[]{"potion_s", "mana_s"} },
                    { 3, new[]{"potion_m"} },
                    { 5, new[]{"mana_m"} },
                    { 6, new[]{"potion_l"} },
                    { 12, new[]{"potion_strength"} },
                    { 14, new[]{"potion_agility"} },
                    { 16, new[]{"potion_stone_skin"} },
                    { 18, new[]{"potion_speed"} },
                    { 20, new[]{"potion_dexterity"} },
                    { 25, new[]{"elixir_life"} },
                },
            },
            ["magic_engineering"] = new()
            {
                Key="magic_engineering", Name="Магическая инженерия",
                Desc="Свитки и руны. Уровень открывает новые формулы.",
                Level=1, Xp=0, XpNext=120,
                Nodes = new[]
                {
                    new CraftNode { Name="Первые руны", Level=1, Effects=Eff() },
                    new CraftNode { Name="Руна пламени", Level=2, Effects=Eff() },
                    new CraftNode { Name="Свиток огня", Level=6, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Заморозка", Level=8, Effects=Eff() },
                    new CraftNode { Name="Руна защиты", Level=10, Effects=Eff() },
                    new CraftNode { Name="Молния", Level=14, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Инферно", Level=20, Effects=Eff() },
                    new CraftNode { Name="Руна стража", Level=22, Effects=Eff(("craft_quality", 1)) },
                },
                Recipes = new()
                {
                    { 1, new[]{"scroll_heal", "rune_heal"} },
                    { 5, new[]{"scroll_fireball", "rune_fire"} },
                    { 8, new[]{"scroll_freeze", "rune_frost"} },
                    { 12, new[]{"scroll_lightning", "rune_ward"} },
                    { 18, new[]{"scroll_inferno", "rune_flame"} },
                    { 22, new[]{"rune_guardian", "orb_arcane"} },
                },
            },
        };

        // ── Детерминированные «перемешивания» (py _stable_offset/_class_order) ──

        /// <summary>Детерминированный сдвиг по имени класса (не зависит от hash seed).</summary>
        private static int StableOffset(string key)
        {
            int sum = 0;
            foreach (char ch in key) sum += ch;
            return sum % 97;
        }

        /// <summary>Детерминированная перестановка средних узлов ветки для класса
        /// (порт py _class_order: LCG 1103515245/12345 с маской 0x7fffffff).</summary>
        private static int[] ClassOrder(string classKey, int count)
        {
            var order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            long seed = StableOffset(classKey) + 17;
            for (int i = count - 1; i > 0; i--)
            {
                seed = (seed * 1103515245L + 12345L) & 0x7fffffff;
                int j = (int)(seed % (i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        /// <summary>Имя узла из пула по первому эффекту с пулом (py _pool_name).</summary>
        private static string PoolName(Dictionary<string, double> effects, int offset,
            string fallback, HashSet<string> used)
        {
            foreach (var key in effects.Keys)
            {
                if (!EffectNamePools.TryGetValue(key, out var pool)) continue;
                for (int step = 0; step < pool.Length; step++)
                {
                    string candidate = pool[(offset + step) % pool.Length];
                    if (!used.Contains(candidate)) return candidate;
                }
                return pool[offset % pool.Length];
            }
            return fallback;
        }

        // ── Профиль класса (py _class_profile/_profile_effects) ──

        /// <summary>Характеристики и эффекты класса с учётом базового архетипа.</summary>
        private static (Dictionary<string, int> Stats, Dictionary<string, double> Effects)
            ClassProfile(string classKey)
        {
            var cls = ClassData.Data(classKey);
            var baseCls = ClassData.Data(cls.Base);
            var stats = new Dictionary<string, int>(baseCls.Stats ?? new Dictionary<string, int>());
            foreach (var (key, value) in cls.Bonus)
                stats[key] = stats.GetValueOrDefault(key) + value;
            if (cls.Stats != null)
                foreach (var (key, value) in cls.Stats)
                    stats[key] = value;
            return (stats, new Dictionary<string, double>(cls.Effects));
        }

        /// <summary>Прибавки к узлу-венцу по «сильным» характеристикам класса.</summary>
        private static Dictionary<string, double> ProfileEffects(Dictionary<string, int> stats)
        {
            var outEffects = new Dictionary<string, double>();
            if (stats.GetValueOrDefault("str", 5) >= 6) outEffects["atk"] = 1;
            if (stats.GetValueOrDefault("df_stat", 5) >= 6) outEffects["df"] = 1;
            if (stats.GetValueOrDefault("vit", 5) >= 6) outEffects["hp"] = 4;
            if (stats.GetValueOrDefault("agi", 5) >= 6) outEffects["dodge"] = 0.02;
            if (stats.GetValueOrDefault("luk", 5) >= 6) outEffects["crit"] = 0.02;
            if (stats.GetValueOrDefault("int", 5) >= 6) outEffects["mana"] = 4;
            return outEffects;
        }

        // ── Масштабирование и «доли» эффектов (py _scale/_scale_effects/_fragment) ──

        /// <summary>py _scale: float → round(v·f, 2), int → int(round(v·f)).
        /// Тип значения различаем по принадлежности ключа к процентным.</summary>
        private static double Scale(string key, double value, double factor) =>
            PercentEffects.Contains(key)
                ? Math.Round(value * factor, 2)
                : (int)Math.Round(value * factor);

        /// <summary>Масштабирует эффекты узла фактором тира; keep-эффекты не трогает.</summary>
        private static Dictionary<string, double> ScaleEffects(
            Dictionary<string, double> effects, double factor)
        {
            var scaled = new Dictionary<string, double>();
            foreach (var (key, value) in effects)
                scaled[key] = MaxMergeEffects.Contains(key) ? value : Scale(key, value, factor);
            return scaled;
        }

        /// <summary>Часть эффектов класса для конкретного узла (py _fragment):
        /// share 0.4 → средний узел, 0.6 → венец ветки.</summary>
        private static Dictionary<string, double> Fragment(
            Dictionary<string, double> effects, double share)
        {
            var outEffects = new Dictionary<string, double>();
            foreach (var (key, value) in effects)
            {
                double piece;
                if (MaxMergeEffects.Contains(key))
                    piece = share >= 0.5 ? value : 0;
                else if (PercentEffects.Contains(key))
                    piece = Math.Round(value * share, 2);
                else
                    piece = (int)Math.Round(value * share);
                if (piece != 0) outEffects[key] = piece;
            }
            return outEffects;
        }

        /// <summary>«ATK +2, крит +3%» для подсказок UI (py describe_effects).</summary>
        public static string DescribeEffects(Dictionary<string, double> effects)
        {
            var parts = new List<string>();
            foreach (var (key, value) in effects)
            {
                if (key is "summon" or "plain_weapons")
                {
                    if (value != 0)
                        parts.Add(EffectNames.GetValueOrDefault(key, key));
                    continue;
                }
                if (key == "extra_stats")
                {
                    parts.Add($"доп. характеристики +{Num(value)}");
                    continue;
                }
                string name = EffectNames.GetValueOrDefault(key, key);
                parts.Add(PercentEffects.Contains(key)
                    ? $"{name} +{(long)Math.Round(value * 100)}%"
                    : $"{name} +{Num(value)}");
            }
            return string.Join(", ", parts);
        }

        /// <summary>Число без хвостовых нулей (py печатает int как «2», float как «0.03»).</summary>
        private static string Num(double value) =>
            value == Math.Floor(value)
                ? ((long)value).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);

        // ── Сборка ветки класса (py class_tree) ──

        private static readonly Dictionary<string, Node[]> ClassTreeCache = new();
        private static readonly object ClassTreeCacheLock = new();

        /// <summary>Узлы ветки класса: [{key, name, level, effects}].
        /// Ветка привязана к конкретному классу: у специализаций меняются и
        /// названия узлов, и эффекты, поэтому после смены класса дерево другое.</summary>
        public static Node[] ClassTree(string classKey)
        {
            lock (ClassTreeCacheLock)
            {
                if (ClassTreeCache.TryGetValue(classKey, out var cached)) return cached;
                var nodes = BuildClassTree(classKey);
                ClassTreeCache[classKey] = nodes;
                return nodes;
            }
        }

        private static Node[] BuildClassTree(string classKey)
        {
            var cls = ClassData.Data(classKey);
            // Шаблон по базовому архетипу; «default» (и неизвестные) → воинский.
            if (!ArchetypeTemplates.TryGetValue(cls.Base, out var template))
                template = ArchetypeTemplates["warrior"];
            int tier = Math.Max(1, cls.Tier);
            double factor = TierScale.GetValueOrDefault(tier, 1.0);
            var (stats, classEffects) = ClassProfile(classKey);
            var profile = ProfileEffects(stats);
            int offset = StableOffset(classKey);

            // Ссылки на эффекты шаблона; при tier ≥ 2 средние узлы (1..len-2)
            // перемешиваются: ветка отличается не только названием, но и набором.
            var templateEffects = new Dictionary<string, double>[template.Length];
            for (int i = 0; i < template.Length; i++)
                templateEffects[i] = template[i].Effects;
            if (tier >= 2 && template.Length > 3)
            {
                int middleCount = template.Length - 2;
                int[] order = ClassOrder(classKey, middleCount);
                var shuffled = new Dictionary<string, double>[middleCount];
                for (int k = 0; k < middleCount; k++)
                    shuffled[k] = templateEffects[1 + order[k]];
                for (int slot = 0; slot < middleCount; slot++)
                    templateEffects[1 + slot] = shuffled[slot];
            }

            var nodes = new List<Node>(template.Length);
            var usedNames = new HashSet<string>();
            for (int i = 0; i < template.Length; i++)
            {
                var (name, level, _) = template[i];
                var nodeEffects = new Dictionary<string, double>(templateEffects[i]);
                if (tier >= 2)
                {
                    // 40% классовых эффектов — узел 3, 60% + профиль статов — венец.
                    double share = i == 3 ? 0.4 : (i == 6 ? 0.6 : 0.0);
                    if (share > 0)
                    {
                        foreach (var (key, value) in Fragment(classEffects, share))
                            nodeEffects[key] = nodeEffects.GetValueOrDefault(key) + value;
                    }
                    if (i == 6)
                    {
                        foreach (var (key, value) in profile)
                            nodeEffects[key] = nodeEffects.GetValueOrDefault(key) + value;
                    }
                }
                string nodeName;
                if (tier < 2)
                    nodeName = name;
                else if (i == 0)
                    nodeName = $"Путь: {cls.Name}";
                else if (i == template.Length - 1)
                    nodeName = $"Венец: {cls.Name}";
                else
                    nodeName = PoolName(nodeEffects, offset + i, name, usedNames);
                usedNames.Add(nodeName);
                var scaledEffects = ScaleEffects(nodeEffects, factor);
                nodes.Add(new Node
                {
                    Key = $"{classKey}:{i}",
                    Name = nodeName,
                    Desc = DescribeEffects(scaledEffects),
                    Level = level,
                    Position = i,
                    ClassKey = classKey,
                    Effects = scaledEffects,
                });
            }
            return nodes.ToArray();
        }

        /// <summary>
        /// Get skill nodes for a player's class branch — дерево строится под
        /// конкретный класс (tier-масштаб + специализация), как py class_tree.
        /// </summary>
        public static Node[] GetNodes(Player player)
        {
            return ClassTree(player.ClassKey);
        }

        /// <summary>
        /// Check if a player has learned a specific skill node.
        /// </summary>
        public static bool HasNode(Player player, string nodeKey)
        {
            return player.LearnedNodes.Contains(nodeKey);
        }

        /// <summary>
        /// Try to learn a skill node. Returns true if successful.
        /// Порт py learn_node: 1 очко за узел, проверка уровня и очков;
        /// числовые эффекты применяются через Aggregate/Recalc, а не напрямую.
        /// </summary>
        public static bool LearnNode(Player player, string nodeKey)
        {
            var nodes = GetNodes(player);
            var node = nodes.FirstOrDefault(n => n.Key == nodeKey);
            if (node == null) return false;              // py: 'unknown'
            if (HasNode(player, nodeKey)) return false;  // py: 'learned'
            if (player.Level < node.Level) return false; // py: 'level'
            if (player.SkillPoints < 1) return false;    // py: 'points'

            player.SkillPoints--;
            player.LearnedNodes.Add(nodeKey);

            // Перк — единственное, что применяется как флаг. В данных
            // python-final перков нет (даже «Отпор» — числовой thorns),
            // поле оставлено для совместимости с прежними наборами узлов.
            if (node.Perk != null)
            {
                ApplyPerk(player, node.Perk);
            }

            player.Recalc();
            return true;
        }

        private static void ApplyPerk(Player player, string perk)
        {
            switch (perk)
            {
                case "double_strike": player.DoubleStrike = true; break;
                case "regen": player.Regen = true; break;
                case "vampire": player.Vampire = true; break;
                case "thorns": player.Thorns = true; break;
                case "greedy": player.Greedy = true; break;
            }
        }

        /// <summary>Снять узлы прежних классовых веток. Возвращает число
        /// возвращённых очков (порт py release_class_nodes): ветка привязана
        /// к классу, после повышения старые узлы бесполезны — очки возвращаются.</summary>
        public static int ReleaseClassNodes(Player player, string keepClassKey)
        {
            int refund = 0;
            var kept = new List<string>();
            foreach (var key in player.LearnedNodes)
            {
                string? nodeClass = NodeClassKey(key);
                if (nodeClass != null && nodeClass != keepClassKey)
                    refund++;
                else
                    kept.Add(key);
            }
            if (refund > 0)
            {
                player.LearnedNodes.Clear();
                foreach (var k in kept) player.LearnedNodes.Add(k);
            }
            return refund;
        }

        /// <summary>Класс, которому принадлежит узел, или null (порт _node_class_key).
        /// Ключ узла — «<класс>:<i>»; ремесленные ветки тоже пишут «<ветка>:<i>»,
        /// но это не классовые узлы. Прежний формат «w_0»/«m_3» распознаётся
        /// для сейвов до перехода на ключи python-final.</summary>
        private static string? NodeClassKey(string key)
        {
            int colon = key.IndexOf(':');
            if (colon > 0)
            {
                string prefix = key[..colon];
                if (CraftBranches.ContainsKey(prefix)) return null;
                return prefix;
            }
            if (key.Length >= 2 && key[1] == '_' && "wmrad".Contains(key[0]))
                return key[0] switch
                {
                    'w' => "warrior", 'm' => "mage", 'r' => "rogue",
                    'a' => "artisan", _ => "default",
                };
            return null;
        }

        /// <summary>
        /// Сумма всех пассивных бонусов изученных узлов (py aggregate).
        /// summon/plain_weapons/extra_stats берутся максимумом, остальные
        /// складываются. Эффекты узлов уже масштабированы тиром при сборке.
        /// Уровень ремесленных веток тоже даёт качество крафта.
        /// </summary>
        public static Dictionary<string, double> Aggregate(Player player)
        {
            var totals = new Dictionary<string, double>();
            foreach (var node in GetNodes(player))
            {
                if (!player.LearnedNodes.Contains(node.Key)) continue;
                if (node.Effects == null) continue;
                foreach (var (key, value) in node.Effects)
                    totals[key] = MaxMergeEffects.Contains(key)
                        ? Math.Max(totals.GetValueOrDefault(key), value)
                        : totals.GetValueOrDefault(key) + value;
            }
            // Качество крафта от уровня ремесленных веток (py aggregate):
            foreach (var branch in CraftBranches.Values)
            {
                int level = player.CraftLevels.GetValueOrDefault(branch.Key, 1);
                foreach (var craftNode in branch.Nodes)
                {
                    if (craftNode.Level > level) continue;
                    foreach (var (key, value) in craftNode.Effects)
                        if (key == "craft_quality")
                            totals[key] = totals.GetValueOrDefault(key) + value;
                }
            }
            return totals;
        }

        /// <summary>
        /// Get all recipes available to the player across all craft branches.
        /// </summary>
        public static List<(string Branch, string Recipe)> GetAvailableRecipes(Player player)
        {
            var recipes = new List<(string, string)>();
            foreach (var (key, branch) in CraftBranches)
            {
                foreach (var (level, recipeList) in branch.Recipes)
                {
                    if (player.CraftLevels.GetValueOrDefault(key, 1) >= level)
                    {
                        foreach (var r in recipeList)
                            recipes.Add((key, r));
                    }
                }
            }
            return recipes;
        }

        /// <summary>
        /// Add crafting XP to a branch and level up if enough.
        /// Кривая — RecipeData.SkillXpToNext (26·lvl^1.28), как в py
        /// skills.gain_craft_xp; живой путь начисления — Rules.AddCraftXp.
        /// </summary>
        public static void AddCraftXp(Player player, string branchKey, int xp)
        {
            if (!CraftBranches.ContainsKey(branchKey)) return;
            int currentLevel = player.CraftLevels.GetValueOrDefault(branchKey, 1);
            int currentXp = player.CraftXp.GetValueOrDefault(branchKey, 0);
            currentXp += xp;

            while (currentLevel < Config.SkillCap)
            {
                int need = RecipeData.SkillXpToNext(currentLevel);
                if (currentXp >= need)
                {
                    currentXp -= need;
                    currentLevel++;
                }
                else break;
            }

            player.CraftLevels[branchKey] = currentLevel;
            player.CraftXp[branchKey] = currentXp;
        }

        // ── Узлы ремесленных веток (python-final CRAFT_TREES) ──
        // В py узлы веток не покупаются: они открываются сами, когда уровень
        // ветки достигает node['level'], и их craft_quality суммируется в
        // aggregate() (см. выше). CraftLearn/CraftNodes — надстройка для UI:
        // «изучение» фиксирует узел в Player.CraftNodes (галка в интерфейсе),
        // требование то же — уровень ветки; очки навыков не тратятся
        // (py learn_node отклоняет узлы с node['tab'] — ремесленные).

        /// <summary>Ключ узла ветки «<ветка>:<индекс>» (py f'{tab}:{i}').</summary>
        public static string CraftNodeKey(string branchKey, int nodeIdx) =>
            $"{branchKey}:{nodeIdx}";

        /// <summary>Узлы ветки с состоянием для UI: Unlocked — уровень ветки
        /// достиг требуемого, Learned — узел отмечен в Player.CraftNodes
        /// (py _skills.py: state = 'learned' if unlocked else 'level').</summary>
        public static List<(CraftNode Node, string Key, bool Unlocked, bool Learned)>
            CraftTreeFor(Player player, string branchKey)
        {
            var result = new List<(CraftNode, string, bool, bool)>();
            var branch = CraftBranches.GetValueOrDefault(branchKey);
            if (branch == null) return result;
            int level = player.CraftLevels.GetValueOrDefault(branchKey, 1);
            for (int i = 0; i < branch.Nodes.Length; i++)
            {
                var node = branch.Nodes[i];
                string key = CraftNodeKey(branchKey, i);
                result.Add((node, key, level >= node.Level,
                    player.CraftNodes.Contains(key)));
            }
            return result;
        }

        /// <summary>Изучить узел ветки. Требование — уровень ветки ≥ уровня
        /// узла (py: узлы открываются уровнем ветки, очки не тратятся).
        /// Возвращает (успех, сообщение для UI); сообщения повторяют
        /// py skills_controller.activate/learn_node.</summary>
        public static (bool Ok, string Message) CraftLearn(
            Player player, string branchKey, int nodeIdx)
        {
            var branch = CraftBranches.GetValueOrDefault(branchKey);
            if (branch == null || nodeIdx < 0 || nodeIdx >= branch.Nodes.Length)
                return (false, "Неизвестный узел.");                 // py: 'unknown'
            var node = branch.Nodes[nodeIdx];
            string key = CraftNodeKey(branchKey, nodeIdx);
            if (player.CraftNodes.Contains(key))
                return (false, $"«{node.Name}» уже изучен.");        // py: 'learned'
            int level = player.CraftLevels.GetValueOrDefault(branchKey, 1);
            if (level < node.Level)
                return (false, $"Нужен уровень ветки «{branch.Name}» {node.Level} " +
                    $"(сейчас {level}).");                           // py: 'level'
            player.CraftNodes.Add(key);
            return (true, $"Изучено: {node.Name}!");
        }

        /// <summary>Бонус качества крафта от веток (py craft_quality_bonus =
        /// int(aggregate()['craft_quality'])): сумма craft_quality узлов,
        /// открытых уровнем ветки. Тот же итог читается из
        /// player.Effect("craft_quality") — метод для UI и проверок.</summary>
        public static int CraftQualityBonus(Player player)
        {
            int bonus = 0;
            foreach (var branch in CraftBranches.Values)
            {
                int level = player.CraftLevels.GetValueOrDefault(branch.Key, 1);
                foreach (var node in branch.Nodes)
                {
                    if (node.Level > level) continue;
                    if (node.Effects.TryGetValue("craft_quality", out var q))
                        bonus += (int)q;
                }
            }
            return bonus;
        }
    }
}
