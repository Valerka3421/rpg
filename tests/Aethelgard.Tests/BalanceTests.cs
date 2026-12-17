using System;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Systems;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// Инварианты баланса XP и вех классов. Игра выросла из «туннеля» в 20
/// этажей в мир с «Глубинами» и будущими зонами: кривая уровней и вехи
/// классов должны оставаться предсказуемыми при расширении контента.
/// </summary>
public class BalanceTests
{
    private static int LevelFor(long xp)
    {
        int level = 1;
        long need = Config.XpToNext(level);
        while (xp >= need && level < Config.XpLevelGuard)
        {
            xp -= need;
            level++;
            need = Config.XpToNext(level);
        }
        return level;
    }

    /// <summary>
    /// XP за зачистку одного этажа при текущем спавне DungeonGen:
    /// min(15, 4+depth) мобов из пула MinDepth≤depth + босс, если он есть.
    /// Награда считается через MonsterData.ScaleXp — то же, что в игре.
    /// </summary>
    private static long FloorXp(int depth)
    {
        var pool = MonsterData.All.Values
            .Where(d => !d.OverworldOnly && !d.Boss && d.MinDepth <= depth)
            .ToList();
        double avg = pool.Count > 0
            ? pool.Average(d => MonsterData.ScaleXp(d.Xp, depth))
            : 0;
        int count = Math.Min(15, 4 + depth);
        double xp = avg * count;
        var bossKey = MonsterData.BossKeyForDepth(depth);
        if (bossKey != null && MonsterData.Get(bossKey) is { } boss)
            xp += MonsterData.ScaleXp(boss.Xp, depth);
        return (long)Math.Round(xp);
    }

    private static long CumulativeXp(int lastFloor)
    {
        long sum = 0;
        for (int d = 1; d <= lastFloor; d++) sum += FloorXp(d);
        return sum;
    }

    // ── Кривая уровней ──

    [Fact]
    public void XpCurve_IsStrictlyIncreasing()
    {
        for (int level = 1; level < 60; level++)
            Assert.True(Config.XpToNext(level + 1) > Config.XpToNext(level),
                $"XpToNext({level + 1}) должен быть больше XpToNext({level})");
    }

    [Fact]
    public void MainLine_HitsClassTierMilestones()
    {
        // Первое повышение (5) достижимо к 5-му этажу — сразу после
        // первого босса.
        Assert.True(LevelFor(CumulativeXp(5)) >= 5,
            "к 5-му этажу игрок должен дотягивать до первого повышения класса");

        // Второе (15) — к 15-му этажу, до босса вампира.
        Assert.True(LevelFor(CumulativeXp(15)) >= 15,
            "к 15-му этажу игрок должен дотягивать до второго повышения класса");

        // Финал сюжетного подземелья — в целевом коридоре 19..22.
        int endLevel = LevelFor(CumulativeXp(Config.MaxDepth));
        Assert.InRange(endLevel, 19, 22);
    }

    [Fact]
    public void Depths_ReachReservedTierMilestone()
    {
        // Зарезервированная веха 30 должна быть достижима к 30-му этажу
        // «Глубин», иначе она бессмысленна (глубина ≈ уровень).
        long xp = CumulativeXp(Config.MaxDepth);
        for (int depth = Config.MaxDepth + 1; depth <= 30; depth++)
            xp += FloorXp(depth);

        Assert.True(LevelFor(xp) >= 30,
            $"к 30-му этажу «Глубин» ожидается минимум L30 (сейчас L{LevelFor(xp)})");
    }

    [Fact]
    public void Depths_LevelTracksDepth()
    {
        // Золотое правило песочницы: уровень не должен обгонять глубину
        // больше чем на пару уровней, иначе новая добыча «Глубин» устаревает
        // ещё до того, как игрок её увидит. Проверяем ключевые вехи.
        Assert.InRange(LevelFor(CumulativeXp(25)), 24, 26);
        Assert.InRange(LevelFor(CumulativeXp(30)), 29, 31);
    }

    // ── Вехи классов ──

