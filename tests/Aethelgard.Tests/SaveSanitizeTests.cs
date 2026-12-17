using System.Collections.Generic;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Systems;
using Aethelgard.World;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// Битые и подделанные сейвы не должны крашить игру: мусорный JSON не
/// десериализуется, ApplyLoad клампит значения и фильтрует неизвестные
/// предметы (SanitizePlayerData).
/// </summary>
public class SaveSanitizeTests
{
    [Fact]
    public void Deserialize_BrokenJson_Throws()
    {
        Assert.ThrowsAny<Exception>(() => SaveSystem.Deserialize("{not json at all"));
        Assert.ThrowsAny<Exception>(() => SaveSystem.Deserialize(""));
    }

    [Fact]
    public void ApplyLoad_ClampsBrokenValues_AndFiltersUnknownItems()
    {
        var game = new GameController();
        game.NewGame("warrior");

        var data = new SaveSystem.SaveData
        {
            Player = new SaveSystem.PlayerData
            {
                Level = 500,             // → клампится к 200
                Gold = -50,              // → 0
                Hp = 99999, MaxHp = 30,  // → 30
                Mana = -5,               // → 0
                X = -100, Y = -100,      // → внутрь карты
                Inventory = new Dictionary<string, int>
                {
                    ["totally_unknown_item"] = 5,   // → отфильтрован
                    ["potion_s"] = 3,               // → остаётся
                },
                // Hotbar/CraftLevels/LearnedNodes = null → пустые коллекции
            },
            World = new SaveSystem.WorldData { Mode = "overworld" },
            Quests = new SaveSystem.QuestDataSave(),
        };

        var json = SaveSystem.Serialize(data);
        var loaded = SaveSystem.Deserialize(json);
        Assert.NotNull(loaded);
        Assert.True(SaveSystem.ApplyLoad(game, loaded!));

        var p = game.Player;
        Assert.Equal(200, p.Level);
        Assert.Equal(0, p.Gold);
        // Recalc после загрузки восстанавливает HP/MP до максимумов —
        // важно лишь отсутствие отрицательных значений
        Assert.True(p.Hp >= 0 && p.Hp <= p.MaxHp);
        Assert.True(p.Mana >= 0 && p.Mana <= p.MaxMana);
        Assert.InRange(p.X, 1, game.CurrentMap.W - 2);
        Assert.InRange(p.Y, 1, game.CurrentMap.H - 2);
        Assert.False(p.Inventory.ContainsKey("totally_unknown_item"));
        Assert.Equal(3, p.Inventory.GetValueOrDefault("potion_s"));
    }

    [Fact]
    public void ApplyLoad_KeepsDepthsBeyondStoryMaxDepth()
    {
        var game = new GameController();
        game.NewGame("warrior");

        var data = new SaveSystem.SaveData
        {
            Player = new SaveSystem.PlayerData { ClassKey = "warrior" },
            World = new SaveSystem.WorldData { Mode = "dungeon", Depth = 24 },
            Quests = new SaveSystem.QuestDataSave(),
        };
        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(data));
        Assert.NotNull(loaded);
        Assert.True(SaveSystem.ApplyLoad(game, loaded!));

        // Раньше Math.Clamp(..., 1, MaxDepth) откатывал сейв на 20-й этаж.
        Assert.Equal("dungeon", game.WorldMode);
        Assert.Equal(24, game.Depth);
        Assert.NotNull(game.Dungeon);
        Assert.Equal(24, game.Dungeon!.Depth);
    }

    /// <summary>
    /// Путь классов (навыки предшественников) переживает сохранение и
    /// загрузку; путь, не заканчивающийся текущим классом, и null —
    /// восстанавливаются из класса, а не дают чужие навыки.
    /// </summary>
    [Theory]
    [InlineData("ok")]          // честный путь Т3 — сохраняется как есть
    [InlineData("stale")]       // путь от другого класса — пересобирается
    [InlineData("empty")]       // старый сейв без пути
    [InlineData("null")]
    [InlineData("unknown")]     // неизвестный класс → воин, путь чужой
    public void ApplyLoad_ClassPath_IsRestoredFromCurrentClass(string mode)
    {
        var game = new GameController();
        game.NewGame("paladin");
        var expected = ClassData.DefaultClassPath("paladin");   // воин → щитоносец → паладин
        Assert.Equal(3, expected.Count);
        Assert.Equal("paladin", expected[^1]);

        var player = new SaveSystem.PlayerData { ClassKey = "paladin", ClassTier = 3 };
        var path = new List<string>(expected);
        switch (mode)
        {
            case "stale": path = new List<string> { "mage", "elements", "fire_mage" }; break;
            case "empty": path = new List<string>(); break;
            case "null": path = null!; break;
            case "unknown":
                player.ClassKey = "no_such_class"; player.ClassTier = 3;
                expected = ClassData.DefaultClassPath("warrior");
                path = new List<string>(expected);
                break;
        }
        player.ClassPath = path;

        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(new SaveSystem.SaveData
        {
            Player = player,
            World = new SaveSystem.WorldData { Mode = "overworld" },
            Quests = new SaveSystem.QuestDataSave(),
        }));
        Assert.NotNull(loaded);
        Assert.True(SaveSystem.ApplyLoad(game, loaded!));

        var p = game.Player;
        Assert.Equal(expected, p.ClassPath);
        Assert.Equal(expected[^1], p.ClassKey);
        // навыки всех классов пути — и никаких чужих
        Assert.Equal(expected.SelectMany(k => ClassData.Get(k)!.ActiveSkills).Select(s => s.Key),
            p.ActiveSkills().Select(s => s.Key));
    }
}
