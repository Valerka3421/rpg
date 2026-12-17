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

namespace Aethelgard.Systems
{

    /// <summary>
    /// Активные навыки класса: проверка ресурсов, лечение, урон и оплата.
    /// Общая часть <see cref="GameController.CastActiveSkill"/> и MP-обработчика
    /// навыков в <see cref="GameCore"/>.
    /// </summary>
    public static class SkillSystem
    {
        public static ClassData.ActiveSkill? Get(Player player, int index)
        {
            var skills = player.ActiveSkills();
            return index < 0 || index >= skills.Count ? null : skills[index];
        }
    
        public static bool IsHeal(ClassData.ActiveSkill skill) =>
            skill.Kind.Contains("heal", StringComparison.Ordinal);
    
        /// <summary>Причина, по которой навык нельзя применить, или null.</summary>
        public static string? Validate(Player player, ClassData.ActiveSkill skill)
        {
            if (player.ActiveSkillCd.TryGetValue(skill.Key, out float cd) && cd > 0)
                return $"{skill.Name}: перезарядка {cd:F1} с.";
            if (player.Mana < skill.Mana)
                return "Недостаточно маны!";
            return null;
        }
    
        /// <summary>Лечение собой; возвращает фактически восстановленное HP.</summary>
        public static int Heal(Player player, ClassData.ActiveSkill skill) =>
            HealEntity(player, skill);
    
        /// <summary>Лечение любой сущности (игрок или спутник-союзник).</summary>
        public static int HealEntity(Entity target, ClassData.ActiveSkill skill)
        {
            // У лечебных навыков Damage отрицательный (−20), поэтому берём
            // модуль — иначе «лечение» уменьшало бы HP.
            int amount = Math.Abs(skill.Damage);
            int before = target.Hp;
            target.Hp = Math.Min(target.MaxHp, target.Hp + amount);
            return target.Hp - before;
        }
    
        /// <summary>Наложить статус-баф навыка вида «buff».</summary>
        public static void ApplyBuff(Entity target, ClassData.ActiveSkill skill)
        {
            if (!string.IsNullOrEmpty(skill.Status))
                target.AddStatus(skill.Status);
        }
    
        /// <summary>Урон по цели (с бонусом интеллекта) и статус заморозки.</summary>
        public static int Damage(Player player, ClassData.ActiveSkill skill, Entity target)
        {
            AnimationSystem.OnAttack(player);
            int damage = skill.Damage + player.TotalInt;
            target.Hp -= damage;
            AnimationSystem.OnHurt(target);
            if (!string.IsNullOrEmpty(skill.Status))
                target.AddStatus(skill.Status);
            else if (skill.Key == "frost_bolt" || skill.Kind.Contains("frost", StringComparison.Ordinal))
                target.AddStatus("slow");
            return damage;
        }
    
        /// <summary>Списать ману и запустить перезарядку после успешного каста.</summary>
        public static void Pay(Player player, ClassData.ActiveSkill skill)
        {
            player.Mana -= skill.Mana;
            player.ActiveSkillCd[skill.Key] = (float)skill.Cooldown;
        }
    
        /// <summary>Тик кулдаунов активных навыков (общий для SP и MP).</summary>
        public static void TickCooldowns(Player player, float dt)
        {
            if (player == null || dt <= 0) return;
            var keys = player.ActiveSkillCd.Keys.ToList();
            foreach (var k in keys)
            {
                float v = player.ActiveSkillCd[k] - dt;
                if (v <= 0) player.ActiveSkillCd.Remove(k);
                else player.ActiveSkillCd[k] = v;
            }
        }
    }
    
    /// <summary>
    /// Магазин: городской сток, покупка и продажа. Общий для SP-экрана и MP.
    /// Проверка близости к NPC остаётся в вызывающем коде (у SP и MP разные
    /// источники карты), а экономика — здесь.
    /// </summary>
    public static class ShopSystem
    {
        // ── Трофейный магазин старейшины (C2 #4): 4 товара за трофеи ──
        public sealed class TrophyOffer
        {
            public string Key = "";
            public string Name = "";
            public string Desc = "";
            public int Cost;
        }

