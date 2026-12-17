using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Systems;
using Aethelgard.World;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// Экономика: книги атрибутов нельзя скупать бесконечно (убывающая польза,
/// эскалация цены, потолок), магазин не даёт арбитража.
/// </summary>
public class EconomyTests
{
    private static RecipeData.ShopEntry Entry(string key, int price = 80) =>
        new() { Key = key, Price = price, Infinite = true };

    private static Player Rich() => new Player("warrior") { Gold = 1_000_000 };

    [Fact]
    public void StatBook_GraphIsBounded()
    {
        // 5,5,4,3,2,1 = +20, дальше ноль
        var gains = Enumerable.Range(0, 10).Select(ItemData.BookStatGain).ToArray();
        Assert.Equal(new[] { 5, 5, 4, 3, 2, 1, 0, 0, 0, 0 }, gains);
        Assert.Equal(20, gains.Sum());
    }

    [Fact]
    public void StatBook_ReadingStopsAtCap()
    {
        var p = Rich();
        int str0 = p.Str;
        for (int i = 0; i < 10; i++) p.AddItem("book_str", 1);
        for (int i = 0; i < 10; i++) p.UseItem("book_str");
        Assert.Equal(str0 + 20, p.Str);
        // Неизрасходованные книги остались в инвентаре
        Assert.Equal(4, p.ItemCount("book_str"));
    }

    [Fact]
    public void StatBook_PriceEscalatesPerRead()
    {
        Assert.Equal(80, ItemData.BookPriceFor(80, 0));
        Assert.Equal(160, ItemData.BookPriceFor(80, 1));
        Assert.Equal(2560, ItemData.BookPriceFor(80, 5));
        // Все 6 книг = 80+160+…+2560 = 5040 за +20 — сопоставимо с тир-3 шмоткой
        Assert.Equal(5040, Enumerable.Range(0, 6).Sum(i => ItemData.BookPriceFor(80, i)));
    }

    [Fact]
    public void StatBook_ShopRefusesWhenCapReached()
    {
        var p = Rich();
        p.BookStatsRead["str"] = ItemData.BookMaxPerStat;
        var stock = new List<RecipeData.ShopEntry> { Entry("book_str") };
        Assert.False(ShopSystem.Buy(p, stock, 0, out var msg));
        Assert.Contains("больше не растут", msg);
        Assert.Equal(1_000_000, p.Gold);
    }

    [Fact]
    public void StatBook_BulkBuyIsPricedAsEscalation()
    {
        // Нельзя закупить пачку по базовой цене: каждая следующая книга
        // в инвентаре уже учтена в цене
        var p = Rich();
        var stock = new List<RecipeData.ShopEntry> { Entry("book_str") };
        int[] paid = new int[6];
        int gold = p.Gold;
        for (int i = 0; i < 6; i++)
        {
            Assert.True(ShopSystem.Buy(p, stock, 0, out _));
            paid[i] = gold - p.Gold;
            gold = p.Gold;
        }
        Assert.Equal(new[] { 80, 160, 320, 640, 1280, 2560 }, paid);
        Assert.False(ShopSystem.Buy(p, stock, 0, out _));
    }

    [Fact]
    public void StatBook_StatsAreIndependent()
    {
        var p = Rich();
        p.BookStatsRead["str"] = 3;
        Assert.Equal(80, ShopSystem.BuyPrice(p, Entry("book_agi")));
        Assert.Equal(640, ShopSystem.BuyPrice(p, Entry("book_str")));
    }

    [Fact]
    public void NonStatItems_KeepFlatPrice()
    {
        var p = Rich();
        Assert.Equal(16, ShopSystem.BuyPrice(p, Entry("potion_m", 16)));
        Assert.Equal(120, ShopSystem.BuyPrice(p, Entry("book_double", 120)));
    }

    // ── Магазин без арбитража ──

