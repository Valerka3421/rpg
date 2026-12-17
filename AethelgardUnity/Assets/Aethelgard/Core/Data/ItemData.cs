using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using System.Linq;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.World;
using Aethelgard.Systems;
using Aethelgard.Data;
using Aethelgard.Net;

namespace Aethelgard.Data
{

    /// <summary>
    /// Item definitions and helpers — full parity with Python core/data/items.py.
    /// Данные перенесены из data/items.json в ItemDefs.cs (пул расширяется вручную).
    /// </summary>
    public static partial class ItemData
    {
        public static readonly Dictionary<string, Def> All = ItemDefs.Build();

        // Стихии предметов: оружие задаёт стихию атаки, броня — стихию защиты.
        private static readonly Dictionary<string, Element> ElementByItemKey = new()
        {
            // Оружие
            ["demon_blade"] = Element.Shadow,
            ["runed_blade"] = Element.Holy,
            ["dragon_blade"] = Element.Fire,
            ["golem_hammer"] = Element.Earth,
            ["long_staff"] = Element.Lightning,
            ["orb_arcane"] = Element.Shadow,
            ["bone_sword"] = Element.Shadow,
            ["assassin_dagger"] = Element.Shadow,
            ["silver_knife"] = Element.Holy,
            ["holy_mace"] = Element.Holy,
            ["shadow_tome"] = Element.Shadow,
            ["archmage_staff"] = Element.Lightning,
            // Броня
            ["dragon_armor"] = Element.Fire,
            ["lich_robe"] = Element.Shadow,
            ["mage_robe"] = Element.Ice,
            ["arcane_robe"] = Element.Lightning,
            ["shell_cuirass"] = Element.Water,
            ["mithril"] = Element.Holy,
            ["wolf_armor"] = Element.Earth,
            ["bear_cloak"] = Element.Earth,
        };

        static ItemData()
        {
            foreach (var (key, element) in ElementByItemKey)
                if (All.TryGetValue(key, out var def)) def.Element = element;
        }
    
        /// <summary>Цена предмета в магазине.</summary>
    
        public enum ItemType
        {
            Weapon, Armor, Helmet, Leggings, Boots,
            Heal, Mana, Buff, Poison, Food,
            Scroll, Rune, Resource, Material, Book,
            Key, Blueprint, Gold,
        }
    
        public class RecipeVariant
        {
            public Dictionary<string, int> Materials = new();
            public int Count = 1;
        }
    
        public class Def
        {
            public string Key = "";
            public string Ch = "?";
            public string Name = "";
            public string Type = "";
            public ItemType Kind;
            /// <summary>Стихия предмета (оружие задаёт атаку, броня — защиту).</summary>
            public Element Element = Aethelgard.Data.Element.Neutral;
            /// <summary>Урон/защита/лечение; для зелий маны (Type="mana") —
            /// процент от MaxMana, а не фиксированное число.</summary>
            public double Value;
            public Color Color = Color.White;
            public int Tier = 1;
            public int Sell;
            public int ShopPrice;
    
            public int Price => ShopPrice;
            public string? Category;
            public int LevelReq = 1;
            public Dictionary<string, int>? Recipe;
            public List<RecipeVariant>? Recipes;
            public string? Skill;
            public int SkillReq = 1;
            public string? Desc;
            public string? WType;
            public string? ArmorType;
            public double CritBonus, DodgeBonus;
            public int DfBonus, HpBonus, ManaBonus;
            public int Heal, Mana;
            public string? Status;
            public string? Effect;
            public int ManaCost;
            public string? Stat;
            public string? Teaches;
            public bool Special;
            public string[] CraftClasses = Array.Empty<string>();
            public string? BlueprintRequired;
    
            public bool HasRecipe => Recipe != null || (Recipes != null && Recipes.Count > 0);
            public int IntValue => (int)Math.Round(Value);
        }
    
        // ── Rarity ──
        public static readonly (int Level, double Chance)[] RarityChances =
        {
            (0, 0.85), (1, 0.10), (2, 0.04), (3, 0.01),
        };
    
        public static readonly Dictionary<int, Color?> RarityColors = new()
        {
            [0] = null,
            [1] = new Color(170, 220, 170),
            [2] = new Color(140, 190, 255),
            [3] = new Color(255, 180, 80),
        };
    