    [Fact]
    public void ClassTierLevels_AreStrictlyIncreasing()
    {
        var levels = ClassData.ClassChangeLevels;
        Assert.True(levels.Length >= 2);
        Assert.Equal(5, levels[0]);
        Assert.Equal(15, levels[1]);
        for (int i = 1; i < levels.Length; i++)
            Assert.True(levels[i] > levels[i - 1],
                "уровни повышения класса должны строго возрастать");
    }

    [Fact]
    public void ClassTierLevels_CoverAllClassTiers()
    {
        int maxTier = ClassDefs.All.Values.Max(c => c.Tier);
        Assert.True(ClassData.ClassChangeLevels.Length >= maxTier - 1,
            "для каждого существующего тира класса должен быть уровень повышения");

        foreach (var cls in ClassDefs.All.Values.Where(c => c.Next.Length > 0))
            Assert.True(cls.Tier - 1 < ClassData.ClassChangeLevels.Length,
                $"ветка '{cls.Key}' (тир {cls.Tier}) не имеет уровня повышения");
    }

    [Fact]
    public void Promotion_Tier3_RequiresItsOwnTier2()
    {
        // В любой ветке Т3 нельзя получить ни из Т1, ни из чужого Т2 —
        // только из своего родителя, и только на своём уровне.
        foreach (var rootKey in new[] { "warrior", "mage", "rogue", "artisan" })
        {
            var root = ClassData.Get(rootKey)!;
            foreach (var k2 in root.Next)
            {
                var t2 = ClassData.Get(k2)!;
                foreach (var k3 in t2.Next)
                {
                    var direct = new Player(rootKey) { Level = 100 };
                    Assert.DoesNotContain(k3, ClassData.AvailablePromotions(direct));
                    Assert.False(ClassData.Promote(direct, k3), $"{rootKey} -> {k3} в обход {k2}");

                    // чужой Т2 (другая ветка того же корня) тоже не даёт этот Т3
                    var other = root.Next.FirstOrDefault(x => x != k2);
                    if (other != null)
                    {
                        var stranger = new Player(other) { Level = 100, ClassChanges = 1 };
                        Assert.False(ClassData.Promote(stranger, k3), $"{other} -> {k3}");
                    }

                    // свой Т2 — да
                    var own = new Player(k2) { Level = 15, ClassChanges = 1 };
                    Assert.True(ClassData.Promote(own, k3), $"{k2} -> {k3}");
                    Assert.Equal(k3, own.ClassKey);
                }
            }
        }
    }

    [Fact]
    public void Promotion_UnlocksAtTierMilestones()
    {
        var p = new Player("warrior");

        p.Level = 4;
        Assert.Empty(ClassData.AvailablePromotions(p));

        p.Level = 5;
        Assert.Contains("squire", ClassData.AvailablePromotions(p));
        Assert.True(ClassData.Promote(p, "squire"));
        Assert.Equal(1, p.ClassChanges);

        p.Level = 14;
        Assert.Empty(ClassData.AvailablePromotions(p));

        p.Level = 15;
        Assert.Contains("knight", ClassData.AvailablePromotions(p));
        Assert.True(ClassData.Promote(p, "knight"));
        Assert.Equal(2, p.ClassChanges);

        // Тир 3 — последний в данных: зарезервированная веха 30 не должна
        // предлагать несуществующее повышение.
        p.Level = 30;
        Assert.Empty(ClassData.AvailablePromotions(p));
    }

    // ── XP в «Глубинах» ──

    [Fact]
    public void DepthsXp_GrowsWithDepthButStaysFlatThroughStory()
    {
        Assert.Equal(6, MonsterData.ScaleXp(6, 1));
        Assert.Equal(6, MonsterData.ScaleXp(6, Config.MaxDepth));
        Assert.True(MonsterData.ScaleXp(6, Config.MaxDepth + 1) > 6);
        // +12% за этаж: на 10 этажей глубже — ×2.2.
        Assert.Equal(13, MonsterData.ScaleXp(6, Config.MaxDepth + 10));

        Assert.True(
            MonsterData.CreateEntity("goblin", Config.MaxDepth + 10).XpValue >
            MonsterData.CreateEntity("goblin", Config.MaxDepth).XpValue);
    }