        /// <summary>Офферы лавки старейшины: косметика, хотбар, реролл, чертёж.</summary>
        public static readonly TrophyOffer[] TrophyOffers =
        {
            new()
            {
                Key = "gold_glyph", Name = "Золотой глиф", Cost = 3,
                Desc = "Косметика: герой сияет золотом (навсегда).",
            },
            new()
            {
                Key = "quickbar_slot", Name = "+1 слот хотбара", Cost = 2,
                Desc = "Расширить быстрый доступ (максимум +4 слота).",
            },
            new()
            {
                Key = "reroll_stock", Name = "Реролл магазина", Cost = 1,
                Desc = "Перегенерировать товары торговца текущей глубины.",
            },
            new()
            {
                Key = "ancient_blueprint", Name = "Древний чертёж", Cost = 5,
                Desc = "Случайный чертёж из ещё не изученных.",
            },
        };

        public static List<RecipeData.ShopEntry> CityStock(string npcType)
        {
            var list = new List<RecipeData.ShopEntry>();
            if (CityData.Npcs.TryGetValue(npcType, out var npcDef))
            {
                foreach (var e in npcDef.ShopStock)
                    list.Add(new RecipeData.ShopEntry
                    {
                        Key = e.Key,
                        Price = e.Price,
                        Infinite = true,
                    });
            }
            return list;
        }
    
        /// <summary>Фактическая цена покупки: у книг атрибутов — с учётом
        /// уже прочитанных книг этой характеристики (эскалация ×2).</summary>
        public static int BuyPrice(Player player, RecipeData.ShopEntry entry)
        {
            var def = ItemData.Get(ItemData.ParseItemKey(entry.Key).Base);
            if (def == null || !ItemData.IsStatBook(def.Key) || string.IsNullOrEmpty(def.Stat))
                return entry.Price;
            return ItemData.BookPriceFor(entry.Price, StatBooksAffecting(player, def.Stat));
        }

        /// <summary>Прочитанные + лежащие в инвентаре непрочитанные книги
        /// характеристики: иначе пачку можно закупить по базовой цене до
        /// чтения и обойти эскалацию.</summary>
        public static int StatBooksAffecting(Player player, string stat) =>
            player.BookStatsRead.GetValueOrDefault(stat)
            + ItemData.StatBookKeys
                .Where(k => ItemData.Get(k)?.Stat == stat)
                .Sum(player.ItemCount);

        public static bool Buy(Player player, IReadOnlyList<RecipeData.ShopEntry> stock,
            int index, out string message)
        {
            message = "";
            if (index < 0 || index >= stock.Count) return false;
            var entry = stock[index];
            if (entry.Sold && !entry.Infinite)
            {
                message = "Уже продано.";
                return false;
            }
            var itemDef = ItemData.Get(ItemData.ParseItemKey(entry.Key).Base);
            if (itemDef == null) return false;
            var baseKey = ItemData.ParseItemKey(entry.Key).Base;
            if (ItemData.IsPerkBook(baseKey) && player.HasPerkBook(baseKey))
            {
                message = baseKey == "book_double"
                    ? "Двойной удар уже изучен."
                    : $"{itemDef.Name}: перк уже изучен.";
                return false;
            }
            // Нельзя купить вторую копию книги перка, если она уже лежит в инвентаре.
            if (baseKey != null && ItemData.IsPerkBook(baseKey) && player.ItemCount(baseKey) > 0)
            {
                message = $"{itemDef.Name}: уже есть в инвентаре.";
                return false;
            }
            // Чертёж: повторно не продаём изученный или уже лежащий в инвентаре.
            if (itemDef.Kind == ItemData.ItemType.Blueprint)
            {
                string teaches = !string.IsNullOrEmpty(itemDef.Teaches)
                    ? itemDef.Teaches
                    : (baseKey ?? "").Replace("blueprint_", "");
                if (!string.IsNullOrEmpty(teaches) && player.Blueprints.Contains(teaches))
                {
                    message = $"{itemDef.Name}: рецепт уже изучен.";
                    return false;
                }
                if (player.ItemCount(entry.Key) > 0)
                {
                    message = $"{itemDef.Name}: уже есть в инвентаре.";
                    return false;
                }
            }
            // Книги атрибутов: цена растёт с каждой прочитанной книгой этой
            // характеристики; после исчерпания графика продажа бессмысленна.
            int price = entry.Price;
            if (ItemData.IsStatBook(itemDef.Key) && !string.IsNullOrEmpty(itemDef.Stat))
            {
                price = ShopSystem.BuyPrice(player, entry);
                if (ItemData.BookStatGain(StatBooksAffecting(player, itemDef.Stat)) <= 0)
                {
                    message = $"{itemDef.Name}: характеристики больше не растут от книг.";
                    return false;
                }
            }
            if (player.Gold < price)
            {
                message = "Недостаточно золота!";
                return false;
            }
    
            player.Gold -= price;
            player.AddItem(entry.Key, 1);
            if (!entry.Infinite) entry.Sold = true;
            message = $"Куплено: {ItemData.DisplayName(entry.Key)} за {price} золота";
            return true;
        }
    