        private static readonly SafeRandom Rng = new();
    
        public static ItemType KindOf(string type) => type switch
        {
            "weapon" => ItemType.Weapon,
            "armor" => ItemType.Armor,
            "head" => ItemType.Helmet,
            "legs" => ItemType.Leggings,
            "boots" => ItemType.Boots,
            "heal" => ItemType.Heal,
            "mana" => ItemType.Mana,
            "buff" => ItemType.Buff,
            "poison" => ItemType.Poison,
            "food" => ItemType.Food,
            "scroll" => ItemType.Scroll,
            "rune" => ItemType.Rune,
            "resource" => ItemType.Resource,
            "material" => ItemType.Material,
            // Лор-предметы (записки квестов): Kind = Material, чтобы UseItem
            // отказывался их «использовать» (иначе записка удалялась бы из
            // инвентаря без эффекта) и чтобы их нельзя было надеть.
            "lore" => ItemType.Material,
            "book" => ItemType.Book,
            "key" => ItemType.Key,
            "blueprint" => ItemType.Blueprint,
            "gold" => ItemType.Gold,
            _ => ItemType.Material,
        };
    
        public static Def? Get(string? key) => string.IsNullOrEmpty(key) ? null : All.GetValueOrDefault(key);
    
        public static (string? Base, int Rarity) ParseItemKey(string? fullKey)
        {
            if (string.IsNullOrEmpty(fullKey)) return (null, 0);
            // Virtual stack suffix "#N" is not part of the item name.
            int hash = fullKey.IndexOf('#');
            if (hash >= 0) fullKey = fullKey[..hash];
            int plus = fullKey.LastIndexOf('+');
            if (plus >= 0)
            {
                var baseKey = fullKey[..plus];
                var lvlPart = fullKey[(plus + 1)..];
                if (int.TryParse(lvlPart, out int lvl)) return (baseKey, lvl);
                return (fullKey, 0);
            }
            return (fullKey, 0);
        }
    
        public static string MakeLootKey(string baseKey, int rarity) =>
            rarity <= 0 ? baseKey : $"{baseKey}+{rarity}";
    
        public static int RollRarity()
        {
            double r = Rng.NextDouble();
            double c = 0;
            foreach (var (level, chance) in RarityChances)
            {
                c += chance;
                if (r < c) return level;
            }
            return 0;
        }
    
        public static Def GetItemData(string? fullKey)
        {
            var (baseKey, _) = ParseItemKey(fullKey);
            return Get(baseKey) ?? new Def { Key = baseKey ?? "", Name = baseKey ?? "?" };
        }
    
        public static string DisplayName(string? fullKey)
        {
            var (baseKey, lvl) = ParseItemKey(fullKey);
            var def = Get(baseKey);
            string name = def?.Name ?? baseKey ?? "?";
            if (lvl > 0) name = $"{name} +{lvl}";
            int affix = AffixRarityOf(fullKey);
            if (affix > 0 && AffixNames.TryGetValue(affix, out var suffix))
                name = $"{name} {suffix}";
            return name;
        }
    
        /// <summary>Подпись для сообщений о луте: монетные предметы
        /// (gold_small/medium/large) показывают сумму, а не название кучи —
        /// иначе игрок не видит, сколько золота реально получил.</summary>
        public static string LootLabel(string? fullKey)
        {
            var def = Get(ParseItemKey(fullKey).Base);
            if (def != null && def.Kind == ItemType.Gold)
                return $"{Math.Max(1, def.IntValue)} золота";
            return DisplayName(fullKey);
        }
    
        public static Color DisplayColor(string? fullKey)
        {
            int affix = AffixRarityOf(fullKey);
            if (affix > 0 && AffixColors.TryGetValue(affix, out var ac)) return ac;
            var (baseKey, lvl) = ParseItemKey(fullKey);
            if (RarityColors.TryGetValue(lvl, out var c) && c.HasValue) return c.Value;
            return Get(baseKey)?.Color ?? new Color(200, 200, 200);
        }
    