    [Fact]
    public void DepthsXp_IsAnchoredToDepthNotPartyLevel()
    {
        int baseXp = MonsterData.Get("goblin")!.Xp;
        var normal = MonsterData.CreateEntity("goblin", 10);
        var overLeveled = MonsterData.CreateEntity("goblin", 10, avgPlayerLevel: 60);

        // Награда не растёт от уровня группы — иначе перекачка фармила бы
        // мелкие этажи лучше глубоких.
        Assert.Equal(baseXp, normal.XpValue);
        Assert.Equal(baseXp, overLeveled.XpValue);
        // Но статы от уровня группы растут — тест действительно проверяет
        // расхождение между EffectiveLevel и наградой.
        Assert.True(overLeveled.Atk > normal.Atk);
    }

    // ── Доска квестов в «Глубинах» ──

    [Fact]
    public void QuestDepthBonus_KicksInOnlyBeyondStory()
    {
        Assert.Equal(0, QuestData.DepthXpBonus(0));
        Assert.Equal(0, QuestData.DepthXpBonus(Config.MaxDepth));
        Assert.Equal(Config.DeepQuestXpPerFloor, QuestData.DepthXpBonus(Config.MaxDepth + 1));
        Assert.Equal((45 - Config.MaxDepth) * Config.DeepQuestXpPerFloor,
            QuestData.DepthXpBonus(45));
    }

    [Fact]
    public void Contracts_PayDepthBonusOnlyBeyondStory()
    {
        var log = new QuestLog();
        for (int i = 0; i < 30; i++)
        {
            var shallow = log.RollContract(Config.MaxDepth);
            Assert.Equal(30 + shallow.Count * 10 + Config.MaxDepth * 4, shallow.Gold);
            Assert.Equal(25 + shallow.Count * 6 + Config.MaxDepth * 2, shallow.Xp);

            var deep = log.RollContract(30);
            Assert.Equal(30 + deep.Count * 10 + 30 * 4, deep.Gold);
            Assert.Equal(25 + deep.Count * 6 + 30 * 2
                + QuestData.DepthXpBonus(30), deep.Xp);
        }
    }

    [Fact]
    public void BoardQuests_SupportDepthsBeyondStory()
    {
        var quests = QuestData.GenerateBoardQuests(25, 29, 3, baseSeed: 424242);

        Assert.Equal(3, quests.Count);
        Assert.All(quests, q => Assert.Equal(25, q.DepthMin));
        Assert.All(quests, q => Assert.Equal(29, q.DepthMax));
        // Старый кламп dmax=20 вернул бы DepthMax=20 (и диапазон dmin>dmax).
        Assert.All(quests, q => Assert.True(q.DepthMax > Config.MaxDepth));
        Assert.Equal(quests.Count, quests.Select(q => q.Key).Distinct().Count());
    }

    [Fact]
    public void BoardQuests_RegularKillsExcludeBosses()
    {
        var bossGlyphs = MonsterData.All.Values.Where(m => m.Boss)
            .Select(m => m.Ch).ToHashSet();

        foreach (int seed in Enumerable.Range(1, 100))
            foreach (var q in QuestData.GenerateBoardQuests(25, 29, 3, seed))
            {
                if (q.Type != "kill" || q.Name.StartsWith("Охота:")) continue;
                Assert.DoesNotContain(q.Target, bossGlyphs);
            }
    }

    [Fact]
    public void BoardQuests_OfferDepthsBossHunts()
    {
        var bossGlyphs = MonsterData.All.Values.Where(m => m.Boss)
            .Select(m => m.Ch).ToHashSet();

        foreach (int seed in Enumerable.Range(1, 300))
        {
            var boss = QuestData.GenerateBoardQuests(25, 29, 3, seed)
                .FirstOrDefault(q => q.Name.StartsWith("Охота:"));

            if (boss == null) continue;

            Assert.Contains(boss.Target, bossGlyphs);
            Assert.Equal(25, boss.DepthMin);
            Assert.Contains("глубина 25", boss.Desc);
            // 100 + 25*10 + бонус за 5 этажей глубже сюжетки.
            Assert.Equal(100 + 25 * 10 + QuestData.DepthXpBonus(25), boss.RewardXp);
            return;
        }

        Assert.Fail("доска на 25-м этаже должна уметь выдавать охоту на босса Глубин");
    }
}
