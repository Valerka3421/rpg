using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Net;
using Aethelgard.Systems;
using Aethelgard.World;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// MP-экономика: обмен между игроками (согласие/готовность/дистанция),
/// покупки/продажи у лавочников и торговца подземелья, реролл стока.
/// </summary>
public class TradingTests
{
    private static GameCore TwoPlayers(out Player a, out Player b)
    {
        var core = new GameCore();
        a = core.AddPlayer(1, "warrior");
        b = core.AddPlayer(2, "warrior");
        return core;
    }

    private static void Trade(GameCore core, int pid, int target, string action,
        string? key = null, int? count = null, int? gold = null)
    {
        core.ProcessInput(pid, new ClientMsg
        {
            Type = "input",
            TradeTarget = target,
            TradeAction = action,
            TradeItemKey = key,
            TradeCount = count,
            TradeGold = gold,
        });
    }

    /// <summary>Найти клетку, где рядом нет NPC-лавочников (для проверки
    /// «лавка не рядом» без зависимости от карты города).</summary>
    private static void MoveAwayFromNpcs(GameCore core, Player p)
    {
        var map = core.CurrentMap;
        for (int y = 1; y < map.H - 1; y++)
            for (int x = 1; x < map.W - 1; x++)
            {
                if (!map.IsWalkable(x, y)) continue;
                if (map.Monsters.Any(m => m.IsNpc && m.Alive
                    && Math.Max(Math.Abs(m.X - x), Math.Abs(m.Y - y)) <= 1))
                    continue;
                p.X = x;
                p.Y = y;
                return;
            }
        throw new InvalidOperationException("не найдено свободной клетки без NPC");
    }

    /// <summary>Спуститься с оверворлда на указанный этаж через лестницы.</summary>
    private static void EnterDungeon(GameCore core, int pid, int targetDepth)
    {
        var p = core.Players[pid];
        var (sx, sy) = Aethelgard.World.Overworld.DungeonPos;
        p.X = sx;
        p.Y = sy;
        core.ProcessInput(pid, new ClientMsg { Type = "input", UseStairs = true });
        Assert.Equal("dungeon", core.WorldMode);

        while (core.Depth < targetDepth)
        {
            var stairs = core.CurrentMap.StairsPos;
            Assert.NotNull(stairs);
            p.X = stairs!.Value.Item1;
            p.Y = stairs.Value.Item2;
            core.ProcessInput(pid, new ClientMsg { Type = "input", UseStairs = true });
        }
        Assert.Equal(targetDepth, core.Depth);
    }

    // ── Обмен между игроками ──

    [Fact]
    public void Trade_AddCannotExceedInventoryAndResetsConsentOnlyOnChange()
    {
        var core = TwoPlayers(out var a, out _);
        a.AddItem("potion_s", 2);

        Trade(core, 1, 2, "request");
        Trade(core, 2, 1, "accept");
        Assert.Equal(2, core.BuildSnapshot(1).Trade!.Accepted.Count);

        Trade(core, 1, 2, "add", "potion_s", 1);
        var afterAdd = core.BuildSnapshot(1).Trade!;
        Assert.Equal(1, afterAdd.Offers["1"]["potion_s"]);
        Assert.Empty(afterAdd.Accepted);
        Assert.Empty(afterAdd.Ready);

        // Согласие нужно дать заново после изменения состава сделки.
        Trade(core, 1, 2, "accept");
        Trade(core, 2, 1, "accept");
        Assert.Equal(2, core.BuildSnapshot(1).Trade!.Accepted.Count);

        // 1 уже выложен: +2 сверх двух имеющихся — невалидно и НЕ сбрасывает
        // согласие (состояние сделки не изменилось).
        Trade(core, 1, 2, "add", "potion_s", 2);
        var rejected = core.BuildSnapshot(1).Trade!;
        Assert.Equal(1, rejected.Offers["1"]["potion_s"]);
        Assert.Equal(2, rejected.Accepted.Count);

        // +1 валиден — теперь согласие снова сбрасывается.
        Trade(core, 1, 2, "add", "potion_s", 1);
        var grown = core.BuildSnapshot(1).Trade!;
        Assert.Equal(2, grown.Offers["1"]["potion_s"]);
        Assert.Empty(grown.Accepted);
    }