    [Fact]
    public void CityShop_NoBuySellArbitrage()
    {
        foreach (var (key, price) in CityData.CityShopStock.Values.SelectMany(v => v))
        {
            var def = ItemData.Get(key);
            Assert.NotNull(def);
            Assert.True(ItemData.SellPrice(key) < price,
                $"арбитраж в городском магазине: '{key}' покупка {price}, продажа {ItemData.SellPrice(key)}");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(30)]
    public void DungeonShop_NoBuySellArbitrage(int depth)
    {
        // 30 разных ассортиментов на глубину: ни в одном цена продажи
        // не должна окупать покупку (пол — не меньше половины цены покупки)
        var bad = new List<string>();
        for (int seed = 1; seed <= 30; seed++)
            foreach (var entry in RecipeData.MakeShopStock(depth, seed))
                if (ItemData.SellPrice(entry.Key) * 2 >= entry.Price)
                    bad.Add($"'{entry.Key}' покупка {entry.Price}, продажа {ItemData.SellPrice(entry.Key)}");
        Assert.True(bad.Count == 0,
            $"лавка d{depth}, слишком дешёвые предметы ({bad.Count}): " + string.Join("; ", bad));
    }

    // ── Книги перков: нельзя купить/прочитать повторно ──

    [Fact]
    public void PerkBooks_CannotBeBoughtOrReadTwice()
    {
        foreach (string key in new[] { "book_double", "book_regen", "book_vampire", "book_thorns", "book_greedy" })
        {
            var p = Rich();
            var stock = new List<RecipeData.ShopEntry> { Entry(key, 120) };
            // Покупка второй копии при уже лежащей в инвентаре запрещена
            Assert.True(ShopSystem.Buy(p, stock, 0, out _));
            Assert.False(ShopSystem.Buy(p, stock, 0, out _), $"{key}: куплена вторая копия в инвентарь");
            // Чтение первой срабатывает, повторное — нет и не тратит предмет
            Assert.True(p.UseItem(key));
            Assert.True(p.HasPerkBook(key));
            p.AddItem(key, 1);
            Assert.False(p.UseItem(key), $"{key}: повторное чтение должно вернуть false");
            Assert.Equal(1, p.ItemCount(key));
            // Покупка после изучения запрещена
            Assert.False(ShopSystem.Buy(p, stock, 0, out _), $"{key}: куплена уже изученная книга");
        }
    }

    // ── Чертёж: нельзя купить/выдать дубль ──

    [Fact]
    public void Blueprint_CannotBeBoughtTwiceOrAfterLearning()
    {
        var p = new Player("artisan") { Gold = 1_000_000 };
        var stock = new List<RecipeData.ShopEntry>
        {
            Entry("blueprint_artisan_blade", 180),
        };

        Assert.True(ShopSystem.Buy(p, stock, 0, out _));
        Assert.Equal(1, p.ItemCount("blueprint_artisan_blade"));

        // Копия уже в инвентаре — вторую не продаём.
        Assert.False(ShopSystem.Buy(p, stock, 0, out var dupMsg));
        Assert.Contains("уже есть", dupMsg);
        Assert.Equal(1, p.ItemCount("blueprint_artisan_blade"));

        // Изучили чертёж — покупка изученного запрещена.
        Assert.True(p.UseItem("blueprint_artisan_blade"));
        Assert.Contains("artisan_blade", p.Blueprints);
        Assert.Equal(0, p.ItemCount("blueprint_artisan_blade"));
        Assert.False(ShopSystem.Buy(p, stock, 0, out var learnedMsg));
        Assert.Contains("изучен", learnedMsg);
    }

    // ── Торговец подземелья: этажи, цены, реролл, сейв ──

    [Fact]
    public void MerchantFloors_EveryThirdFloorIncludingDepths()
    {
        Assert.False(Config.IsMerchantFloor(0));
        for (int depth = 1; depth <= 60; depth++)
            Assert.Equal(depth % Config.MerchantEveryNFloors == 0,
                Config.IsMerchantFloor(depth));

        // Глубины не обрезаются сюжетным MaxDepth.
        Assert.True(Config.IsMerchantFloor(21));
        Assert.True(Config.IsMerchantFloor(24));
        Assert.True(Config.IsMerchantFloor(45));
    }

    [Fact]
    public void DungeonPrices_GrowWithDepthAndStayPositive()
    {
        Assert.Equal(1.0, RecipeData.DepthPriceScale(0), 3);
        Assert.Equal(1.8, RecipeData.DepthPriceScale(20), 3);

        int prev = 0;
        foreach (int depth in new[] { 1, 5, 10, 20, 30, 45, 60 })
        {
            int price = RecipeData.DepthPrice(100, depth);
            Assert.True(price > prev,
                $"цена на d{depth} ({price}) должна быть выше предыдущей ({prev})");
            Assert.True(price > 0);
            prev = price;
        }

        // Реролл дороже с глубиной (и никогда не отрицательный).
        Assert.True(Config.RerollPrice(30) > Config.RerollPrice(3));
        Assert.True(Config.RerollPrice(1) > 0);
    }

    [Fact]
    public void DungeonShop_DeepFloorsStillNoBuySellArbitrage()
    {
        // Пул качества/аффиксов в Глубинах не должен удешевлять предметы:
        // цена покупки всегда минимум вдвое выше продажи.
        var bad = new List<string>();
        foreach (int depth in new[] { 1, 10, 20, 30, 45, 60 })
            for (int seed = 1; seed <= 20; seed++)
                foreach (var entry in RecipeData.MakeShopStock(depth, seed))
                {
                    Assert.True(entry.Price > 0,
                        $"лавка d{depth}: '{entry.Key}' с ценой {entry.Price}");
                    int sell = ItemData.SellPrice(entry.Key);
                    if (sell > 0 && entry.Price < sell * 2 + 1)
                        bad.Add($"d{depth} '{entry.Key}': покупка {entry.Price}, продажа {sell}");
                }
        Assert.True(bad.Count == 0,
            $"лавка в Глубинах допускает арбитраж: {string.Join("; ", bad)}");
    }

    [Fact]
    public void MerchantReroll_ChangesStockAndSurvivesSave()
    {
        var floor = DungeonGen.Generate(24);
        Assert.Equal(24, floor.Depth);
        Assert.NotNull(floor.MerchantStock);

        string Before() => string.Join("|",
            floor.MerchantStock!.Select(e => $"{e.Key}:{e.Price}"));
        string first = Before();
        Assert.Equal(0, floor.MerchantReroll);

        floor.RerollMerchantStock(24);
        Assert.Equal(1, floor.MerchantReroll);
        Assert.NotEqual(first, Before());

        // Сейв этажа переносит и номер реролла, и сам сток (включая Sold).
        floor.MerchantStock![0].Sold = true;
        floor.MerchantStock[0].Infinite = false;
        var data = SaveSystem.FloorToData(24, floor);
        var back = SaveSystem.FloorFromData(data);
        Assert.NotNull(back);
        Assert.Equal(24, back!.Depth);
        Assert.Equal(1, back.MerchantReroll);
        Assert.Equal(floor.MerchantStock.Count, back.MerchantStock!.Count);
        Assert.True(back.MerchantStock[0].Sold);
        Assert.False(back.MerchantStock[0].Infinite);
        Assert.Equal(floor.MerchantStock[0].Key, back.MerchantStock[0].Key);
        Assert.Equal(floor.MerchantStock[0].Price, back.MerchantStock[0].Price);
    }

    [Fact]
    public void TrophyReroll_NeedsMerchantFloorAndAdvancesReroll()
    {
        var game = new GameController();
        game.NewGame("warrior");
        // В городе/над землёй торговца подземелья нет — трофей не тратится.
        Assert.False(game.TrophyRerollStock());

        game.SetWorldMode("dungeon", 3);
        var floor3 = game.Dungeon!;
        Assert.NotNull(floor3.MerchantStock);
        string Signature() => string.Join("|",
            floor3.MerchantStock!.Select(e => $"{e.Key}:{e.Price}"));
        string before = Signature();

        Assert.True(game.TrophyRerollStock());
        Assert.Equal(1, floor3.MerchantReroll);
        Assert.NotEqual(before, Signature());

        // На этаже без торговца обновляется самый глубокий этаж с торговцем.
        game.SetWorldMode("dungeon", 4);
        Assert.Null(game.Dungeon!.MerchantStock);
        Assert.True(game.TrophyRerollStock());
        Assert.Equal(2, floor3.MerchantReroll);
    }

    [Fact]
    public void MerchantReroll_SameSeedIsDeterministic()
    {
        // Реролл на этаже не зависит от глобального RNG: тот же reroll-сид
        // даёт тот же ассортимент (важно для сейвов и MP).
        string Signature(List<RecipeData.ShopEntry> stock) => string.Join("|",
            stock.Select(e => $"{e.Key}:{e.Price}"));
        Assert.Equal(
            Signature(RecipeData.MakeShopStock(21, null, 0)),
            Signature(RecipeData.MakeShopStock(21, null, 0)));
        Assert.NotEqual(
            Signature(RecipeData.MakeShopStock(21, null, 0)),
            Signature(RecipeData.MakeShopStock(21, null, 1)));
    }

    // ── Скупщик Клык: скидка не создаёт арбитража ──

    [Fact]
    public void Fence_NoArbitrageAtAnyReputation()
    {
        int[] discounts = { 0, 5, 10, 15 };
        foreach (int discount in discounts)
        {
            var stock = CityData.GetFenceStock(discount);
            Assert.Equal(CityData.FenceStockBase.Length, stock.Count);
            foreach (var entry in stock)
            {
                Assert.True(entry.Price > 0);
                Assert.True(entry.Infinite);
                Assert.True(ItemData.SellPrice(entry.Key) < entry.Price,
                    $"скупщик ({discount}%): '{entry.Key}' покупка {entry.Price}, " +
                    $"продажа {ItemData.SellPrice(entry.Key)}");
            }
        }

        // Скидка монотонно снижает цену, но не до нуля.
        var full = CityData.GetFenceStock(0);
        var best = CityData.GetFenceStock(15);
        for (int i = 0; i < full.Count; i++)
        {
            Assert.True(best[i].Price <= full[i].Price);
            Assert.True(best[i].Price >= 1);
        }
    }

    [Fact]
    public void TrophyShop_OffersAreValidAndCostPositive()
    {
        Assert.Equal(ShopSystem.TrophyOffers.Length,
            ShopSystem.TrophyOffers.Select(o => o.Key).Distinct().Count());
        foreach (var offer in ShopSystem.TrophyOffers)
        {
            Assert.True(offer.Cost > 0, $"{offer.Key}: стоимость трофеев должна быть > 0");
            Assert.False(string.IsNullOrWhiteSpace(offer.Name));
        }
    }

    // ── Арбитраж крафта из городских материалов ──

    [Fact]
    public void Craft_MaxRolledSellNeverBeatsMaterialCost()
    {
        // Рекурсивная минимальная стоимость материалов: город/скупщик или
        // крафт промежуточных предметов (слитки, ткань и т.п.). Даже самый
        // удачный крафт (+3 качество, мастерская редкость) не должен
        // окупать материалы — иначе игрок «печатает» золото.
        var buy = new Dictionary<string, int>();
        void AddMin(string key, int price)
        {
            if (price <= 0) return;
            if (!buy.TryGetValue(key, out int cur) || price < cur)
                buy[key] = price;
        }
        foreach (var (key, price) in CityData.CityShopStock.Values.SelectMany(v => v))
            AddMin(key, price);
        foreach (var (key, price) in CityData.FenceStockBase)
            AddMin(key, price);

        var memo = new Dictionary<string, int>();
        int Cost(string key, HashSet<string> visiting)
        {
            if (memo.TryGetValue(key, out int cached)) return cached;
            int best = buy.TryGetValue(key, out int direct) ? direct : int.MaxValue;
            if (!visiting.Add(key)) return best;

            foreach (var variant in ItemData.RecipesOf(key))
            {
                long total = 0;
                bool ok = true;
                foreach (var (mat, cnt) in variant.Materials)
                {
                    int cost = Cost(mat, visiting);
                    if (cost == int.MaxValue) { ok = false; break; }
                    total += (long)cost * Math.Max(0, cnt);
                }
                if (ok)
                {
                    int per = (int)Math.Ceiling(
                        total / (double)Math.Max(1, variant.Count));
                    best = Math.Min(best, per);
                }
            }

            visiting.Remove(key);
            memo[key] = best;
            return best;
        }

        var bad = new List<string>();
        foreach (var def in ItemData.All.Values)
        {
            if (!def.HasRecipe || def.Sell <= 0) continue;
            int cost = Cost(def.Key, new HashSet<string>());
            if (cost == int.MaxValue) continue;

            // Максимальная продажа: +3 качество и мастерская редкость (+2).
            int maxSell = ItemData.SellPrice($"{def.Key}+3#m:x=1");
            if (maxSell >= cost)
                bad.Add($"'{def.Key}': материалы {cost} -> продажа {maxSell}");
        }

        Assert.True(bad.Count == 0,
            "арбитраж крафта (с промежуточными материалами и лучшим роллом): " +
            string.Join("; ", bad));
    }

    [Fact]
    public void Craft_NoCityBuySellArbitrage()
    {
        var minBuy = new Dictionary<string, int>();
        foreach (var (key, price) in CityData.CityShopStock.Values.SelectMany(v => v))
            if (!minBuy.TryGetValue(key, out int cur) || price < cur)
                minBuy[key] = price;

        var bad = new List<string>();
        foreach (var def in ItemData.All.Values)
        {
            if (def.Recipe == null || def.Recipe.Count == 0 || def.Sell <= 0) continue;
            // Только если все ингредиенты рецепта (или базовый материал) можно купить в городе
            int buyCost = 0;
            bool allBuyable = true;
            foreach (var (mat, cnt) in def.Recipe)
            {
                int unitPrice = minBuy.TryGetValue(mat, out int p) ? p
                    : (mat == "wood" || mat == "stone" || mat == "ore" || mat == "hide"
                       || mat == "bone" || mat == "berry" || mat == "mushroom"
                       || mat == "iron_ingot" || mat == "steel_ingot" || mat == "mithril_ingot"
                       || mat == "magic_powder" ? minBuy.GetValueOrDefault(mat, 0) : 0);
                if (unitPrice <= 0) { allBuyable = false; break; }
                buyCost += unitPrice * cnt;
            }
            if (!allBuyable) continue;
            if (def.Sell >= buyCost)
                bad.Add($"'{def.Key}': крафт из покупки {buyCost} -> продажа {def.Sell}");
        }
        Assert.True(bad.Count == 0, "арбитраж крафта: " + string.Join("; ", bad));
    }
}