        public static int SellPrice(string? fullKey)
        {
            var (baseKey, lvl) = ParseItemKey(fullKey);
            int baseSell = Get(baseKey)?.Sell ?? 0;
            if (baseSell <= 0) return 0;
            // Бонус к продаже пропорционален базовой цене: +4% за уровень
            // качества и +8% за редкость аффиксов (редкий 8%, мастерский
            // 16%). Раньше было +10 за качество и +20 за редкость — на
            // дешёвых вещах (крафт из городских материалов) продажа
            // окупала покупку и чеканила золото.
            int bonus = baseSell * (lvl * 4 + AffixRarityOf(fullKey) * 8) / 100;
            return baseSell + bonus;
        }
    
        /// <summary>Python item_category — craft tab / skill category.</summary>
        public static string CategoryOf(string? itemKey)
        {
            var def = Get(itemKey);
            if (def == null) return "blacksmith";
            if (def.Category != null && RecipeData.Skills.ContainsKey(def.Category))
                return def.Category;
            return def.Type switch
            {
                "weapon" or "armor" or "head" or "legs" or "boots" or "material" => "blacksmith",
                "heal" or "mana" or "poison" or "buff" => "alchemy",
                "scroll" or "rune" or "blueprint" => "magic_engineering",
                _ => def.Skill != null && RecipeData.Skills.ContainsKey(def.Skill) ? def.Skill : "blacksmith",
            };
        }
    
        /// <summary>All recipe variants for an item: [(materials, count)].</summary>
        public static List<RecipeVariant> RecipesOf(string? itemKey)
        {
            var def = Get(itemKey);
            var result = new List<RecipeVariant>();
            if (def == null) return result;
            if (def.Recipes != null)
            {
                foreach (var v in def.Recipes)
                {
                    if (v.Materials.Count > 0)
                        result.Add(new RecipeVariant
                        {
                            Materials = new Dictionary<string, int>(v.Materials),
                            Count = Math.Max(1, v.Count),
                        });
                }
            }
            if (result.Count == 0 && def.Recipe != null && def.Recipe.Count > 0)
                result.Add(new RecipeVariant { Materials = new Dictionary<string, int>(def.Recipe), Count = 1 });
            return result;
        }
    
        /// <summary>(materials, count, index) — first affordable variant when index is null.</summary>
        public static (Dictionary<string, int>? Mats, int Count, int Index) SelectRecipe(
            string? itemKey, IReadOnlyDictionary<string, int> inventory, int? recipeIndex = null)
        {
            var variants = RecipesOf(itemKey);
            if (variants.Count == 0) return (null, 0, -1);
            if (recipeIndex.HasValue && recipeIndex.Value >= 0 && recipeIndex.Value < variants.Count)
            {
                var v = variants[recipeIndex.Value];
                return (v.Materials, v.Count, recipeIndex.Value);
            }
            for (int i = 0; i < variants.Count; i++)
            {
                bool ok = true;
                foreach (var (mat, cnt) in variants[i].Materials)
                    if (inventory.GetValueOrDefault(mat) < cnt) { ok = false; break; }
                if (ok) return (variants[i].Materials, variants[i].Count, i);
            }
            return (variants[0].Materials, variants[0].Count, 0);
        }
    
        public static bool IsEquipment(Def def) =>
            def.Kind is ItemType.Weapon or ItemType.Armor or ItemType.Helmet or ItemType.Leggings or ItemType.Boots;
    
        /// <summary>Книги постоянных характеристик — одинаковые, их можно
        /// хранить пачкой. Особые книги перков (двойной удар, регенерация,
        /// вампиризм…) не стакаются: вторая такая же бесполезна.</summary>
        private static readonly string[] StatBookKeysArr =
            { "book_str", "book_agi", "book_vit", "book_luk", "book_def", "book_int" };
        /// <summary>Ключи всех книг атрибутов (для подсчёта запаса в инвентаре).</summary>
        public static IReadOnlyList<string> StatBookKeys => StatBookKeysArr;

        private static readonly HashSet<string> StatBooks = new()
        {
            "book_str", "book_agi", "book_vit", "book_luk", "book_def", "book_int",
        };

        // ── Баланс книг атрибутов (анти-перекач) ──
        // Книга за 80 золота давала +5 характеристики без ограничений:
        // фарм золота на глубоких этажах превращался в покупку характеристик.
        // Теперь польза убывает (5,5,4,3,2,1 — суммарно +20, сопоставимо с
        // свободными очками уровней 1..20), а цена удваивается за каждую
        // ПРОЧИТАННУЮ книгу этой характеристики (80→160→…→2560).

