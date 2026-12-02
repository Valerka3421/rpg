using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.World;
using Aethelgard.Systems;
using Aethelgard.Data;
using Aethelgard.Net;
using Aethelgard.Audio;

namespace Aethelgard.Systems
{
    /// <summary>
    /// Дерево навыков: классовые узлы (за очки навыков) + ремесленные ветки
    /// (уровень растёт от опыта крафта). Порт python-final core/skills.py 1:1.
    ///
    /// Модель:
    /// - «Навыки класса» — ОДНО древо на ветку архетипа
    ///   (warrior/mage/rogue/artisan), общее для всех эволюций: воин,
    ///   оруженосец, рыцарь и паладин качают одинаковое древо воина.
    ///   12 узлов из _ARCHETYPE_TEMPLATES (уровни 1/3/5/7/9/11/13/15/17/19/21/25)
    ///   + 6 узлов статов (позиции 12..17, одинаковы у всех архетипов).
    ///   Узлы идут ровно как в py-шаблоне: без перестановок, фрагментов
    ///   класса и тир-масштабирования.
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
            public int Position;        // слот ветки 0..17 (для раскладки UI)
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

        // ── Ветки статов ──
        // 6 узлов, одинаковых для всех архетипов: позиции 12..17, ключи
        // «<архетип>:12»..«<архетип>:17». Ключи эффектов — ровно те, что
        // читает Player.Recalc: str/vit/agi/luk/int — характеристики,
        // df/hp — боевые прибавки (как у узлов архетипа).
        private static readonly
            (string Name, int Level, Dictionary<string, double> Effects)[]
            StatNodeTemplates =
            {
                ("Сила крови", 5, Eff(("str", 3))),
                ("Стойкость", 7, Eff(("vit", 3))),
                ("Ловкость рук", 9, Eff(("agi", 3))),
                ("Везение", 11, Eff(("luk", 3))),
                ("Ясность ума", 13, Eff(("int", 3))),
                ("Закалка тела", 15, Eff(("df", 2), ("hp", 12))),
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
            // Характеристики для узлов статов (читаются Player.Recalc)
            ["str"] = "сила", ["vit"] = "живучесть", ["agi"] = "ловкость",
            ["luk"] = "удача", ["int"] = "интеллект", ["df_stat"] = "стойкость",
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
            ["artisan"] = new()
            {
                Key="artisan", Name="Ремесло",
                Desc="Крафт предметов.",
                Level=1, Xp=0, XpNext=100,
                Nodes = new[]
                {
                    new CraftNode { Name="Исх. ковка", Level=1, Effects=Eff() },
                    new CraftNode { Name="Простые зелья", Level=3, Effects=Eff() },
                    new CraftNode { Name="Железо и кожа", Level=6, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Сталь", Level=10, Effects=Eff() },
                    new CraftNode { Name="Майстер-ремесло", Level=14, Effects=Eff(("craft_quality", 1)) },
                    new CraftNode { Name="Драконья техника", Level=22, Effects=Eff(("craft_quality", 1)) },
                },
                Recipes = new()
                {
                    { 1, new[]{"wooden_club", "stone_hatchet"} },
                    { 3, new[]{"potion_s", "mana_s"} },
                    { 6, new[]{"iron_sword", "hunting_bow"} },
                    { 10, new[]{"steel_sword", "battle_hammer"} },
                    { 14, new[]{"demon_blade", "golem_hammer"} },
                    { 22, new[]{"dragon_blade", "dragon_armor"} },
                },
            },
        };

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

        // ── Сборка древа архетипа (py class_tree для tier 1, без специализаций) ──

        private static readonly Dictionary<string, Node[]> ArchetypeTreeCache = new();
        private static readonly object ArchetypeTreeCacheLock = new();

        /// <summary>Базовый архетип ветки класса: подъём по Base-цепочке
        /// ClassData до tier 1 (warrior/mage/rogue/artisan); «default»
        /// и классы вне архетипов → воин. Публично — UI (иконки/заголовок)
        /// и миграция сейвов сводят классы-эволюции к архетипу.</summary>
        public static string ArchetypeOf(string classKey)
        {
            var def = ClassData.Get(classKey);
            if (def == null) return classKey;   // неизвестный ключ — как есть
            for (int guard = 0; def.Tier > 1 && guard < 4; guard++)
            {
                var parent = ClassData.Get(def.Base);
                if (parent == null) break;
                def = parent;
            }
            return ArchetypeTemplates.ContainsKey(def.Key) ? def.Key : "warrior";
        }

        /// <summary>Узлы древа архетипа: 12 узлов _ARCHETYPE_TEMPLATES
        /// + 6 узлов статов (позиции 0..17), ключи «<архетип>:<i>».
        /// Древо общее для всех эволюций ветки и кэшируется по архетипу:
        /// рыцарь и воин получают один и тот же массив узлов.</summary>
        public static Node[] ArchetypeTree(string classKey)
        {
            string arch = ArchetypeOf(classKey);
            lock (ArchetypeTreeCacheLock)
            {
                if (ArchetypeTreeCache.TryGetValue(arch, out var cached)) return cached;
                var nodes = BuildArchetypeTree(arch);
                ArchetypeTreeCache[arch] = nodes;
                return nodes;
            }
        }

        private static Node[] BuildArchetypeTree(string arch)
        {
            var template = ArchetypeTemplates.TryGetValue(arch, out var t)
                ? t : ArchetypeTemplates["warrior"];
            var nodes = new List<Node>(template.Length + StatNodeTemplates.Length);
            for (int i = 0; i < template.Length; i++)
            {
                var (name, level, effects) = template[i];
                nodes.Add(new Node
                {
                    Key = $"{arch}:{i}",
                    Name = name,
                    Desc = DescribeEffects(effects),
                    Level = level,
                    Position = i,
                    ClassKey = arch,
                    Effects = new Dictionary<string, double>(effects),
                });
            }
            // Ветки статов: позиции 12..17, одинаковы у всех архетипов.
            for (int s = 0; s < StatNodeTemplates.Length; s++)
            {
                var (name, level, effects) = StatNodeTemplates[s];
                int pos = template.Length + s;
                nodes.Add(new Node
                {
                    Key = $"{arch}:{pos}",
                    Name = name,
                    Desc = DescribeEffects(effects),
                    Level = level,
                    Position = pos,
                    ClassKey = arch,
                    Effects = new Dictionary<string, double>(effects),
                });
            }
            return nodes.ToArray();
        }

        /// <summary>
        /// Get skill nodes for a player's class branch — общее древо базового
        /// архетипа класса игрока (Base-цепочка ClassData), как py class_tree
        /// для tier 1. Воин и все его эволюции видят одно и то же дерево.
        /// </summary>
        public static Node[] GetNodes(Player player)
        {
            return ArchetypeTree(player.ClassKey);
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

        /// <summary>Снять узлы веток другого архетипа. Возвращает число
        /// возвращённых очков (порт py release_class_nodes). Древо общее для
        /// всей ветки: ключи узлов всегда «<базовый архетип>:<i>», поэтому
        /// повышение воин → оруженосец → рыцарь узлы НЕ снимает (архетип
        /// совпадает); рефанд остался для легаси-ключей чужих веток
        /// («m_0», «knight:5» до миграции) и смены ветки классов.</summary>
        public static int ReleaseClassNodes(Player player, string keepClassKey)
        {
            int refund = 0;
            var kept = new List<string>();
            string keepArch = ArchetypeOf(keepClassKey);
            foreach (var key in player.LearnedNodes)
            {
                string? nodeClass = NodeClassKey(key);
                if (nodeClass != null && ArchetypeOf(nodeClass) != keepArch)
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

        /// <summary>Класс-владелец узла по ключу, или null (порт _node_class_key).
        /// Ключ узла — «<класс>:<i>» (ныне всегда базовый архетип); ремесленные
        /// ветки тоже пишут «<ветка>:<i>», но это не классовые узлы. Прежний
        /// формат «w_0»/«knight:5» распознаётся для сейвов до перехода на ключи
        /// python-final.</summary>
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
        /// складываются. Эффекты узлов фиксированы (тир-масштаба больше нет).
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
        /// aggregate() (см. выше). CraftLearn/CraftNodes — надстройка для UI:
        /// «изучение» фиксирует узел в Player.CraftNodes (галка в интерфейсе),
        /// требование то же — уровень ветки; очки навыков не тратятся
        /// (py learn_node отклоняет узлы с node['tab'] — ремесленные).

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