    [Fact]
    public void Trade_GoldSameValueKeepsConsentAndChangeResetsIt()
    {
        var core = TwoPlayers(out var a, out var b);
        a.Gold = 100;

        Trade(core, 1, 2, "request");
        Trade(core, 2, 1, "accept");
        Assert.Equal(2, core.BuildSnapshot(1).Trade!.Accepted.Count);

        // То же значение (0 → 0) — сделка не меняется, согласие живо.
        Trade(core, 1, 2, "gold", gold: 0);
        Assert.Equal(2, core.BuildSnapshot(1).Trade!.Accepted.Count);

        // Новое значение сбрасывает согласие и готовность.
        Trade(core, 1, 2, "gold", gold: 40);
        var changed = core.BuildSnapshot(1).Trade!;
        Assert.Equal(40, changed.Gold["1"]);
        Assert.Empty(changed.Accepted);
        Assert.Empty(changed.Ready);

        // Подтверждаем заново (обе стороны) и завершаем: золото уходит партнёру.
        Trade(core, 1, 2, "accept");
        Trade(core, 2, 1, "accept");
        Trade(core, 1, 2, "ready");
        Trade(core, 2, 1, "ready");
        Assert.Equal(60, a.Gold);
        Assert.Equal(40, b.Gold);
        Assert.Null(core.BuildSnapshot(1).Trade);
    }

    [Fact]
    public void Trade_ReadyRequiresBothAccepted()
    {
        var core = TwoPlayers(out _, out _);

        Trade(core, 1, 2, "request");
        Trade(core, 1, 2, "ready");
        var early = core.BuildSnapshot(1).Trade!;
        Assert.Empty(early.Ready);
        Assert.Contains(core.Events, e => e.Contains("Сначала примите обмен"));

        Trade(core, 2, 1, "accept");
        Trade(core, 1, 2, "ready");
        Assert.Contains(1, core.BuildSnapshot(1).Trade!.Ready);

        Trade(core, 2, 1, "ready");
        Assert.Null(core.BuildSnapshot(1).Trade);
    }

    [Fact]
    public void Trade_TransfersItemsAndGoldOnlyAfterBothReady()
    {
        var core = TwoPlayers(out var a, out var b);
        a.AddItem("potion_s", 1);
        b.Gold = 30;

        Trade(core, 1, 2, "request");
        Trade(core, 2, 1, "accept");

        Trade(core, 1, 2, "add", "potion_s", 1);   // сброс согласия
        Trade(core, 2, 1, "accept");
        Trade(core, 2, 1, "gold", gold: 20);        // сброс согласия
        Trade(core, 1, 2, "accept");
        Trade(core, 2, 1, "accept");

        // До готовности обеих сторон предметы/золото не двигаются.
        Assert.Equal(1, a.ItemCount("potion_s"));
        Assert.Equal(30, b.Gold);

        Trade(core, 1, 2, "ready");
        Assert.Equal(1, a.ItemCount("potion_s"));
        Trade(core, 2, 1, "ready");

        Assert.Equal(0, a.ItemCount("potion_s"));
        Assert.Equal(1, b.ItemCount("potion_s"));
        Assert.Equal(20, a.Gold);
        Assert.Equal(10, b.Gold);
        Assert.Null(core.BuildSnapshot(1).Trade);
    }

    [Fact]
    public void Trade_ExecutionFailureResetsConsentInsteadOfCrashing()
    {
        var core = TwoPlayers(out var a, out _);
        a.AddItem("potion_s", 1);

        Trade(core, 1, 2, "request");
        Trade(core, 2, 1, "accept");
        Trade(core, 1, 2, "add", "potion_s", 1);   // сброс
        Trade(core, 1, 2, "accept");
        Trade(core, 2, 1, "accept");

        // Предмет «пропал» между подтверждением и исполнением.
        Assert.True(a.RemoveItem("potion_s", 1));

        Trade(core, 1, 2, "ready");
        Trade(core, 2, 1, "ready");

        var stillOpen = core.BuildSnapshot(1).Trade!;
        Assert.NotNull(stillOpen);
        Assert.Empty(stillOpen.Ready);
        Assert.Empty(stillOpen.Accepted);
        Assert.Contains(core.Events, e => e.Contains("Обмен не удался"));
        Assert.Equal(0, core.Players[2].ItemCount("potion_s"));
    }

    [Fact]
    public void Trade_RequiresPartnerWithinOneTile()
    {
        var core = TwoPlayers(out var a, out var b);
        a.X = 1;
        a.Y = 1;
        b.X = 10;
        b.Y = 10;

        Trade(core, 1, 2, "request");

        Assert.Null(core.BuildSnapshot(1).Trade);
        Assert.Contains(core.Events, e => e.Contains("Слишком далеко"));
    }

    [Fact]
    public void Trade_AcceptMustMatchRequestedPartner()
    {
        var core = TwoPlayers(out var a, out var b);
        core.AddPlayer(3, "warrior");
        var c = core.Players[3];
        // Все трое рядом — проверяем именно совпадение цели заявки.
        a.X = 5; a.Y = 5;
        b.X = 5; b.Y = 6;
        c.X = 6; c.Y = 5;

        Trade(core, 1, 2, "request");
        // Третий игрок пытается «принять» чужую заявку.
        Trade(core, 3, 1, "accept");
        Assert.Single(core.BuildSnapshot(1).Trade!.Accepted);

        // Настоящий партнёр принимает — сделка готова к обмену.
        Trade(core, 2, 1, "accept");
        Assert.Equal(2, core.BuildSnapshot(1).Trade!.Accepted.Count);
    }