        /// <summary>Сколько книг одной характеристики дают эффект.</summary>
        public const int BookMaxPerStat = 6;

        /// <summary>
        /// Прирост характеристики от N-й прочитанной книги (N с нуля).
        /// Сумма графика = +20 — ровно столько же даёт примерно 4 уровня
        /// свободных очков, т.е. книги ускоряют развитие, но не заменяют
        /// уровни. После исчерпания графика книга бесполезна.
        /// </summary>
        private static readonly int[] BookStatGains = { 5, 5, 4, 3, 2, 1 };

        public static int BookStatGain(int alreadyRead) =>
            alreadyRead >= 0 && alreadyRead < BookStatGains.Length
                ? BookStatGains[alreadyRead] : 0;

        /// <summary>
        /// Цена книги атрибута после alreadyRead прочитанных: удвоение за
        /// каждую. Сделка «купил 6 книг за 5040» против +20 характеристики
        /// заведомо хуже, чем те же деньги в снаряжении высокого тира.
        /// </summary>
        public static int BookPriceFor(int basePrice, int alreadyRead)
        {
            long price = basePrice;
            for (int i = 0; i < Math.Min(Math.Max(0, alreadyRead), 8); i++)
                price *= 2;
            return (int)Math.Min(price, int.MaxValue);
        }

        public static bool IsStatBook(string? key) =>
            key != null && StatBooks.Contains(key);

        public static bool IsPerkBook(string? key) =>
            key != null && Get(key)?.Kind == ItemType.Book && !StatBooks.Contains(key);

        public static bool IsStackable(Def def) =>
            !IsEquipment(def) && !(def.Kind == ItemType.Book && !StatBooks.Contains(def.Key));

        /// <summary>Предмет можно применить прямо из инвентаря (выпить,
        /// съесть, прочитать, изучить). Материалы, ресурсы, ключи и лор —
        /// нет: кнопка «Использовать» для них не показывается.</summary>
        public static bool IsUsable(Def def)
        {
            if (IsEquipment(def)) return true;
            return def.Kind is ItemType.Heal or ItemType.Mana or ItemType.Buff
                or ItemType.Poison or ItemType.Food or ItemType.Scroll
                or ItemType.Rune or ItemType.Blueprint
                || (def.Kind == ItemType.Book && !string.IsNullOrEmpty(def.Stat));
        }
    
        // ── Аффиксная редкость (редкий/мастерский лут поверх качества крафта) ──
        // Только снаряжение (нестекуемое). Значения аффиксов кодируются в ХВОСТЕ
        // ключа предмета после «#» — формат «base+Q#r|m:stat=val[,stat=val]»
        // (пример «sword+1#r:hp=12,crit=0.04»). Так аффиксы едут вместе с
        // предметом через инвентарь/экипировку/сейв/пол (ключи строками) без
        // отдельной карты на игроке; ParseItemKey уже отбрасывает «#…».
        public static readonly Dictionary<int, Color> AffixColors = new()
        {
            [1] = new Color(120, 180, 255),  // редкий — синий
            [2] = new Color(255, 170, 60),   // мастерский — оранжевый
        };
    
        public static readonly Dictionary<int, string> AffixNames = new()
        {
            [1] = "(редкий)",
            [2] = "(мастерский)",
        };
    
        /// <summary>Сериализуемый аффикс {key, val} (List&lt;AffixSave&gt; в JSON).</summary>
        public class AffixSave
        {
            public string Key = "";
            public double Val;
        }
    
        /// <summary>Пул аффиксов: (стат, min, max); «stat» — случайный из
        /// str/vit/agi/luk/int с фикс. значением.</summary>
        public static readonly (string Stat, double Min, double Max)[] AffixPool =
        {
            ("hp", 8, 15), ("atk", 2, 3), ("df", 1, 2),
            ("crit", 0.03, 0.05), ("dodge", 0.03, 0.05),
            ("lifesteal", 0.05, 0.08), ("gold_pct", 0.10, 0.20),
            ("xp_pct", 0.10, 0.20), ("mana", 10, 15),
            ("stat", 2, 2),
        };
    
        private static readonly string[] AffixStats = { "str", "vit", "agi", "luk", "int" };