        public static bool Sell(Player player, int index, out string message)
        {
            message = "";
            // parity rules.inventory_stacks: снаряжение по 1, стаки по MAX_STACK
            var items = player.InventoryStacks();
            if (index < 0 || index >= items.Count) return false;
    
            var (key, _) = items[index];
            int price = ItemData.SellPrice(key);
            if (price <= 0)
            {
                message = "Этот предмет нельзя продать.";
                return false;
            }
    
            player.Gold += price;
            player.RemoveItem(key, 1);
            message = $"Продано: {ItemData.DisplayName(key)} за {price} золота";
            return true;
        }
    }
    
    /// <summary>Распределение свободных очков характеристик (SP и MP).</summary>
    public static class StatSystem
    {
        public static bool Allocate(Player player, int index)
        {
            if (player.FreePoints <= 0) return false;
    
            bool ok = index switch
            {
                0 => Alloc(ref player.Str),
                1 => Alloc(ref player.Agi),
                2 => Alloc(ref player.Vit),
                3 => Alloc(ref player.Luk),
                4 => Alloc(ref player.DfStat),
                5 => Alloc(ref player.IntStat),
                _ => false,
            };
            if (ok)
            {
                player.FreePoints--;
                player.Recalc();
            }
            return ok;
    
            static bool Alloc(ref int stat) { stat++; return true; }
        }
    
        /// <summary>Вариант для сетевого протокола: "str"/"agi"/…/"df_stat"/"int".</summary>
        public static bool Allocate(Player player, string stat) => stat switch
        {
            "str" => Allocate(player, 0),
            "agi" => Allocate(player, 1),
            "vit" => Allocate(player, 2),
            "luk" => Allocate(player, 3),
            "df_stat" => Allocate(player, 4),
            "int" => Allocate(player, 5),
            _ => false,
        };
    }
    
    /// <summary>Дерево навыков и повышение класса — общие сценарии SP/MP.</summary>
    public static class ProgressionSystem
    {
        public static bool LearnNode(Player player, int index, out string message)
        {
            message = "";
            var nodes = SkillTree.GetNodes(player);
            if (index < 0 || index >= nodes.Length) return false;
    
            var node = nodes[index];
            if (SkillTree.LearnNode(player, node.Key))
            {
                message = $"Изучено: {node.Name}";
                return true;
            }
    
            if (player.LearnedNodes.Contains(node.Key))
                message = "Уже изучено.";
            else if (player.Level < node.Level)
                message = $"Требуется уровень {node.Level}.";
            else
                message = "Нет очков навыков!";
            return false;
        }
    
        public static bool Promote(Player player, out string message)
        {
            message = "";
            var promotions = ClassData.AvailablePromotions(player);
            if (promotions.Length == 0)
            {
                message = "Нет доступного повышения класса.";
                return false;
            }
    
            string promoKey = promotions[0];
            if (!ClassData.Promote(player, promoKey)) return false;
            message = $"Новый класс: {ClassData.Get(promoKey)?.Name}!";
            return true;
        }
    }
    
    /// <summary>Мелкие общие операции с предметами.</summary>
    public static class ItemSystem
    {
        /// <summary>Выпить лучшее доступное зелье лечения (s → m → l).</summary>
        public static string? UseBestPotion(Player player, Dungeon? map)
        {
            foreach (var key in new[] { "potion_s", "potion_m", "potion_l" })
            {
                if (player.ItemCount(key) > 0 && player.UseItem(key, map))
                    return key;
            }
            return null;
        }
    }
}