    // ── MP-лавки и торговец подземелья ──

    [Fact]
    public void MpShop_WithoutNearbyNpcReportsReason()
    {
        var core = new GameCore();
        var p = core.AddPlayer(1, "warrior");
        MoveAwayFromNpcs(core, p);

        core.ProcessInput(1, new ClientMsg { Type = "input", BuyIdx = 0 });
        Assert.Contains(core.Events, e => e.Contains("Лавка не рядом"));

        core.ProcessInput(1, new ClientMsg { Type = "input", SellIdx = 0 });
        Assert.Contains(core.Events, e => e.Contains("Лавка не рядом"));
    }

    [Fact]
    public void MpDungeonMerchant_RerollAndBuyUseFloorStock()
    {
        var core = new GameCore();
        var p = core.AddPlayer(1, "warrior");
        EnterDungeon(core, 1, 3);

        Assert.Equal("dungeon", core.WorldMode);
        Assert.Equal(3, core.Depth);
        Assert.NotNull(core.CurrentMap.MerchantStock);
        Assert.Contains(core.CurrentMap.Monsters,
            m => m.IsNpc && m.NpcType == "merchant");

        var merchant = core.CurrentMap.Monsters
            .First(m => m.IsNpc && m.NpcType == "merchant");
        p.X = merchant.X;
        p.Y = merchant.Y;

        string Signature() => string.Join("|",
            core.CurrentMap.MerchantStock!.Select(e => $"{e.Key}:{e.Price}"));
        string before = Signature();
        p.Gold = 10_000;
        int price = Config.RerollPrice(3);

        core.ProcessInput(1, new ClientMsg { Type = "input", Reroll = true });

        Assert.Equal(10_000 - price, p.Gold);
        Assert.Equal(1, core.CurrentMap.MerchantReroll);
        Assert.NotEqual(before, Signature());
        Assert.Contains(core.Events, e => e.Contains("Ассортимент обновлён"));

        var stock = core.CurrentMap.MerchantStock!;
        var first = stock[0];
        int buyPrice = ShopSystem.BuyPrice(p, first);
        int goldBefore = p.Gold;

        core.ProcessInput(1, new ClientMsg { Type = "input", BuyIdx = 0 });

        Assert.Equal(goldBefore - buyPrice, p.Gold);
        Assert.Equal(1, p.ItemCount(first.Key));
        var snap = core.BuildSnapshot(1);
        Assert.Equal(stock.Count, snap.MerchantStock.Count);
        Assert.True(snap.MerchantStock[0].Sold);

        // Повторная покупка того же места — сообщение, а не молчаливый no-op.
        core.ProcessInput(1, new ClientMsg { Type = "input", BuyIdx = 0 });
        Assert.Equal(goldBefore - buyPrice, p.Gold);
        Assert.Contains(core.Events, e => e.Contains("Уже продано"));

        // Продажа купленного возвращает золото по ItemData.SellPrice.
        int sellIdx = p.InventoryStacks()
            .FindIndex(s => s.Key == first.Key);
        Assert.True(sellIdx >= 0);
        int sellPrice = ItemData.SellPrice(first.Key);
        core.ProcessInput(1, new ClientMsg { Type = "input", SellIdx = sellIdx });
        Assert.Equal(0, p.ItemCount(first.Key));
        Assert.Equal(goldBefore - buyPrice + sellPrice, p.Gold);
    }

    [Fact]
    public void MpDungeonMerchant_RerollRequiresMerchantAndGold()
    {
        var core = new GameCore();
        var p = core.AddPlayer(1, "warrior");
        EnterDungeon(core, 1, 3);

        var merchant = core.CurrentMap.Monsters
            .First(m => m.IsNpc && m.NpcType == "merchant");
        MoveAwayFromNpcs(core, p);
        // Гарантируем, что мы действительно не рядом с торговцем.
        Assert.True(
            Math.Max(Math.Abs(p.X - merchant.X), Math.Abs(p.Y - merchant.Y)) > 1,
            "игрок должен оказаться вне радиуса торговца");

        int gold = p.Gold;
        core.ProcessInput(1, new ClientMsg { Type = "input", Reroll = true });
        Assert.Equal(gold, p.Gold);
        Assert.Contains(core.Events, e => e.Contains("Торговец не рядом"));

        // Рядом, но без денег — сток и золото не меняются.
        p.X = merchant.X;
        p.Y = merchant.Y;
        p.Gold = 0;
        core.ProcessInput(1, new ClientMsg { Type = "input", Reroll = true });
        Assert.Equal(0, p.Gold);
        Assert.Equal(0, core.CurrentMap.MerchantReroll);
        Assert.Contains(core.Events, e => e.Contains("Недостаточно золота"));
    }
}
