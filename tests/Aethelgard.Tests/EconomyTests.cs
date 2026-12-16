using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Systems;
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
}
