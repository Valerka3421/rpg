using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    /// Save/load system — JSON serialization with versioned slots.
    /// Ported from Python core/save.py (SAVE_VERSION = 8).
    ///
    /// Format: JSON file with:
    /// - version: 8
    /// - player: stats, inventory, equipment, class, level, position, mana,
    ///   perks, blueprints, hotbar, xp_next (пересчитывается при загрузке)
    /// - world: mode, depth, location
    /// - floors: кэш этажей подземелья (тайлы строками цифр, монстры, предметы,
    ///   harvestables, казна, запертые двери)
    /// - quests: полный журнал (available/active/completed/turned_in)
    /// - timestamp
    ///
    /// Атомарная запись через .tmp + File.Replace (как в Python os.replace)
    /// с резервной копией .bak; checksum (SHA-256 без ключа) ловит порчу,
    /// но не подделку. Save slots: 1-3, stored in Config.DataDir/saves.
    /// </summary>
    public static class SaveSystem
    {
        public const int SaveVersion = Config.SaveVersion;  // 8
        /// <summary>Жёсткий лимит размера сейва: защита от OOM при загрузке.</summary>
        public const int MaxSaveBytes = 16 * 1024 * 1024;
        public static readonly string SaveDir = Path.Combine(
            Config.DataDir, "saves");
    
        /// <summary>
        /// Единые опции сериализации. Свойства (а не поля) выбраны осознанно:
        /// System.Text.Json по умолчанию игнорирует public-поля, из-за чего
        /// сейвы раньше сохранялись как пустые объекты.
        /// </summary>
        public static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
    
        /// <summary>Последняя ошибка Save/Load (для UI и тестов).</summary>
        public static string? LastError { get; private set; }
    
        public sealed class SaveData
        {
            public int Version { get; set; } = SaveVersion;
            public DateTime Timestamp { get; set; }
            /// <summary>SHA-256 конверта. Пусто у старых сейвов (v8-).</summary>
            public string? Checksum { get; set; }
            public PlayerData Player { get; set; } = new();
            public WorldData World { get; set; } = new();
            public QuestDataSave Quests { get; set; } = new();
            public List<FloorData> Floors { get; set; } = new();
        }
    
        public sealed class PlayerData
        {
            public int X { get; set; }
            public int Y { get; set; }
            public int Hp { get; set; }
            public int MaxHp { get; set; }
            public int Mana { get; set; }
            public int MaxMana { get; set; }
            public int Level { get; set; }
            public int Xp { get; set; }
            public int XpNext { get; set; }
            public int FreePoints { get; set; }
            public int Gold { get; set; }
            public int Str { get; set; }
            public int Agi { get; set; }
            public int Vit { get; set; }
            public int Luk { get; set; }
            public int DfStat { get; set; }
            public int IntStat { get; set; }
            public string ClassKey { get; set; } = "warrior";
            public string ClassName { get; set; } = "Warrior";
            public int ClassTier { get; set; } = 1;
            public string ClassBase { get; set; } = "warrior";
            public int ClassChanges { get; set; }
            public List<string> ClassPath { get; set; } = new();
            public string? Weapon { get; set; }
            public string? Armor { get; set; }
            public string? Head { get; set; }
            public string? Legs { get; set; }
            public string? Boots { get; set; }
            // Совместимость со старыми именами слотов (helmet/leggings)
            public string? Helmet { get => Head; set => Head = value; }
            public string? Leggings { get => Legs; set => Legs = value; }
            public Dictionary<string, int> Inventory { get; set; } = new();
            public bool DoubleStrike { get; set; }
            public bool Regen { get; set; }
            public bool Vampire { get; set; }
            public bool Thorns { get; set; }
            public bool Greedy { get; set; }
            public int SkillPoints { get; set; }
            public int StepCounter { get; set; }
            public List<string> LearnedNodes { get; set; } = new();
            public List<string> Blueprints { get; set; } = new();
            public List<string?> Hotbar { get; set; } = new();
            public Dictionary<string, int> CraftLevels { get; set; } = new();
            public Dictionary<string, int> CraftXp { get; set; } = new();
            // Выученные узлы ремесленных веток («<ветка>:<индекс>»);
            // дефолт — пустой список, старые сейвы без поля читаются как раньше
            public List<string> CraftNodes { get; set; } = new();
            public Dictionary<string, int> Statuses { get; set; } = new();
            // Трофеи/титулы/репутация: дефолты (0/пусто) — старые сейвы
            // без этих полей читаются как раньше, ничего не ломается.
            public int Trophies { get; set; }
            public List<string> BossTrophies { get; set; } = new();
            public string Title { get; set; } = "";
            public int GoblinRep { get; set; }
            // Прочитанные книги атрибутов («str»→N): эскалация цены и убывающая польза; дефолт пусто — старые сейвы читаются.
            public Dictionary<string, int>? BookStatsRead { get; set; } = new();
            // Бестиарий (вид→убито): дефолт пусто — старые сейвы читаются как раньше.
            public Dictionary<string, int>? BestiaryKills { get; set; } = new();
            // Шрамы (смерть с последствиями): дефолт 0 — старые сейвы
            // без этого поля читаются как раньше.
            public int Scar { get; set; }
            /// <summary>UTC-тики последней смерти (бонус выживания).</summary>
            public long LastDeathUtcTicks { get; set; }
            // Трофейная лавка старейшины: косметика и купленные слоты хотбара.
            public bool GoldGlyph { get; set; }
            public int QuickbarExtra { get; set; }
        }
    
        public sealed class WorldData
        {
            public string Mode { get; set; } = "overworld";
            public int Depth { get; set; }
            public string? Location { get; set; }
            /// <summary>Время суток 0..24 (Config.TimeOfDay).</summary>
            public float TimeOfDay { get; set; } = 9f;
            /// <summary>Погода: 0 Clear, 1 Rain, 2 Fog.</summary>
            public int Weather { get; set; }
            /// <summary>Оставшееся время до следующей смены погоды.</summary>
            public float WeatherTimer { get; set; } = 180f;
            // Игровые сутки (Config.TimeOfDay): дедлайны контрактов —
            // абсолютные дни; дефолт 0 — старые сейвы читаются как раньше.
            public int DaysElapsed { get; set; }
        }
    
        public sealed class QuestDataSave
        {
            public List<string> Available { get; set; } = new();
            public List<ActiveQuestSave> Active { get; set; } = new();
            public List<string> Completed { get; set; } = new();
            public List<string> TurnedIn { get; set; } = new();
            // Дата выдачи ежедневных квестов (UTC). Пусто — сбросить при загрузке.
            public DateTime DailyDate { get; set; }
            // Контракты ремесленника (пул 3, ротация при сдаче/просрочке).
            public List<ContractSave> Contracts { get; set; } = new();
        }
    
        public sealed class ActiveQuestSave
        {
            public string Key { get; set; } = "";
            public int Progress { get; set; }
            public int Count { get; set; }
            public bool Generated { get; set; }
            public string Type { get; set; } = "";
            public string Target { get; set; } = "";
            public string Name { get; set; } = "";
            public string Desc { get; set; } = "";
            public int RewardGold { get; set; }
            public int RewardXp { get; set; }
        }
    
        /// <summary>Сериализованный этаж подземелья (parity с dungeon_to_dict).</summary>
        public sealed class FloorData
        {
            public int Depth { get; set; }
            public int W { get; set; }
            public int H { get; set; }
            public List<string> Tiles { get; set; } = new();          // строки цифр по y
            public List<RoomSave> Rooms { get; set; } = new();
            public List<MonsterSave> Monsters { get; set; } = new();
            public List<ItemSave> Items { get; set; } = new();
            public PointSave? StairsPos { get; set; }
            public List<HarvestSave> Harvestables { get; set; } = new();
            public PointSave? TreasuryPos { get; set; }
            public List<PointSave> BossDoorCells { get; set; } = new();
            public List<ChestLootSave> ChestLoot { get; set; } = new();
            public List<ShopEntrySave> MerchantStock { get; set; } = new();
            public int MerchantReroll { get; set; }
            public List<TransitionSave> Transitions { get; set; } = new();
            public List<PointSave> BarrierTiles { get; set; } = new();
            public List<PointSave> Explored { get; set; } = new();
            public string? LocationKey { get; set; }
        }
    
        /// <summary>Переход между картами (ворота/выход локации).</summary>
        public sealed class TransitionSave
        {
            public int X { get; set; }
            public int Y { get; set; }
            public string To { get; set; } = "";
            public int EntryX { get; set; }
            public int EntryY { get; set; }
        }
    
        /// <summary>Точка на карте. Отдельный тип вместо кортежа:
        /// System.Text.Json не сериализует ValueTuple как контракт.</summary>
        public sealed class PointSave
        {
            public int X { get; set; }
            public int Y { get; set; }
        }
    
        public sealed class RoomSave
        {
            public int X { get; set; }
            public int Y { get; set; }
            public int W { get; set; }
            public int H { get; set; }
        }
    
        public sealed class MonsterSave
        {
            public int X { get; set; }
            public int Y { get; set; }
            public int Hp { get; set; }
            public int MaxHp { get; set; }
            public int Atk { get; set; }
            public int Df { get; set; }
            public string Key { get; set; } = "";
            public string Name { get; set; } = "";
            public char Ch { get; set; }
            public string Color { get; set; } = "255,255,255";
            public int XpValue { get; set; }
            public bool Boss { get; set; }
            public bool Immortal { get; set; }
            public bool IsNpc { get; set; }
            // Флаг элитки: статы ×2/золото ×3 уже в сохранённых числах, но
            // по флагу работают бонусное золото и гарантированный панцирь
            public bool Elite { get; set; }
            // Чемпион (#7): бит-флаги модификаторов + маркер усиления 0x100
            // (Entity.ChampionBoosted) — усиленные HP×1.5/имя уже в числах,
            // маркер исключает повторное умножение после загрузки. Дефолт 0.
            public int Champion { get; set; }
            public string? Ability { get; set; }
            public string? NpcType { get; set; }
            public Dictionary<string, int> Statuses { get; set; } = new();
        }
    
        public sealed class ItemSave
        {
            public int X { get; set; }
            public int Y { get; set; }
            public string Key { get; set; } = "";
        }
    
        public sealed class HarvestSave
        {
            public int X { get; set; }
            public int Y { get; set; }
            public string Kind { get; set; } = "";
            public int Hp { get; set; }
            public int MaxHp { get; set; }
            public bool Has { get; set; }
            public double ReadyAt { get; set; }
            public double SpawnedAt { get; set; }
        }
    
        public sealed class ChestLootSave
        {
            public int X { get; set; }
            public int Y { get; set; }
            public Dictionary<string, int> Loot { get; set; } = new();
        }
    
        public sealed class ShopEntrySave
        {
            public string Key { get; set; } = "";
            public int Price { get; set; }
            public bool Sold { get; set; }
            public bool Infinite { get; set; }
        }
    
        /// <summary>
        /// Save game to a slot (атомарная запись через .tmp).
        /// </summary>
        public static bool Save(GameController game, int slot)
        {
            try
            {
                Directory.CreateDirectory(SaveDir);
                var data = new SaveData
                {
                    Timestamp = DateTime.Now,
                    Player = PlayerToData(game.Player),
                    World = new WorldData
                    {
                        Mode = game.WorldMode,
                        Depth = game.Depth,
                        Location = game.CurrentMap.LocationKey,
                        TimeOfDay = Config.TimeOfDay,
                        Weather = (int)Config.Weather,
                        WeatherTimer = game.WeatherTimer,
                        DaysElapsed = game.DaysPlayed,
                    },
                    Quests = new QuestDataSave
                    {
                        Available = game.Quests.Available.ToList(),
                        Active = game.Quests.Active.Select(kv => new ActiveQuestSave
                        {
                            Key = kv.Key,
                            Progress = kv.Value.Progress,
                            Count = kv.Value.Count,
                            Generated = kv.Value.Generated,
                            Type = kv.Value.Type,
                            Target = kv.Value.Target,
                            Name = kv.Value.Name,
                            Desc = kv.Value.Desc,
                            RewardGold = kv.Value.RewardGold,
                            RewardXp = kv.Value.RewardXp,
                        }).ToList(),
                        Completed = game.Quests.Completed.ToList(),
                        TurnedIn = game.Quests.TurnedIn.ToList(),
                        DailyDate = game.Quests.DailyDate,
                        Contracts = game.Quests.Contracts.Select(c => new ContractSave
                        {
                            Item = c.Item,
                            Count = c.Count,
                            Gold = c.Gold,
                            Xp = c.Xp,
                            DeadlineDay = c.DeadlineDay,
                            Accepted = c.Accepted,
                            Seq = c.Seq,
                        }).ToList(),
                    },
                };
    
                // Все посещённые этажи подземелья: иначе после загрузки
                // терялись открытые сундуки, лут и ассортимент торговцев.
                foreach (var (depth, floor) in game.GetFloorCache().OrderBy(kv => kv.Key))
                    data.Floors.Add(FloorToData(depth, floor));
    
                // Все посещённые локации (LocationKey заполняется в FloorToData).
                foreach (var (_, map) in game.GetLocationCache().OrderBy(kv => kv.Key))
                    data.Floors.Add(FloorToData(0, map));
    
                string path = SlotPath(slot);
                data.Checksum = null;
                data.Checksum = ComputeChecksum(data);
                string json = Serialize(data);
                // Атомарная запись + бэкап предыдущего сейва (единый хелпер).
                AtomicFile.WriteAllText(path, json, keepBackup: true);
                LastError = null;
                return true;
            }
            catch (Exception ex)
            {
                LastError = $"Save slot {slot}: {ex.Message}";
                System.Diagnostics.Debug.WriteLine(LastError);
                return false;
            }
        }
    
        /// <summary>Сериализация в JSON (публичная — используется тестами).</summary>
        public static string Serialize(SaveData data) =>
            JsonSerializer.Serialize(data, JsonOptions);
    
        /// <summary>Десериализация из JSON с проверкой версии.</summary>
        public static SaveData? Deserialize(string json)
        {
            var data = JsonSerializer.Deserialize<SaveData>(json, JsonOptions);
            if (data == null) return null;
            if (data.Version <= 0 || data.Version > SaveVersion) return null;

            // Checksum появился в v8; старые сейвы читаем без него.
            if (!string.IsNullOrEmpty(data.Checksum))
            {
                string expected = data.Checksum;
                data.Checksum = null;
                string actual = ComputeChecksum(data);
                if (!CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(expected),
                        Encoding.UTF8.GetBytes(actual)))
                    return null;
                data.Checksum = expected;
            }

            if (!Normalize(data)) return null;
            return data;
        }

        /// <summary>SHA-256 канонического JSON без поля Checksum.</summary>
        public static string ComputeChecksum(SaveData data)
        {
            string? saved = data.Checksum;
            data.Checksum = null;
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(
                    JsonSerializer.Serialize(data, JsonOptions));
                return Convert.ToBase64String(NetCompat.Sha256(bytes));
            }
            finally
            {
                data.Checksum = saved;
            }
        }

        /// <summary>
        /// Нормализация загруженного сейва: заполняет отсутствующие поля
        /// дефолтами, клампит числа и поднимает версию до текущей.
        ///
        /// Это НЕ полноценная миграция схемы: исторические форматы v1..v7
        /// в репозитории не зафиксированы, поэтому преобразовывать нечего.
        /// Если появится сохранённый старый формат — сюда добавляется
        /// пошаговая ветка `if (data.Version < N) { ...; data.Version = N; }`.
        /// </summary>
        private static bool Normalize(SaveData data)
        {
            if (data.Version > SaveVersion || data.Version <= 0) return false;
            data.Player ??= new PlayerData();
            data.World ??= new WorldData();
            data.Quests ??= new QuestDataSave();
            data.Floors ??= new List<FloorData>();
            data.Quests.Available ??= new List<string>();
            data.Quests.Active ??= new List<ActiveQuestSave>();
            data.Quests.Completed ??= new List<string>();
            data.Quests.TurnedIn ??= new List<string>();
            data.Quests.Contracts ??= new List<ContractSave>();
            data.Player.Inventory ??= new Dictionary<string, int>();
            data.Player.LearnedNodes ??= new List<string>();
            data.Player.Blueprints ??= new List<string>();
            data.Player.Hotbar ??= new List<string?>();
            data.Player.CraftLevels ??= new Dictionary<string, int>();
            data.Player.CraftXp ??= new Dictionary<string, int>();
            data.Player.CraftNodes ??= new List<string>();
            data.Player.Statuses ??= new Dictionary<string, int>();
            data.Player.BossTrophies ??= new List<string>();
            data.World.TimeOfDay = float.IsFinite(data.World.TimeOfDay)
                ? Math.Clamp(data.World.TimeOfDay, 0f, 24f) : 9f;
            data.World.Weather = Math.Clamp(data.World.Weather, 0, 2);
            data.World.WeatherTimer = float.IsFinite(data.World.WeatherTimer)
                ? Math.Clamp(data.World.WeatherTimer, 0f, 600f) : 180f;
            data.Version = SaveVersion;
            return true;
        }
    
        /// <summary>
        /// Load game from a slot. Returns null if failed.
        /// Версия новее текущей → отказ (core/save.py).
        /// </summary>
        private static SaveData? TryLoadFile(string path)
        {
            if (!File.Exists(path)) return null;
            var info = new FileInfo(path);
            if (info.Length <= 0 || info.Length > MaxSaveBytes)
            {
                LastError = $"Save file {path}: invalid size {info.Length}";
                return null;
            }
            return Deserialize(File.ReadAllText(path));
        }

        public static SaveData? Load(int slot)
        {
            try
            {
                string path = SlotPath(slot);
                SaveData? data = TryLoadFile(path);
                if (data == null && File.Exists(path + ".bak"))
                {
                    // Повреждённый основной файл: пробуем атомарный бэкап.
                    data = TryLoadFile(path + ".bak");
                    if (data != null)
                    {
                        LastError = $"Save slot {slot}: восстановлен из .bak";
                        // Возвращаем .bak на место основного файла, иначе
                        // каждый следующий запуск снова упирается в битый слот.
                        try { File.Copy(path + ".bak", path, true); }
                        catch (Exception copyEx)
                        {
                            LastError += $" (не удалось перезаписать основной файл: {copyEx.Message})";
                        }
                    }
                }
                if (data == null)
                {
                    LastError = $"Save slot {slot}: invalid or unsupported save format";
                    return null;
                }
    
                // Миграция старых версий (1–7) принимается, поля по умолчанию
                LastError = null;
                return data;
            }
            catch (Exception ex)
            {
                LastError = $"Load slot {slot}: {ex.Message}";
                System.Diagnostics.Debug.WriteLine(LastError);
                return null;
            }
        }
    
        /// <summary>
        /// Check if a save slot exists.
        /// </summary>
        public static bool SlotExists(int slot) => File.Exists(SlotPath(slot));
    
        /// <summary>
        /// Get slot info (level, class, timestamp) without full load.
        /// </summary>
        public static (int Level, string Class, DateTime Timestamp)? SlotInfo(int slot)
        {
            var data = Load(slot);
            if (data == null) return null;
            return (data.Player.Level, data.Player.ClassName, data.Timestamp);
        }
    
        /// <summary>Подробная инфа слота для меню (parity core/save.py:save_slot_info).</summary>
        public sealed record SlotInfoEx(int Level, string ClassKey, string Class,
            DateTime Timestamp, string WorldMode, int Depth, int Gold);
    
        public static SlotInfoEx? SlotInfoFull(int slot)
        {
            var data = Load(slot);
            if (data == null) return null;
            return new SlotInfoEx(data.Player.Level, data.Player.ClassKey,
                data.Player.ClassName, data.Timestamp, data.World.Mode,
                data.World.Depth, data.Player.Gold);
        }
    
        /// <summary>
        /// Delete a save slot.
        /// </summary>
        public static bool DeleteSlot(int slot)
        {
            try
            {
                string path = SlotPath(slot);
                bool removed = false;
                foreach (string candidate in new[] { path, path + ".bak", path + ".tmp" })
                {
                    if (!File.Exists(candidate)) continue;
                    File.Delete(candidate);
                    removed = true;
                }
                return removed;
            }
            catch
            {
                return false;
            }
        }
    
        /// <summary>
        /// Apply loaded save data to the game.
        /// </summary>
        public static bool ApplyLoad(GameController game, SaveData data)
        {
            try
            {
                // Кэши локаций/этажей и transient-UI прошлой игры не должны
                // смешиваться с загружаемым миром (второй load в процессе).
                game.ResetTransientState();
                // Битый/подделанный сейв не должен крашить игру или ломать
                // мир: сначала приводим данные к допустимым значениям
                // (SanitizePlayerData потеряли при переносе в ядро — тест
                // SaveSanitizeTests ловит возвращение).
                var p = game.Player;
                var pd = data.Player;
                SanitizePlayerData(pd);
                p.X = pd.X; p.Y = pd.Y;
                p.Hp = pd.Hp; p.MaxHp = pd.MaxHp;
                p.Mana = pd.Mana; p.MaxMana = pd.MaxMana;
                p.Level = pd.Level; p.Xp = pd.Xp;
                // xp_next пересчитывается при загрузке (чинит старую кривую XP)
                p.XpNext = Config.XpToNext(Math.Max(1, pd.Level));
                p.FreePoints = pd.FreePoints; p.Gold = pd.Gold;
                p.Str = pd.Str; p.Agi = pd.Agi; p.Vit = pd.Vit;
                p.Luk = pd.Luk; p.DfStat = pd.DfStat; p.IntStat = pd.IntStat;
                p.ClassKey = pd.ClassKey; p.ClassName = pd.ClassName;
                game.RunStart = DateTime.Now;   // статистика забега начинается заново
                p.ClassTier = pd.ClassTier;
                p.ClassBase = string.IsNullOrEmpty(pd.ClassBase) ? pd.ClassKey : pd.ClassBase;
                p.ClassChanges = pd.ClassChanges;
                // путь классов сверен с текущим классом в SanitizePlayerData
                p.ClassPath = new List<string>(pd.ClassPath);
                p.Weapon = pd.Weapon; p.Armor = pd.Armor;
                p.Head = pd.Head ?? pd.Helmet; p.Legs = pd.Legs ?? pd.Leggings;
                p.Boots = pd.Boots;
                p.Inventory = new Dictionary<string, int>(pd.Inventory);
                p.DoubleStrike = pd.DoubleStrike; p.Regen = pd.Regen;
                p.Vampire = pd.Vampire; p.Thorns = pd.Thorns; p.Greedy = pd.Greedy;
                p.SkillPoints = pd.SkillPoints;
                p.StepCounter = pd.StepCounter;
                // Миграция старых сейвов: легаси-ключи узлов «w_0..w_11»/
                // «m_*»/«r_*»/«a_*» → «<archetype>:<idx>»; неизвестные ключи
                // выбрасываются, за каждый выброшенный легаси-ключ — +1 очко.
                var (migratedNodes, migratedRefund) = MigrateLearnedNodes(pd.LearnedNodes);
                p.LearnedNodes = new HashSet<string>(migratedNodes);
                p.SkillPoints += migratedRefund;
                p.Blueprints = new HashSet<string>(pd.Blueprints);
                for (int i = 0; i < pd.Hotbar.Count && i < p.Quickbar.Length; i++)
                    p.Quickbar[i] = pd.Hotbar[i];
                p.CraftLevels = new Dictionary<string, int>(pd.CraftLevels);
                p.CraftXp = new Dictionary<string, int>(pd.CraftXp);
                p.CraftNodes = new HashSet<string>(pd.CraftNodes ?? new List<string>());
                p.Statuses = new Dictionary<string, int>(pd.Statuses);
                p.Trophies = pd.Trophies;
                p.BossTrophies = new HashSet<string>(pd.BossTrophies);
                p.Title = pd.Title ?? "";
                p.GoblinRep = pd.GoblinRep;
                p.BookStatsRead = pd.BookStatsRead ?? new Dictionary<string, int>();
                p.BestiaryKills = pd.BestiaryKills ?? new Dictionary<string, int>();
                p.Scar = pd.Scar;
                p.LastDeathUtcTicks = pd.LastDeathUtcTicks;
                p.GoldGlyph = pd.GoldGlyph;
                p.QuickbarExtra = Math.Clamp(pd.QuickbarExtra, 0, Player.QuickbarExtraMax);
                p.Recalc();
                // HP/мана не больше пересчитанных максимумов и не меньше нуля
                p.Hp = Math.Clamp(p.Hp, 0, Math.Max(1, p.MaxHp));
                p.Mana = Math.Clamp(p.Mana, 0, Math.Max(0, p.MaxMana));
                // Игровые сутки: дедлайны контрактов — абсолютные дни.
                game.DaysPlayed = Math.Max(1, data.World.DaysElapsed);
                game.RestoreClock(data.World.TimeOfDay,
                    (Weather)data.World.Weather, data.World.WeatherTimer);
    
                // Restore floor cache
                foreach (var fd in data.Floors)
                {
                    var floor = FloorFromData(fd);
                    if (floor != null)
                        game.SetFloorCache(fd.Depth, floor, fd.LocationKey);
                }
    
                // Restore world mode/depth/location
                if (data.World.Mode == "dungeon" && data.World.Depth > 0)
                {
                    // Глубины (21+) сохраняются без потолка MaxDepth.
                    game.SetWorldMode("dungeon", Math.Max(1, data.World.Depth));
                }
                else if (!string.IsNullOrEmpty(data.World.Location))
                {
                    game.SetWorldMode("overworld", 0, data.World.Location);
                }

                // Восстановить городские NPC при каждом запуске игры/пересоединении
                // (они не сохраняются отдельно - создаются заново через SpawnCityNpcs)
                if (!string.IsNullOrEmpty(data.World.Location))
                {
                    game.SpawnCityNpcs();
                }

                // Позиция — восстановить сохранённую (SetWorldMode для
                // подземелья ставит точку входа). Кламп внутрь карты и фолбэк
                // на стену/границу — остаётся точка входа.
                {
                    int cx = Math.Clamp(pd.X, 1, Math.Max(1, game.CurrentMap.W - 2));
                    int cy = Math.Clamp(pd.Y, 1, Math.Max(1, game.CurrentMap.H - 2));
                    if (game.CurrentMap.IsWalkable(cx, cy))
                    {
                        p.X = cx;
                        p.Y = cy;
                    }
                    else
                    {
                        // Битые координаты (отрицательные/за картой) — клампим
                        // как есть: главное, что точка внутри карты.
                        p.X = Math.Clamp(p.X, 1, Math.Max(1, game.CurrentMap.W - 2));
                        p.Y = Math.Clamp(p.Y, 1, Math.Max(1, game.CurrentMap.H - 2));
                    }
                }
    
                // Restore quests (полное состояние, включая generated)
                game.Quests.Available = new HashSet<string>(data.Quests.Available);
                game.Quests.Active = new Dictionary<string, QuestState>();
                foreach (var q in data.Quests.Active)
                {
                    var qDef = QuestData.Get(q.Key);
                    game.Quests.Active[q.Key] = new QuestState
                    {
                        Progress = q.Progress,
                        Count = q.Generated ? q.Count : (qDef?.Count ?? q.Count),
                        Generated = q.Generated,
                        Type = q.Generated ? q.Type : (qDef?.Type ?? ""),
                        Target = q.Generated ? q.Target : (qDef?.Target ?? ""),
                        Name = q.Generated ? q.Name : (qDef?.Name ?? ""),
                        Desc = q.Generated ? q.Desc : (qDef?.Desc ?? ""),
                        RewardGold = q.Generated ? q.RewardGold : (qDef?.RewardGold ?? 0),
                        RewardXp = q.Generated ? q.RewardXp : (qDef?.RewardXp ?? 0),
                    };
                }
                game.Quests.Completed = new HashSet<string>(data.Quests.Completed);
                game.Quests.TurnedIn = new HashSet<string>(data.Quests.TurnedIn);
                game.Quests.DailyDate = data.Quests.DailyDate;

                // Контракты ремесленника: пул из сейва, достроить до 3 офферов
                game.Quests.Contracts = data.Quests.Contracts.Select(c => new ContractState
                {
                    Item = c.Item,
                    Count = c.Count,
                    Gold = c.Gold,
                    Xp = c.Xp,
                    DeadlineDay = c.DeadlineDay,
                    Accepted = c.Accepted,
                    Seq = c.Seq,
                }).ToList();
                game.TickContracts();

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Привести данные игрока из (возможного битого или подделанного)
        /// сейва к допустимым значениям: клампы чисел, whitelist ключей
        /// предметов, известный класс, непустые коллекции. Потеряны при
        /// переносе SaveSystem в ядро — восстановлены (SaveSanitizeTests).
        /// </summary>
        private static void SanitizePlayerData(PlayerData pd)
        {
            pd.Level = Math.Clamp(pd.Level, 1, Config.XpLevelGuard);
            pd.Gold = Math.Max(0, pd.Gold);
            pd.MaxHp = Math.Max(1, pd.MaxHp);
            pd.Hp = Math.Clamp(pd.Hp, 0, pd.MaxHp);
            pd.MaxMana = Math.Max(0, pd.MaxMana);
            pd.Mana = Math.Clamp(pd.Mana, 0, pd.MaxMana);
            pd.Xp = Math.Max(0, pd.Xp);
            pd.FreePoints = Math.Clamp(pd.FreePoints, 0, 10000);
            pd.SkillPoints = Math.Clamp(pd.SkillPoints, 0, 10000);
            pd.Str = Math.Max(0, pd.Str); pd.Agi = Math.Max(0, pd.Agi);
            pd.Vit = Math.Max(0, pd.Vit); pd.Luk = Math.Max(0, pd.Luk);
            pd.DfStat = Math.Max(0, pd.DfStat); pd.IntStat = Math.Max(0, pd.IntStat);
            // Потолок берём из данных, а не хардкодом 3: когда в песочнице
            // появятся тиры 4/5, старые сейвы продолжат грузиться без правок.
            int maxTier = ClassDefs.All.Values.Max(c => c.Tier);
            pd.ClassChanges = Math.Clamp(pd.ClassChanges, 0, Math.Max(0, maxTier - 1));
            pd.ClassTier = Math.Clamp(pd.ClassTier, 1, maxTier);
            pd.StepCounter = Math.Max(0, pd.StepCounter);
            if (ClassData.Get(pd.ClassKey) == null)
            {
                pd.ClassKey = "warrior";
                pd.ClassName = ClassData.Data("warrior").Name;
                // путь классов неизвестного класса не подходит к «воину»
                pd.ClassPath = new List<string>();
            }
            if (pd.ClassPath == null) pd.ClassPath = new List<string>();
            // путь должен заканчиваться текущим классом, иначе навыки
            // «предшественников» достались бы чужому классу
            if (pd.ClassPath.Count == 0 || pd.ClassPath[^1] != pd.ClassKey)
                pd.ClassPath = ClassData.DefaultClassPath(pd.ClassKey);
            if (pd.Inventory == null) pd.Inventory = new Dictionary<string, int>();
            if (pd.Hotbar == null) pd.Hotbar = new List<string?>();
            if (pd.LearnedNodes == null) pd.LearnedNodes = new List<string>();
            if (pd.Blueprints == null) pd.Blueprints = new List<string>();
            if (pd.CraftLevels == null) pd.CraftLevels = new Dictionary<string, int>();
            if (pd.CraftXp == null) pd.CraftXp = new Dictionary<string, int>();
            if (pd.CraftNodes == null) pd.CraftNodes = new List<string>();
            if (pd.Statuses == null) pd.Statuses = new Dictionary<string, int>();
            if (pd.BossTrophies == null) pd.BossTrophies = new List<string>();

            // Инвентарь: только известные предметы (включая заточку "key+N"
            // и редкость "key#affixes"), счётчики 0..999. Раньше whitelist
            // был по сырому ключу и молча вычищал crafted "+N" предметы.
            static bool KnownItemKey(string? key)
            {
                if (string.IsNullOrEmpty(key)) return false;
                if (ItemData.All.ContainsKey(key)) return true;
                var (baseKey, _) = ItemData.ParseItemKey(key);
                return baseKey != null && baseKey != key && ItemData.All.ContainsKey(baseKey);
            }
            var clean = new Dictionary<string, int>();
            foreach (var (key, count) in pd.Inventory)
            {
                if (!KnownItemKey(key)) continue;
                clean[key] = Math.Clamp(count, 0, 999);
            }
            pd.Inventory = clean;
            if (pd.Inventory.Count == 0)
            {
                pd.Inventory["potion_s"] = 2;   // минимум, чтобы игрок не был заблокирован
            }

            // Экипировка: только существующие предметы
            string? FixSlot(string? key) => KnownItemKey(key) ? key : null;
            pd.Weapon = FixSlot(pd.Weapon);
            pd.Armor = FixSlot(pd.Armor);
            pd.Head = FixSlot(pd.Head ?? pd.Helmet);
            pd.Legs = FixSlot(pd.Legs ?? pd.Leggings);
            pd.Boots = FixSlot(pd.Boots);

            // Хотбар: ссылки только на предметы инвентаря или null
            for (int i = 0; i < pd.Hotbar.Count; i++)
            {
                var hb = pd.Hotbar[i];
                if (hb != null && (!KnownItemKey(hb) || !pd.Inventory.ContainsKey(hb)))
                    pd.Hotbar[i] = null;
            }

            // Крафт-ветки: только 3 известных, уровень 1..25
            var cl = new Dictionary<string, int>();
            foreach (var (k, v) in pd.CraftLevels)
                if (k is "blacksmith" or "alchemy" or "magic_engineering")
                    cl[k] = Math.Clamp(v, 1, Config.SkillCap);
            pd.CraftLevels = cl;
        }

        /// <summary>
        /// Миграция старых сейвов (ключи узлов дерева навыков).
        /// До порта SkillTree ключи хранились как «w_0..w_11»/«m_*»/«r_*»/«a_*»,
        /// новый формат — «<archetype>:<idx>» (warrior:0 … artisan:17: 12 узлов
        /// архетипа 0..11 + 6 узлов статов 12..17). Древо общее для ветки, поэтому
        /// префиксы классов-эволюций (knight:5, squire:0, fire_mage:9, …)
        /// конвертируются в базовый архетип через ClassData Base-цепочку
        /// (SkillTree.ArchetypeOf). Легаси-ключи конвертируются; ключи, не
        /// распознанные ни в одном формате (узла нет), молча выбрасываются.
        /// Чтобы игрок не потерял заплаченные очки, за каждый выброшенный
        /// легаси-ключ возвращается +1 SkillPoint (узел стоил 1 очко —
        /// см. SkillTree.LearnNode).
        /// Возвращает список ключей после миграции и число возвращённых очков.
        /// Используется в ApplyLoad (SP) и GameCore.RestoreSavedPlayer (MP).
        /// </summary>
        public static (List<string> Nodes, int RefundedPoints) MigrateLearnedNodes(
            IEnumerable<string>? raw)
        {
            var result = new List<string>();
            int refunded = 0;
            if (raw == null) return (result, 0);

            var seen = new HashSet<string>();
            foreach (var key in raw)
            {
                if (string.IsNullOrEmpty(key)) continue;

                var legacy = System.Text.RegularExpressions.Regex.Match(
                    key, "^([wmra])_([0-9]{1,2})$");
                if (legacy.Success)
                {
                    int idx = int.Parse(legacy.Groups[2].Value,
                        System.Globalization.CultureInfo.InvariantCulture);
                    if (idx > 11)
                    {
                        // Ветка — ровно 12 узлов (0..11): такого узла нет.
                        // Легаси-ключ выбрасывается, очко возвращается.
                        refunded++;
                        continue;
                    }
                    string archetype = legacy.Groups[1].Value switch
                    {
                        "w" => "warrior",
                        "m" => "mage",
                        "r" => "rogue",
                        _ => "artisan",   // a
                    };
                    string converted = $"{archetype}:{idx}";
                    if (seen.Add(converted)) result.Add(converted);
                    continue;
                }

                var modern = System.Text.RegularExpressions.Regex.Match(
                    key, "^([a-z]+):([0-9]{1,2})$");
                if (modern.Success)
                {
                    int idx = int.Parse(modern.Groups[2].Value,
                        System.Globalization.CultureInfo.InvariantCulture);
                    if (idx > 17)
                    {
                        // Древо — 18 узлов (0..11 архетип + 12..17 статы):
                        // такого узла нет, ключ выбрасывается, очко возвращается.
                        refunded++;
                        continue;
                    }
                    string prefix = modern.Groups[1].Value;
                    if (prefix is "warrior" or "mage" or "rogue" or "artisan")
                    {
                        // Уже новый формат — как есть.
                        if (seen.Add(key)) result.Add(key);
                        continue;
                    }
                    // Ключи классов-эволюций (knight:5, squire:0, fire_mage:9, …):
                    // древо общее для всей ветки — сводим к базовому архетипу.
                    string? arch = ClassData.Get(prefix) != null
                        ? SkillTree.ArchetypeOf(prefix)
                        : null;
                    if (arch != null)
                    {
                        string converted = $"{arch}:{idx}";
                        if (seen.Add(converted)) result.Add(converted);
                    }
                    // Префиксы ремесленных веток (alchemy, magic_engineering)
                    // и неизвестные — не классовые узлы: молча выбрасываем,
                    // очко за них не возвращаем.
                    continue;
                }

                // Неизвестный ключ — узла нет, молча выбрасываем
                // (это не легаси-ключ, очко за него не возвращаем).
            }

            return (result, refunded);
        }

        private static PlayerData PlayerToData(Player p)
        {
            return new PlayerData
            {
                X = p.X, Y = p.Y,
                Hp = p.Hp, MaxHp = p.MaxHp,
                Mana = p.Mana, MaxMana = p.MaxMana,
                Level = p.Level, Xp = p.Xp, XpNext = p.XpNext,
                FreePoints = p.FreePoints, Gold = p.Gold,
                Str = p.Str, Agi = p.Agi, Vit = p.Vit,
                Luk = p.Luk, DfStat = p.DfStat, IntStat = p.IntStat,
                ClassKey = p.ClassKey, ClassName = p.ClassName,
                ClassTier = p.ClassTier, ClassBase = p.ClassBase,
                ClassChanges = p.ClassChanges,
                ClassPath = new List<string>(p.ClassPath),
                Weapon = p.Weapon, Armor = p.Armor,
                Head = p.Head, Legs = p.Legs, Boots = p.Boots,
                Inventory = new Dictionary<string, int>(p.Inventory),
                DoubleStrike = p.DoubleStrike, Regen = p.Regen,
                Vampire = p.Vampire, Thorns = p.Thorns, Greedy = p.Greedy,
                SkillPoints = p.SkillPoints,
                StepCounter = p.StepCounter,
                LearnedNodes = p.LearnedNodes.ToList(),
                Blueprints = p.Blueprints.ToList(),
                Hotbar = p.Quickbar.ToList(),
                CraftLevels = new Dictionary<string, int>(p.CraftLevels),
                CraftXp = new Dictionary<string, int>(p.CraftXp),
                CraftNodes = p.CraftNodes.ToList(),
                Statuses = new Dictionary<string, int>(p.Statuses),
                Trophies = p.Trophies,
                BossTrophies = p.BossTrophies.ToList(),
                Title = p.Title,
                GoblinRep = p.GoblinRep,
                BookStatsRead = new Dictionary<string, int>(p.BookStatsRead),
                BestiaryKills = new Dictionary<string, int>(p.BestiaryKills),
                Scar = p.Scar,
                LastDeathUtcTicks = p.LastDeathUtcTicks,
                GoldGlyph = p.GoldGlyph,
                QuickbarExtra = p.QuickbarExtra,
            };
        }
    
        // ── Floor serialization ──
    
        /// <summary>
        /// Сериализует карту целиком. public — используется и синглом, и
        /// мультиплеером (хост сохраняет все посещённые этажи/локации).
        /// </summary>
        public static FloorData FloorToData(int depth, Dungeon d)
        {
            var fd = new FloorData
            {
                Depth = depth,
                W = d.W, H = d.H,
                StairsPos = ToPoint(d.StairsPos),
                TreasuryPos = ToPoint(d.TreasuryPos),
                LocationKey = d.LocationKey,
            };
    
            // Тайлы строками цифр (компактно, как в Python dungeon_to_dict)
            for (int y = 0; y < d.H; y++)
            {
                var sb = new System.Text.StringBuilder(d.W);
                for (int x = 0; x < d.W; x++)
                    sb.Append((int)d.Tiles[y][x]);
                fd.Tiles.Add(sb.ToString());
            }
    
            foreach (var r in d.Rooms)
                fd.Rooms.Add(new RoomSave { X = r.X, Y = r.Y, W = r.W, H = r.H });
    
            foreach (var m in d.Monsters)
            {
                fd.Monsters.Add(new MonsterSave
                {
                    X = m.X, Y = m.Y,
                    Hp = m.Hp, MaxHp = m.MaxHp, Atk = m.Atk, Df = m.Df,
                    Key = m.MonsterKey, Name = m.Name, Ch = m.Ch,
                    Color = $"{m.Color.R},{m.Color.G},{m.Color.B}",
                    XpValue = m.XpValue,
                    Boss = m.Boss, Immortal = m.Immortal, IsNpc = m.IsNpc,
                    Elite = m.Elite,
                    Champion = m.Champion,
                    Ability = m.Ability, NpcType = m.NpcType,
                    Statuses = new Dictionary<string, int>(m.Statuses),
                });
            }
    
            foreach (var ((x, y), key) in d.Items)
                fd.Items.Add(new ItemSave { X = x, Y = y, Key = key });
    
            foreach (var h in HarvestSystem.Serialize(d))
            {
                fd.Harvestables.Add(new HarvestSave
                {
                    X = Convert.ToInt32(h["x"]), Y = Convert.ToInt32(h["y"]),
                    Kind = h["kind"]?.ToString() ?? "",
                    Hp = Convert.ToInt32(h["hp"]), MaxHp = Convert.ToInt32(h["max_hp"]),
                    Has = Convert.ToBoolean(h["has"]),
                    ReadyAt = Convert.ToDouble(h["ready_at"]),
                    SpawnedAt = Convert.ToDouble(h["spawned_at"]),
                });
            }
    
            foreach (var c in d.BossDoorCells)
                fd.BossDoorCells.Add(new PointSave { X = c.Item1, Y = c.Item2 });
    
            foreach (var ((x, y), tr) in d.Transitions)
            {
                fd.Transitions.Add(new TransitionSave
                {
                    X = x, Y = y, To = tr.To,
                    EntryX = tr.Entry.Item1, EntryY = tr.Entry.Item2,
                });
            }
    
            foreach (var (x, y) in d.BarrierTiles)
                fd.BarrierTiles.Add(new PointSave { X = x, Y = y });
    
            foreach (var (x, y) in d.Explored)
                fd.Explored.Add(new PointSave { X = x, Y = y });
    
            foreach (var ((x, y), loot) in d.ChestLoot)
                fd.ChestLoot.Add(new ChestLootSave { X = x, Y = y, Loot = new Dictionary<string, int>(loot) });
    
            fd.MerchantReroll = d.MerchantReroll;
            if (d.MerchantStock != null)
            {
                foreach (var e in d.MerchantStock)
                    fd.MerchantStock.Add(new ShopEntrySave
                    {
                        Key = e.Key, Price = e.Price,
                        Sold = e.Sold, Infinite = e.Infinite,
                    });
            }
    
            return fd;
        }
    
        /// <summary>Восстанавливает карту из <see cref="FloorToData"/>.</summary>
        public static Dungeon? FloorFromData(FloorData fd)
        {
            try
            {
                var d = new Dungeon(fd.W, fd.H)
                {
                    LocationKey = fd.LocationKey,
                    Depth = fd.Depth,
                    MerchantReroll = fd.MerchantReroll,
                };
                for (int y = 0; y < fd.H && y < fd.Tiles.Count; y++)
                {
                    string row = fd.Tiles[y];
                    for (int x = 0; x < fd.W && x < row.Length; x++)
                        if (Enum.TryParse<Tile>(row[x].ToString(), out var t))
                            d.Tiles[y][x] = t;
                }
                foreach (var r in fd.Rooms)
                    d.Rooms.Add(new Room(r.X, r.Y, r.W, r.H));
                d.StairsPos = ToTuple(fd.StairsPos);
                d.TreasuryPos = ToTuple(fd.TreasuryPos);
                foreach (var c in fd.BossDoorCells) d.BossDoorCells.Add((c.X, c.Y));
                foreach (var t in fd.Transitions)
                    d.Transitions[(t.X, t.Y)] = (t.To, (t.EntryX, t.EntryY));
                foreach (var c in fd.BarrierTiles) d.BarrierTiles.Add((c.X, c.Y));
                foreach (var c in fd.Explored) d.Explored.Add((c.X, c.Y));
                foreach (var c in fd.ChestLoot) d.ChestLoot[(c.X, c.Y)] = new Dictionary<string, int>(c.Loot);
                if (fd.MerchantStock.Count > 0)
                {
                    d.MerchantStock = fd.MerchantStock.Select(e =>
                        new RecipeData.ShopEntry
                        {
                            Key = e.Key, Price = e.Price,
                            Sold = e.Sold, Infinite = e.Infinite,
                        }).ToList();
                }
                foreach (var m in fd.Monsters)
                {
                    var colParts = m.Color.Split(',');
                    var color = colParts.Length == 3
                        ? new Microsoft.Xna.Framework.Color(
                            byte.TryParse(colParts[0], out var rr) ? rr : (byte)255,
                            byte.TryParse(colParts[1], out var gg) ? gg : (byte)255,
                            byte.TryParse(colParts[2], out var bb) ? bb : (byte)255)
                        : Microsoft.Xna.Framework.Color.White;
                    var e = new Entity(m.X, m.Y, m.Hp, m.MaxHp, m.Atk, m.Df,
                        m.Name, m.Ch, color, m.XpValue, m.Boss, m.Ability)
                    {
                        MonsterKey = m.Key,
                        Element = MonsterData.Get(m.Key)?.Element ?? Aethelgard.Data.Element.Neutral,
                        Immortal = m.Immortal,
                        IsNpc = m.IsNpc,
                        NpcType = m.NpcType,
                        Elite = m.Elite,
                        Champion = m.Champion,
                    };
                    foreach (var (k, v) in m.Statuses) e.Statuses[k] = v;
                    d.Monsters.Add(e);
                }
                foreach (var it in fd.Items) d.Items[(it.X, it.Y)] = it.Key;
                foreach (var h in fd.Harvestables)
                {
                    d.Harvestables[(h.X, h.Y)] = new HarvestRecord
                    {
                        Kind = h.Kind, Hp = h.Hp, MaxHp = h.MaxHp,
                        Has = h.Has, ReadyAt = h.ReadyAt, SpawnedAt = h.SpawnedAt,
                    };
                }
                return d;
            }
            catch
            {
                return null;
            }
        }
    
        private static PointSave? ToPoint((int X, int Y)? p) =>
            p is { } v ? new PointSave { X = v.X, Y = v.Y } : null;
    
        private static (int X, int Y)? ToTuple(PointSave? p) =>
            p is null ? null : (p.X, p.Y);
    
        private static string SlotPath(int slot)
        {
            if (slot < 1 || slot > 3)
                throw new ArgumentOutOfRangeException(nameof(slot),
                    "Save slot must be in range 1..3");
            return Path.Combine(SaveDir, $"savegame_{slot}.json");
        }
    
        /// <summary>
        /// Get all existing save slots.
        /// </summary>
        public static List<int> GetExistingSlots()
        {
            var slots = new List<int>();
            for (int i = 1; i <= 3; i++)
            {
                if (SlotExists(i))
                    slots.Add(i);
            }
            return slots;
        }
    }
}