        // ── Типовые пулы аффиксов ──
        // Редкость даёт именно те бонусы, которые логичны для предмета:
        // оружие — урон/скорость атаки/крит, тяжёлая броня — DEF/HP,
        // сапоги — скорость передвижения и т.п. Так «редкий меч» и
        // «редкие сапоги» ощущаются по-разному, а не одним набором статов.
        private static readonly (string Stat, double Min, double Max)[] MeleeAffixes =
        {
            ("atk", 2, 3), ("attack_speed", 0.04, 0.08), ("crit", 0.03, 0.05), ("lifesteal", 0.03, 0.06),
        };
        private static readonly (string Stat, double Min, double Max)[] RangedAffixes =
        {
            ("atk", 2, 3), ("attack_speed", 0.05, 0.10), ("crit", 0.03, 0.05), ("dodge", 0.02, 0.04),
        };
        private static readonly (string Stat, double Min, double Max)[] CasterAffixes =
        {
            ("atk", 2, 3), ("attack_speed", 0.03, 0.06), ("crit", 0.03, 0.05), ("mana", 10, 15),
        };
        private static readonly (string Stat, double Min, double Max)[] ShieldAffixes =
        {
            ("df", 1, 2), ("hp", 8, 15), ("dodge", 0.02, 0.04), ("attack_speed", 0.03, 0.06),
        };
        private static readonly (string Stat, double Min, double Max)[] BodyAffixes =
        {
            ("df", 1, 2), ("hp", 8, 15), ("dodge", 0.02, 0.04), ("vit", 1, 2),
        };
        private static readonly (string Stat, double Min, double Max)[] HeadAffixes =
        {
            ("df", 1, 2), ("hp", 6, 12), ("mana", 10, 15), ("int", 1, 2),
        };
        private static readonly (string Stat, double Min, double Max)[] LegsAffixes =
        {
            ("df", 1, 2), ("hp", 8, 15), ("dodge", 0.02, 0.04), ("agi", 1, 2),
        };
        private static readonly (string Stat, double Min, double Max)[] BootsAffixes =
        {
            ("dodge", 0.02, 0.04), ("move_speed", 0.04, 0.08), ("attack_speed", 0.03, 0.06), ("hp", 5, 10),
        };

        /// <summary>Пул аффиксов под тип предмета (оружие — по WType,
        /// броня — по слоту). Незнакомый предмет получает общий пул.</summary>
        public static (string Stat, double Min, double Max)[] AffixPoolFor(Def? def)
        {
            if (def == null) return AffixPool;
            if (def.Kind == ItemType.Weapon)
            {
                return def.WType switch
                {
                    "shield" => ShieldAffixes,
                    "bow" or "crossbow" => RangedAffixes,
                    "staff" or "book" => CasterAffixes,
                    _ => MeleeAffixes,
                };
            }
            return def.Type switch
            {
                "armor" => BodyAffixes,
                "head" => HeadAffixes,
                "legs" => LegsAffixes,
                "boots" => BootsAffixes,
                _ => AffixPool,
            };
        }
    
        private static int _affixSeq = Environment.TickCount;
    
        /// <summary>Бросок аффиксной редкости: мастерский 2%, редкий 8%
        /// (у босса шансы ×2), обычный — остальное.</summary>
        public static int RollAffixRarity(bool boss = false)
        {
            double mul = boss ? 2.0 : 1.0;
            double r = LootRng.NextDouble();
            if (r < 0.02 * mul) return 2;
            if (r < 0.10 * mul) return 1;
            return 0;
        }
    
        /// <summary>Случайные аффиксы (count штук, без повторов): значение из
        /// [min,max] — целые равномерно, доли — до 2 знаков. power &gt; 1
        /// усиливает мастерские аффиксы (редкость = сила бонуса).</summary>
        public static List<AffixSave> RollAffixes(int count) =>
            RollAffixes(AffixPool, count, 1.0);

        /// <summary>Аффиксы из пула конкретного предмета (см. AffixPoolFor).</summary>
        public static List<AffixSave> RollAffixes(Def? def, int count, double power = 1.0) =>
            RollAffixes(AffixPoolFor(def), count, power);

        // Хелперы для детерминированного стока лавки подземелья: если передан
        // локальный rng, броски не трогают глобальный Rng и воспроизводятся
        // по ShopSeed(depth, reroll).
        private static int NextInt(Random? rng, int min, int max) =>
            rng != null ? rng.Next(min, max) : Rng.Next(min, max);
        private static double NextDouble(Random? rng) =>
            rng != null ? rng.NextDouble() : Rng.NextDouble();

        private static List<AffixSave> RollAffixes(
            (string Stat, double Min, double Max)[] pool, int count, double power,
            Random? rng = null)
        {
            var order = new List<int>(pool.Length);
            for (int i = 0; i < pool.Length; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = NextInt(rng, 0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            var result = new List<AffixSave>();
            foreach (int idx in order.Take(Math.Clamp(count, 0, pool.Length)))
            {
                var (stat, min, max) = pool[idx];
                string statKey = stat == "stat"
                    ? AffixStats[NextInt(rng, 0, AffixStats.Length)] : stat;
                bool fraction = statKey is "crit" or "dodge" or "lifesteal"
                    or "gold_pct" or "xp_pct" or "attack_speed" or "move_speed";
                double val = fraction
                    ? Math.Round((min + NextDouble(rng) * (max - min)) * power, 2)
                    : Math.Max(1, Math.Round(NextInt(rng, (int)min, (int)max + 1) * power));
                result.Add(new AffixSave { Key = statKey, Val = val });
            }
            return result;
        }
    
        /// <summary>Ключ аффиксного предмета: «base+Q#r|m:stat=val,…».
        /// Уникальность стека — счётчик+сид в _affixSeq.</summary>
        public static string MakeAffixKey(string baseKey, int quality, int affixRarity)
        {
            // Мастерский предмет (2) получает аффиксы на 25% сильнее редкого.
            var affixes = RollAffixes(Get(baseKey), affixRarity, affixRarity >= 2 ? 1.25 : 1.0);
            string body = string.Join(",", affixes.Select(a =>
                $"{a.Key}={a.Val.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}"));
            string q = quality > 0 ? $"+{quality}" : "";
            int seq = _affixSeq++;
            return $"{baseKey}{q}#{(affixRarity >= 2 ? "m" : "r")}:{body}~{seq}";
        }

        /// <summary>Детерминированный ключ аффиксного предмета для стока
        /// лавки: те же правила, но броски идут от локального rng, а
        /// суффикс уникальности задаёт вызывающий (seed/счётчик).</summary>
        public static string MakeAffixKey(string baseKey, int quality, int affixRarity,
            Random? rng, string seqTag)
        {
            var affixes = RollAffixes(AffixPoolFor(Get(baseKey)), affixRarity,
                affixRarity >= 2 ? 1.25 : 1.0, rng);
            if (affixes.Count == 0)
                return MakeLootKey(baseKey, quality);
            string body = string.Join(",", affixes.Select(a =>
                $"{a.Key}={a.Val.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}"));
            string q = quality > 0 ? $"+{quality}" : "";
            return $"{baseKey}{q}#{(affixRarity >= 2 ? "m" : "r")}:{body}~{seqTag}";
        }
    
        /// <summary>
        /// Ключ предмета, скрафченного с бонусными характеристиками класса
        /// (кузнец: extra_stats=3). Отличается от MakeAffixKey тем, что
        /// количество аффиксов задаётся эффектом класса, а не редкостью лута;
        /// маркер «r» нужен только для отображения/разбора аффиксов.
        /// </summary>
        public static string MakeCraftedAffixKey(string baseKey, int quality, int statCount)
        {
            if (statCount <= 0) return MakeLootKey(baseKey, quality);
            var affixes = RollAffixes(Get(baseKey), statCount);
            if (affixes.Count == 0) return MakeLootKey(baseKey, quality);
            string body = string.Join(",", affixes.Select(a =>
                $"{a.Key}={a.Val.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}"));
            string q = quality > 0 ? $"+{quality}" : "";
            int seq = _affixSeq++;
            return $"{baseKey}{q}#r:{body}~{seq}";
        }
    
        /// <summary>Аффиксная редкость ключа: 0 обычный, 1 редкий, 2 мастерский.</summary>
        public static int AffixRarityOf(string? fullKey)
        {
            if (string.IsNullOrEmpty(fullKey)) return 0;
            int hash = fullKey.IndexOf('#');
            if (hash < 0 || hash + 1 >= fullKey.Length) return 0;
            return fullKey[hash + 1] switch
            {
                'm' => 2,
                'r' => 1,
                _ => 0,
            };
        }
    
        /// <summary>Разбор аффиксов из хвоста ключа «#r|m:stat=val,…»
        /// (виртуальные стеки «key#3» не аффиксные — пусто).</summary>
        public static List<(string Stat, double Val)> ParseAffixes(string? fullKey)
        {
            var result = new List<(string, double)>();
            if (string.IsNullOrEmpty(fullKey)) return result;
            int hash = fullKey.IndexOf('#');
            if (hash < 0 || hash + 1 >= fullKey.Length) return result;
            char kind = fullKey[hash + 1];
            if (kind != 'r' && kind != 'm') return result;
            foreach (var part in fullKey[(hash + 2)..].Split('~')[0].Split(':', ','))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                if (!double.TryParse(part[(eq + 1)..].Trim(),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double val)) continue;
                result.Add((part[..eq].Trim(), val));
            }
            return result;
        }
    
        /// <summary>Строка аффикса для тултипа: «+12 HP», «+4% крита», …</summary>
        public static string FormatAffix(string stat, double val)
        {
            int pct = (int)Math.Round(val * 100);
            return stat switch
            {
                "hp" => $"+{val} HP",
                "atk" => $"+{val} ATK",
                "df" => $"+{val} DEF",
                "mana" => $"+{val} маны",
                "crit" => $"+{pct}% крита",
                "dodge" => $"+{pct}% уклонения",
                "lifesteal" => $"+{pct}% вампиризма",
                "attack_speed" => $"+{pct}% скорости атаки",
                "move_speed" => $"+{pct}% скорости",
                "gold_pct" => $"+{pct}% золота",
                "xp_pct" => $"+{pct}% опыта",
                "str" => $"+{val} STR",
                "vit" => $"+{val} VIT",
                "agi" => $"+{val} AGI",
                "luk" => $"+{val} LUK",
                "int" => $"+{val} INT",
                _ => $"+{val} {stat}",
            };
        }
    
        private static readonly SafeRandom LootRng = new();
    
        /// <summary>
        /// Пул возможного лута сундуков на глубине depth. В оригинале
        /// DungeonGen вызывал несуществующий ItemData.ChestLoot(depth).
        /// </summary>
        public static string[] ChestLoot(int depth)
        {
            var consumables = All.Values
                .Where(d => d.Kind is ItemType.Heal or ItemType.Mana or ItemType.Food
                         or ItemType.Poison or ItemType.Buff or ItemType.Scroll
                         or ItemType.Rune or ItemType.Material or ItemType.Resource)
                .Where(d => d.LevelReq <= depth + 3 && d.Tier <= 1 + depth / 4)
                .Select(d => d.Key)
                .ToList();
            if (consumables.Count == 0) consumables.Add("potion_s");
    
            var loot = new List<string>();
            for (int i = 0; i < 8; i++)
                loot.Add(consumables[LootRng.Next(consumables.Count)]);
    
            // На глубоких этажах в сундуках иногда встречается снаряжение
            if (depth >= 3)
            {
                var gear = All.Values
                    .Where(d => IsEquipment(d) && d.Tier <= 1 + depth / 5 && d.LevelReq <= depth + 2)
                    .Select(d => d.Key)
                    .ToList();
                if (gear.Count > 0)
                    loot[0] = gear[LootRng.Next(gear.Count)];
            }
            return loot.ToArray();
        }
    
        private static Dictionary<string, List<(string Item, double Chance)>>? _dropTable;
    
        /// <summary>
        /// Таблица выпадения предметов по ключу монстра. В оригинале
        /// DungeonGen.RollDrops обращался к несуществующему ItemData.DropTable.
        /// Строится из таблицы MonsterDrops (ключ — глиф монстра).
        /// </summary>
        public static Dictionary<string, List<(string Item, double Chance)>> DropTable
        {
            get
            {
                if (_dropTable != null) return _dropTable;
                var table = new Dictionary<string, List<(string, double)>>();
                foreach (var def in MonsterData.All.Values)
                {
                    if (!MonsterData.MonsterDrops.TryGetValue(def.Ch, out var drops))
                        continue;
                    table[def.Key] = drops.ToList();
                }
                _dropTable = table;
                return _dropTable;
            }
        }
    }
}
