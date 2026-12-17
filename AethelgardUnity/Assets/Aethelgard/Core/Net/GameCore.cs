using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.World;
using Aethelgard.Systems;
using Aethelgard.Data;
using Aethelgard.Net;

namespace Aethelgard.Net
{

    /// <summary>
    /// Authoritative server game state.
    /// Ported from Python net/core.py:GameCore.
    ///
    /// Uses Rules for combat — same rules as single-player.
    /// Manages: players (by PID), overworld + locations + dungeon cache,
    /// monsters, items, events, shared quest log, trade sessions.
    /// Безопасность (parity с net/core.py + test_net_security.py):
    /// валидация шага (одна ось, |d|≤1), санитизация чата (120 символов),
    /// скейлинг мобов +20% HP/+10% ATK за игрока, XP 70/30.
    /// </summary>
    public class GameCore
    {
        public Dictionary<int, Player> Players = new();
        public Dungeon Overworld;
        public Dungeon Dungeon;
        public Dungeon CurrentMap =>
            _worldMode == "dungeon" ? Dungeon
            : _currentLocation ?? Overworld;
        public string WorldMode => _worldMode;
        public int Depth = 0;
        public List<string> Events = new();
        public List<(int Pid, string Text)> ChatLog = new();
    
        /// <summary>Визуальные снаряды текущей карты (стрелы/файрболы монстров и навыков).</summary>
        public List<Projectile> Projectiles = new();

        /// <summary>Последняя ошибка SaveWorld/LoadWorld (для UI и логов).</summary>
        public string? LastPersistenceError { get; private set; }
    
        /// <summary>Общий журнал квестов отряда (parity: quest_log в снапшоте).</summary>
        public QuestLog Quests = new();
    
        /// <summary>Активные сессии обмена (пара PID'ов → сессия).</summary>
        private readonly Dictionary<int, TradeSession> _trades = new();

        /// <summary>Первый аутентифицированный игрок — host/admin сервера.</summary>
        public int HostPid { get; private set; } = -1;

        public bool IsHost(int pid) => pid > 0 && pid == HostPid;

        /// <summary>Явно назначает host-права (локальный игрок запустил сервер).</summary>
        public void SetHost(int pid)
        {
            if (pid > 0) HostPid = pid;
        }
    
        private string _worldMode = "overworld";
        private readonly Dictionary<int, Dungeon> _floorCache = new();
        private readonly Dictionary<string, Dungeon> _locationCache = new();
        private Dungeon? _currentLocation;
        private float _regenTimer;

        // ── Дельта тайлов ──
        // Снапшоты идут 20 Гц на каждого клиента, а карта — до 140×70 строк.
        // Версия тайлов растёт при смене FNV-1a хэша строк (правка тайла,
        // спуск на этаж, смена локации, LoadWorld); строки собираются один
        // раз на смену карты, сервер рассылает их только клиентам с
        // устаревшей версией (см. GameServer.SendSnapshots).
        private int _tilesVersion;
        private uint _lastTilesHash;
        private bool _tilesHashValid;
        private readonly List<string> _tilesStrings = new();
    
        public GameCore()
        {
            Overworld = WorldGen.GenerateOverworld();
            Dungeon = Overworld;
            SpawnWorldNpcs();
            // Доска заданий заполняется сразу (parity SP-инициализации):
            // иначе статические квесты (включая «Эхо руин») появляются в
            // панели L только после разговора с доской.
            Quests.PopulateBoard();
            // Квест «Эхо руин»: гарантированные записки в Руинах древнего
            // города на оверворлде (мир MP генерируется без привязки к квесту).
            SpawnRuinsEchoNotes(Overworld);
            Rules.InitActionTimers(Overworld.Monsters);
        }
    
        /// <summary>Старейшина, доска заданий и городские NPC на оверворлде.</summary>
        private void SpawnWorldNpcs()
        {
            SpawnWorldNpcsOn(Overworld);
        }

        /// <summary>
        /// Те же NPC на произвольной карте: обычный старт и замена карты в
        /// LoadWorld (несовпадение размеров сохранения). Позиции CityData
        /// клампятся в границы — заменённая карта может быть меньше
        /// стандартной, а под NPC, как и при старте, расчищается стена.
        /// </summary>
        private void SpawnWorldNpcsOn(Dungeon map)
        {
            void Place(int x, int y, int hp, string name, char ch,
                Microsoft.Xna.Framework.Color color, string npcType)
            {
                x = Math.Clamp(x, 0, map.W - 1);
                y = Math.Clamp(y, 0, map.H - 1);
                map.Monsters.Add(new Entity(x, y, hp, hp, 0, 0, name, ch, color, 0)
                { IsNpc = true, NpcType = npcType });
                if (map.Tiles[y][x] == Tile.Wall) map.Tiles[y][x] = Tile.Floor;
            }

            var (bx, by) = CityData.QuestBoardPos;
            Place(bx, by, 1, "Доска заданий", 'B',
                new Microsoft.Xna.Framework.Color(206, 170, 96), "quest_board");

            var (ex, ey) = CityData.ElderPos;
            // Имя синхронизировано с SP («Старейшина Алдос», GameController);
            // отдельного def для elder в CityData.Npcs нет — литерал.
            Place(ex, ey, 1, "Старейшина Алдос", 'E',
                new Microsoft.Xna.Framework.Color(180, 160, 100), "elder");

            foreach (var def in CityData.Npcs.Values)
                Place(def.Pos.X, def.Pos.Y, 10, def.Name,
                    def.Ch.Length > 0 ? def.Ch[0] : '?', def.Color, def.Key);
        }
    
        /// <summary>
        /// Add a new player. Скейлинг мобов: +20% HP / +10% ATK за каждого
        /// игрока сверх первого (net/player_registry.py:126-147).
        /// </summary>
        public Player AddPlayer(int pid, string classKey)
        {
            var player = CharacterFactory.Create(classKey);
            player.X = Aethelgard.World.Overworld.VillageCenter.Item1;
            player.Y = Aethelgard.World.Overworld.VillageCenter.Item2;
    
            Players[pid] = player;
    
            // Восстановление сохранённого игрока (продолжение MP-сессии)
            RestoreSavedPlayer(pid, player);
    
            // Скейлинг существующих мобов под размер отряда. Считаем от базовых
            // статов, а не от текущих: иначе каждый новый игрок накапливал множитель.
            if (HostPid < 0) HostPid = pid;
            RecalculateMonsterScaling();
    
            AddEvent($"Игрок {pid} вступил в отряд ({classKey})");
            return player;
        }
    
        public void RemovePlayer(int pid)
        {
            CancelTrade(pid, "opponent left");
            Players.Remove(pid);
            if (HostPid == pid)
                HostPid = Players.Count > 0 ? Players.Keys.Min() : -1;
            RecalculateMonsterScaling();
            AddEvent($"Игрок {pid} покинул игру");
        }
    
        /// <summary>
        /// Process input from a client. Валидация шага: ровно один шаг по одной
        /// оси (net/core.py:_is_valid_step) — «телепорты» отклоняются.
        /// </summary>
        /// <summary>
        /// Пересчитывает HP/ATK всех монстров от базовых значений под текущий
        /// размер группы. Вызывается и на входе, и на выходе игрока, поэтому
        /// после ухода последнего множитель возвращается к 1.0.
        /// </summary>
        public void RecalculateMonsterScaling()
        {
            int party = Math.Max(1, Players.Count);
            double hpFactor = 1 + Config.MpHpScalePerPlayer * (party - 1);
            double atkFactor = 1 + Config.MpAtkScalePerPlayer * (party - 1);

            var maps = new HashSet<Dungeon> { Overworld, Dungeon };
            if (_currentLocation != null) maps.Add(_currentLocation);
            foreach (var floor in _floorCache.Values) maps.Add(floor);
            foreach (var loc in _locationCache.Values) maps.Add(loc);

            foreach (var map in maps)
            {
                foreach (var m in map.Monsters)
                {
                    if (m.IsNpc) continue;
                    int baseHp = m.BaseMaxHp > 0 ? m.BaseMaxHp : m.MaxHp;
                    int baseAtk = m.BaseAtk > 0 ? m.BaseAtk : m.Atk;
                    if (m.BaseMaxHp <= 0) m.BaseMaxHp = baseHp;
                    if (m.BaseAtk <= 0) m.BaseAtk = baseAtk;
                    double hpRatio = m.MaxHp > 0 ? m.Hp / (double)m.MaxHp : 1.0;
                    m.MaxHp = Math.Max(1, (int)(baseHp * hpFactor));
                    m.Hp = Math.Max(1, Math.Min(m.MaxHp, (int)(m.MaxHp * hpRatio)));
                    m.Atk = Math.Max(1, (int)(baseAtk * atkFactor));
                }
            }
        }

        public void ProcessInput(int pid, ClientMsg msg)
        {
            if (!Players.TryGetValue(pid, out var player)) return;
    
            // wait — пропуск хода: сброс таймеров действий (net/core.py:wait)
            if (msg.Wait == true)
            {
                player.ActionTimer = 0f;
                player.MoveTimer = 0f;
            }
    
            // duel_request — вызов на дуэль: событие в общий лог (net/core.py:duel_request)
            if (msg.DuelTarget.HasValue && Players.TryGetValue(msg.DuelTarget.Value, out var duelTarget)
                && msg.DuelTarget.Value != pid)
            {
                AddEvent($"{player.ClassName} вызывает {duelTarget.ClassName} на дуэль!");
            }
    
            // quest_talk — разговор с NPC/доской заданий (net/core.py:quest_talk)
            if (!string.IsNullOrEmpty(msg.QuestTalk))
            {
                switch (msg.QuestTalk)
                {
                    case "quest_board":
                        if (NearElder(player))
                        {
                            Quests.PopulateBoard();
                            AddEvent("Отряд изучает доску заданий.");
                        }
                        else AddEvent("Доска заданий — в деревне.");
                        break;
                    case "elder":
                        if (NearElder(player))
                            AddEvent("Старейшина Алдос: задания берут и сдают здесь.");
                        else AddEvent("Старейшина — в деревне.");
                        break;
                    case "merchant":
                        AddEvent("Торговец встречается на каждом 3-м этаже подземелья, включая Глубины.");
                        break;
                    case "fence":
                        // Скупщик Клык (Деревня гоблинов, NpcType "fence"):
                        // реплика с текущей скидкой — parity SP TalkToNpc.
                        // Магазин клиент открывает клавишей B рядом с NPC,
                        // как у городских лавочников в MP.
                        if (NearShopNpc(player)?.NpcType == "fence")
                        {
                            int rep = player.GoblinRep;
                            int discount = CityData.FenceDiscountPercent(rep);
                            AddEvent($"Скупщик Клык: «Слышал о тебе. Убито гоблинов " +
                                $"в деревне: {rep} — твоя скидка {discount}%». " +
                                "Магазин — B рядом со мной.");
                        }
                        else AddEvent("Скупщик Клык — в Деревне гоблинов.");
                        break;
                    default:
                        // Простые горожане («живой город»): стража, члены семей,
                        // фермер/прачка/рыбак и т.п. — реплика из
                        // CityData.NpcDialogs (NpcDef.Dialog). Лавочные NPC
                        // (blacksmith/alchemist/innkeeper/trader) и особые
                        // (elder/fence/quest_board/merchant) обрабатываются
                        // ветками выше — сюда попадают не-лавочные ключи.
                        AddEvent(MpNpcTalkLine(msg.QuestTalk));
                        break;
                }
            }
    
            if (msg.Dx != null && msg.Dy != null)
            {
                int dx = msg.Dx.Value, dy = msg.Dy.Value;
                // int (не bool), abs ≤ 1, одна ось
                if (!Config.IsValidStep(dx, dy)) return;
                TryMovePlayer(player, dx, dy);
            }
    
            if (msg.Attack == true) PlayerAttack(player);
            if (msg.UseStairs == true) UseStairs(player);
            if (msg.UsePotion == true)
            {
                // Цепочка зелий как на H в сингле: только существующие зелья
                string? potion = ItemSystem.UseBestPotion(player, CurrentMap);
                if (potion != null)
                    AddEvent($"Игрок {pid} выпил: {potion}");
            }
            if (msg.UseItemKey != null)
            {
                var key = msg.UseItemKey;
                if (player.ItemCount(key) > 0 &&
                    player.Inventory.ContainsKey(key))
                {
                    player.UseItem(key, CurrentMap);
                }
            }
            if (!string.IsNullOrEmpty(msg.UnequipSlot))
                player.UnequipSlot(msg.UnequipSlot);
            if (msg.LearnNodeIdx.HasValue)
            {
                // Изучение узла дерева навыков (клавиши 1–7 на панели N — как в SP)
                if (ProgressionSystem.LearnNode(player, msg.LearnNodeIdx.Value, out string msgText))
                    AddEvent(msgText);
            }
            if (msg.Promote == true)
            {
                // Повышение класса (P): первое доступное, как в SP TryPromoteClass
                if (ProgressionSystem.Promote(player, out string promoteText))
                    AddEvent(promoteText);
            }
            if (msg.QuickbarSlot.HasValue)
            {
                // Назначение хотбара (Shift+1–8 в инвентаре — как в SP)
                player.AssignQuickbar(msg.QuickbarSlot.Value, msg.QuickbarKey);
            }
            if (!string.IsNullOrEmpty(msg.AllocateStat))
                StatSystem.Allocate(player, msg.AllocateStat);
            if (!string.IsNullOrEmpty(msg.CraftKey) && msg.CraftAccuracy.HasValue)
            {
                var res = Rules.CraftItem(player, msg.CraftKey, msg.CraftQty ?? 1,
                    Math.Clamp(msg.CraftAccuracy.Value, 0.0, 1.0));
                AddEvent(res.Message);
            }
            if (msg.BuyIdx.HasValue) MpBuy(player, msg.BuyIdx.Value);
            if (msg.SellIdx.HasValue) MpSell(player, msg.SellIdx.Value);
            if (msg.Reroll == true)
            {
                // Реролл возможен только рядом с торговцем (как в SP: R у торговца)
                if (_worldMode != "dungeon")
                    AddEvent("Реролл доступен только у торговца подземелья.");
                else if (!NearMerchant(player))
                    AddEvent("Торговец не рядом.");
                else
                {
                    int depth = Math.Max(1, Depth);
                    CurrentMap.EnsureMerchantStock(depth);
                    int price = Config.RerollPrice(depth);
                    if (player.Gold < price)
                        AddEvent($"Недостаточно золота для обновления ассортимента ({price}).");
                    else
                    {
                        player.Gold -= price;
                        CurrentMap.RerollMerchantStock(depth);
                        AddEvent($"Ассортимент обновлён (-{price} золота).");
                    }
                }
            }
            if (!string.IsNullOrEmpty(msg.QuestKey))
            {
                // Принять/сдать квест можно только рядом со старейшиной
                if (NearElder(player))
                {
                    if (msg.QuestAccept == true)
                    {
                        if (Quests.Available.Contains(msg.QuestKey))
                        {
                            var def = QuestData.Get(msg.QuestKey);
                            Quests.Accept(msg.QuestKey, def?.Count ?? 1, player.Inventory);
                            AddEvent($"Игрок {pid} принял задание");
                        }
                        else
                        {
                            var gen = Quests.GeneratedBoard.FirstOrDefault(q => q.Key == msg.QuestKey);
                            if (gen != null && Quests.AcceptGenerated(gen))
                                Quests.GeneratedBoard.Remove(gen);
                        }
                    }
                    else if (msg.QuestTurnIn == true)
                    {
                        if (Quests.Completed.Contains(msg.QuestKey))
                        {
                            if (Quests.TurnIn(msg.QuestKey, player)
                                && msg.QuestKey == "ruins_echo")
                            {
                                // «Эхо руин»: +1 трофей за лор-квест — parity
                                // SP GameController.TurnInQuest. Золото/
                                // чертёж/XP начисляются внутри QuestLog.TurnIn.
                                player.Trophies++;
                                AddEvent("Старейшина Алдос: «Эхо руин умолкло. " +
                                    "Ты — часть новой истории города».");
                            }
                        }
                        else
                            Quests.TurnInGenerated(msg.QuestKey, player);
                    }
                }
                else
                    AddEvent("Задания выдаёт Старейшина в деревне.");
            }
            if (msg.HarvestX.HasValue && msg.HarvestY.HasValue)
            {
                int hx = msg.HarvestX.Value, hy = msg.HarvestY.Value;
                // Цель обязана быть смежной с игроком (net/core.py:616-651)
                if (Math.Abs(hx - player.X) <= 1 && Math.Abs(hy - player.Y) <= 1
                    && CurrentMap.Harvestables.TryGetValue((hx, hy), out var rec) && rec.Has)
                {
                    var hit = HarvestSystem.Hit(CurrentMap, player, hx, hy, player.Atk);
                    if (hit != null && hit.Done)
                        AddEvent($"Игрок {pid} собрал: {hit.Name}");
                }
            }
            if (msg.SkillIdx.HasValue)
            {
                // Активный навык класса: урон по ближайшему / лечение
                var skill = SkillSystem.Get(player, msg.SkillIdx.Value);
                if (skill != null && SkillSystem.Validate(player, skill) == null)
                {
                    if (skill.Kind == "heal_ally")
                    {
                        // Клирик: лечит самого раненого спутника, иначе — себя.
                        var ally = CurrentMap.Companions
                            .Where(c => c != null && c.Alive && c.Hp < c.MaxHp)
                            .OrderBy(c => c.Hp)
                            .FirstOrDefault();
                        var healTarget = ally ?? player;
                        if (healTarget.Hp < healTarget.MaxHp)
                        {
                            int healed = SkillSystem.HealEntity(healTarget, skill);
                            SkillSystem.Pay(player, skill);
                            AddEvent(ally != null
                                ? $"Игрок {pid}: {skill.Name} (+{healed} HP — {ally.Name})"
                                : $"Игрок {pid}: {skill.Name} (+{healed} HP)");
                        }
                    }
                    else if (SkillSystem.IsHeal(skill))
                    {
                        if (player.Hp < player.MaxHp)
                        {
                            int healed = SkillSystem.Heal(player, skill);
                            SkillSystem.Pay(player, skill);
                            AddEvent($"Игрок {pid}: {skill.Name} (+{healed} HP)");
                        }
                    }
                    else if (skill.Kind == "buff")
                    {
                        // Бафы (паладин/клирик) накладывают статус на себя;
                        // урона по цели у них нет.
                        if (!string.IsNullOrEmpty(skill.Status))
                        {
                            SkillSystem.ApplyBuff(player, skill);
                            player.Recalc(); // статус меняет ATK/DEF
                            SkillSystem.Pay(player, skill);
                            AddEvent($"Игрок {pid}: {skill.Name} ({skill.Status})");
                        }
                    }
                    else
                    {
                        var target = CombatSystem.FindNearestMonster(player, CurrentMap, 8);
                        if (target != null)
                        {
                            Projectiles.Add(ProjectileSystem.Create(player, target,
                                CombatSystem.ProjectileKindFor(skill), 0, visual: true));
                            int damage = SkillSystem.Damage(player, skill, target);
                            SkillSystem.Pay(player, skill);
                            AddEvent($"Игрок {pid}: {skill.Name} — {damage} урона ({target.Name})");
                            if (!target.Alive)
                                KillMonster(player, target);
                        }
                    }
                }
            }
    
            // ── Обмен (trade) ──
            if (msg.TradeTarget.HasValue && !string.IsNullOrEmpty(msg.TradeAction))
                HandleTrade(pid, player, msg);
    
            if (msg.ChatText != null)
            {
                // Санитизация чата: сжатие пробелов + обрезка 120 символов
                string clean = Config.SanitizeChat(msg.ChatText);
                if (clean.Length > 0)
                {
                    ChatLog.Add((pid, clean));
                    if (ChatLog.Count > 20) ChatLog.RemoveAt(0);
                }
            }
        }
    
        // ── Скорость игры (MP, #16) ──

        /// <summary>Границы множителя скорости серверных часов.</summary>
        public const float MinSpeed = 0.25f;
        public const float MaxSpeed = 4f;

        /// <summary>
        /// Смена скорости игры в MP: сообщение «speed» (ClientMsg.Speed) или
        /// chat-команда «/speed N» принимаются только от хоста; в событии
        /// пишется кто и на что сменил. null — сброс к ×1. Скорость
        /// масштабирует тик WorldClock (время суток/погода видны по часам
        /// в снапшоте); клиентской паузы в MP нет — симуляция на сервере.
        /// </summary>
        public bool SetSpeed(int pid, float? speed)
        {
            if (!Players.ContainsKey(pid)) return false;
            if (!IsHost(pid))
            {
                AddEvent($"P{pid}: скорость меняет только host.");
                return false;
            }
            float v = Math.Clamp(speed ?? 1f, MinSpeed, MaxSpeed);
            Config.GameSpeed = v;
            AddEvent($"Игрок P{pid} сменил скорость ×{v:0.##}");
            return true;
        }

        /// <summary>
        /// Chat-команда «/speed N» (0.25–4) или «/speed» (сброс ×1).
        /// true — текст является командой (в чат не попадает).
        /// </summary>
        public static bool TryParseSpeedCommand(string text, out float speed)
        {
            speed = 1f;
            if (string.IsNullOrEmpty(text)) return false;
            if (!text.StartsWith("/speed", StringComparison.Ordinal)) return false;
            string arg = text[6..].Trim();
            if (arg.Length == 0) return true;   // без аргумента — сброс к ×1
            return float.TryParse(arg, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out speed) && speed >= MinSpeed && speed <= MaxSpeed;
        }

        // ── Trade sessions ──
    
        private class TradeSession
        {
            public int PidA, PidB;
            public Dictionary<string, int> OfferA = new(), OfferB = new();
            public int GoldA, GoldB;
            public bool AcceptedA, AcceptedB;   // фаза заявки (net/core.py:trade_accept)
            public bool ReadyA, ReadyB;
            public bool Done;
        }
    
        private void HandleTrade(int pid, Player player, ClientMsg msg)
        {
            int target = msg.TradeTarget ?? -1;
            if (target < 0 || target == pid) return; // обмен с самим собой запрещён

            if (!Players.TryGetValue(target, out var partner))
            {
                AddEvent("Такого игрока нет.");
                return;
            }
            int dist = Math.Max(Math.Abs(partner.X - player.X), Math.Abs(partner.Y - player.Y));
            if (dist > 1)
            {
                AddEvent("Слишком далеко для обмена — подойдите ближе.");
                return;
            }

            switch (msg.TradeAction)
            {
                case "accept":
                    // accept — подтверждение заявки вторым игроком (Y в net/view).
                    if (_trades.TryGetValue(pid, out var acc)
                        && ((acc.PidA == pid && acc.PidB == target)
                            || (acc.PidB == pid && acc.PidA == target)))
                    {
                        if (acc.PidA == pid) acc.AcceptedA = true;
                        else acc.AcceptedB = true;
                        AddEvent("Обмен принят — выкладывайте предметы (R — подтвердить).");
                    }
                    break;
                case "request":
                    if (_trades.ContainsKey(pid) || _trades.ContainsKey(target)) return;
                    var s = new TradeSession { PidA = pid, PidB = target, AcceptedA = true };
                    _trades[pid] = s; _trades[target] = s;
                    AddEvent($"Игрок {pid} предлагает обмен игроку {target} (Y — принять)");
                    break;
                case "decline": case "cancel":
                    CancelTrade(pid, "trade cancelled");
                    break;
                case "ready":
                    // Подтверждение только своей стороны (net/core.py:trade_ready).
                    if (_trades.TryGetValue(pid, out var st2)
                        && (st2.PidA == pid || st2.PidB == pid))
                    {
                        if (!BothAccepted(st2))
                        {
                            AddEvent("Сначала примите обмен.");
                            break;
                        }
                        if (st2.PidA == pid) st2.ReadyA = true;
                        else st2.ReadyB = true;
                        ExecuteIfReady(st2);
                    }
                    break;
                case "add":
                    if (_trades.TryGetValue(pid, out var st3) && !string.IsNullOrEmpty(msg.TradeItemKey)
                        && (st3.PidA == pid || st3.PidB == pid))
                    {
                        int count = msg.TradeCount ?? 1;
                        string key = msg.TradeItemKey;
                        var def = ItemData.Get(ItemData.ParseItemKey(key).Base);
                        if (count <= 0 || def == null) break;
                        var offer = pid == st3.PidA ? st3.OfferA : st3.OfferB;
                        long already = offer.GetValueOrDefault(key);
                        // Учитываем уже выложенное в оффер: нельзя дважды
                        // предложить один и тот же предмет сверх наличия.
                        if (already + count > player.ItemCount(key)) break;
                        offer[key] = (int)(already + count);
                        ResetTradeConsent(st3);
                    }
                    break;
                case "remove":
                    if (_trades.TryGetValue(pid, out var st4) && !string.IsNullOrEmpty(msg.TradeItemKey)
                        && (st4.PidA == pid || st4.PidB == pid))
                    {
                        var offer2 = pid == st4.PidA ? st4.OfferA : st4.OfferB;
                        if (offer2.Remove(msg.TradeItemKey))
                            ResetTradeConsent(st4);
                    }
                    break;
                case "gold":
                    if (_trades.TryGetValue(pid, out var st5)
                        && (st5.PidA == pid || st5.PidB == pid))
                    {
                        int gold = msg.TradeGold ?? 0;
                        int current = pid == st5.PidA ? st5.GoldA : st5.GoldB;
                        if (gold < 0 || gold > player.Gold || gold == current) break;
                        if (pid == st5.PidA) st5.GoldA = gold;
                        else st5.GoldB = gold;
                        ResetTradeConsent(st5);
                    }
                    break;
            }
        }
    
        private static bool BothAccepted(TradeSession s) => s.AcceptedA && s.AcceptedB;

        /// <summary>
        /// Любое изменение состава сделки аннулирует прежние согласия/готовность:
        /// второй игрок должен увидеть финальный оффер и подтвердить заново.
        /// </summary>
        private static void ResetTradeConsent(TradeSession s)
        {
            s.AcceptedA = false;
            s.AcceptedB = false;
            s.ReadyA = false;
            s.ReadyB = false;
        }
    
        private void ExecuteIfReady(TradeSession s)
        {
            if (!s.ReadyA || !s.ReadyB || s.Done || !BothAccepted(s)) return;
            if (!Players.TryGetValue(s.PidA, out var a) || !Players.TryGetValue(s.PidB, out var b))
                return;
            // Двойная проверка наличия перед исполнением (net/core.py:_trade_execute).
            // Провал сбрасывает согласие/готовность: оффер изменился по
            // факту (предметы/золото уже потрачены) — нужно подтвердить заново.
            foreach (var (key, count) in s.OfferA)
                if (a.ItemCount(key) < count)
                {
                    AddEvent("Обмен не удался: не хватает предметов.");
                    ResetTradeConsent(s);
                    return;
                }
            foreach (var (key, count) in s.OfferB)
                if (b.ItemCount(key) < count)
                {
                    AddEvent("Обмен не удался: не хватает предметов.");
                    ResetTradeConsent(s);
                    return;
                }
            if (a.Gold < s.GoldA || b.Gold < s.GoldB)
            {
                AddEvent("Обмен не удался: не хватает золота.");
                ResetTradeConsent(s);
                return;
            }
    
            foreach (var (key, count) in s.OfferA) { a.RemoveItem(key, count); b.AddItem(key, count); }
            foreach (var (key, count) in s.OfferB) { b.RemoveItem(key, count); a.AddItem(key, count); }
            a.Gold -= s.GoldA; b.Gold += s.GoldA;
            b.Gold -= s.GoldB; a.Gold += s.GoldB;
    
            AddEvent("Обмен завершён.");
            s.Done = true;
            _trades.Remove(s.PidA);
            _trades.Remove(s.PidB);
        }
    
        private void CancelTrade(int pid, string reason)
        {
            if (!_trades.TryGetValue(pid, out var s)) return;
            _trades.Remove(s.PidA);
            _trades.Remove(s.PidB);
            AddEvent($"Обмен отменён ({reason}).");
        }
    
        // ── Shop (adjacency required) ──
    
        private void MpBuy(Player player, int idx)
        {
            List<RecipeData.ShopEntry> stock;
            if (_worldMode == "dungeon")
            {
                // Покупка возможна только рядом с торговцем (как в SP: B у торговца)
                if (!NearMerchant(player))
                {
                    AddEvent("Торговец не рядом.");
                    return;
                }
                stock = CurrentMap.EnsureMerchantStock(Math.Max(1, Depth));
            }
            else
            {
                // Лавка на поверхности: городские лавочники — на оверворлде,
                // Скупщик Клык — в локации Деревни гоблинов; оба на текущей
                // карте, нужно стоять рядом с NPC-лавочником.
                Entity? npc = NearShopNpc(player);
                if (npc?.NpcType == null)
                {
                    AddEvent("Лавка не рядом.");
                    return;
                }
                stock = npc.NpcType == "fence"
                    // Сток скупщика зависит от репутации игрока:
                    // цены уже со скидкой 0/5/10/15% (GetFenceStock).
                    ? CityData.GetFenceStock(
                        CityData.FenceDiscountPercent(player.GoblinRep))
                    : ShopSystem.CityStock(npc.NpcType);
                if (stock.Count == 0)
                {
                    AddEvent("У торговца нет товаров.");
                    return;
                }
            }
            ShopSystem.Buy(player, stock, idx, out string message);
            if (message.Length > 0) AddEvent(message);
        }
    
        private void MpSell(Player player, int idx)
        {
            // Продажа возможна только рядом с торговцем/лавочником (как в SP)
            if (_worldMode == "dungeon" && !NearMerchant(player))
            {
                AddEvent("Торговец не рядом.");
                return;
            }
            if (_worldMode != "dungeon" && NearShopNpc(player) == null)
            {
                AddEvent("Лавка не рядом.");
                return;
            }
            ShopSystem.Sell(player, idx, out string message);
            if (message.Length > 0) AddEvent(message);
        }
    
        private bool NearElder(Player player)
        {
            foreach (var m in Overworld.Monsters)
                if (m.IsNpc && m.NpcType == "elder" && m.Alive
                    && Math.Max(Math.Abs(m.X - player.X), Math.Abs(m.Y - player.Y)) <= 1)
                    return true;
            return false;
        }
    
        /// <summary>Торговец подземелья рядом с игроком (для Buy/Sell/Reroll).</summary>
        private bool NearMerchant(Player player)
        {
            foreach (var m in CurrentMap.Monsters)
                if (m.IsNpc && m.Alive && m.NpcType == "merchant"
                    && Math.Max(Math.Abs(m.X - player.X), Math.Abs(m.Y - player.Y)) <= 1)
                    return true;
            return false;
        }
    
        private Entity? NearShopNpc(Player player)
        {
            // Лавочники стоят на оверворлде, Скупщик Клык — в Деревне
            // гоблинов (локация): ищем на текущей карте. Раньше поиск шёл
            // всегда по оверворлду и мог ложно совпадать по координатам,
            // когда отряд был в локации.
            foreach (var m in CurrentMap.Monsters)
                if (m.IsNpc && m.Alive
                    && m.NpcType is "blacksmith" or "alchemist" or "innkeeper" or "trader" or "fence"
                    && Math.Max(Math.Abs(m.X - player.X), Math.Abs(m.Y - player.Y)) <= 1)
                    return m;
            return null;
        }

        /// <summary>
        /// Реплика простого горожанина по клавише T (MP-вариант диалога из
        /// SP TalkToNpc): строка из CityData.NpcDialogs (NpcDef.Dialog),
        /// при пустых репликах — fallback «<Имя>: приветствует тебя.»;
        /// неизвестный/лавочный ключ — прежний общий текст. Выбор реплики —
        /// как в SP, по тику процесса. Лавочные NPC (blacksmith/alchemist/
        /// innkeeper/trader) остаются без реплик — их обработку не трогаем.
        /// </summary>
        private static string MpNpcTalkLine(string npcType)
        {
            if (CityData.Npcs.TryGetValue(npcType, out var def) && !def.IsShop)
            {
                var lines = def.Dialog;
                if (lines.Length > 0)
                {
                    int pick = ((Environment.TickCount % lines.Length) + lines.Length)
                        % lines.Length;
                    return lines[pick];
                }
                return $"{def.Name}: приветствует тебя.";
            }
            return $"Вы говорите с: {npcType}.";
        }
    
        private void TryMovePlayer(Player player, int dx, int dy)
        {
            int nx = player.X + dx;
            int ny = player.Y + dy;
    
            if (nx < 0 || nx >= CurrentMap.W || ny < 0 || ny >= CurrentMap.H)
                return;
    
            // Check for monster
            var monster = CurrentMap.MonsterAt(nx, ny);
            if (monster != null && !monster.IsNpc)
            {
                var outcome = CombatSystem.Attack(player, monster);
                if (outcome.Killed) KillMonster(player, monster);
                return;
            }
    
            var tile = CurrentMap.Tiles[ny][nx];

            // Сундук — открыть при шаге на клетку (parity SP: Rules.OpenChest,
            // лут в инвентарь, стандартный дроп из ChestLoot/Items).
            if (tile == Tile.Chest)
            {
                var lootKey = Rules.OpenChest(CurrentMap, player, nx, ny);
                if (lootKey != null)
                    AddEvent($"{player.ClassName} открыл сундук: " +
                        $"{ItemData.LootLabel(lootKey)}");
                return;
            }

            if (tile == Tile.Wall || tile == Tile.LockedDoor)
                return;

            // Check for other players
            foreach (var other in Players.Values)
            {
                if (other.X == nx && other.Y == ny && other != player)
                    return;
            }

            player.Facing = (dx, dy);
            player.X = nx;
            player.Y = ny;

            // Кооп-рычаги (#14): активация — наступил на клетку рычага
            // (без нового сообщения). Оба нажаты → дверь сокровищницы.
            TryActivateLevers(player, nx, ny);

            // Auto-pickup (как в SP: снаряжение может стать аффиксным,
            // золотые предметы сразу уходят в кошелёк).
            if (CurrentMap.Items.TryGetValue((nx, ny), out var itemKey))
            {
                string got = player.AddLootItem(itemKey, 1);
                CurrentMap.Items.Remove((nx, ny));
                Quests.UpdateCollect(itemKey, player.Inventory);
                AddEvent($"{player.ClassName} поднял: {ItemData.LootLabel(got)}");
            }
        }

        /// <summary>
        /// Кооп-механика «двойной рычаг» (#14): игрок наступил на клетку
        /// рычага — помечаем активированным; когда оба рычага этажа нажаты,
        /// дверь сокровищницы (Tile.LockedDoor) открывается в Floor, в
        /// сокровищнице появляются 2 сундука со стандартным лутом
        /// (ItemData.ChestLoot(depth) + gold_large, как у боссовой казны).
        /// </summary>
        private void TryActivateLevers(Player player, int x, int y)
        {
            var map = CurrentMap;
            if (map.Levers.Count == 0 || map.VaultDoor is not { } door) return;
            if (!map.Levers.Contains((x, y))) return;
            if (!map.ActivatedLevers.Add((x, y))) return;   // уже нажат

            AddEvent($"{player.ClassName} активировал рычаг " +
                $"({map.ActivatedLevers.Count}/{map.Levers.Count})");
            if (map.ActivatedLevers.Count < 2) return;
            if (map.Tiles[door.y][door.x] != Tile.LockedDoor) return;

            map.Tiles[door.y][door.x] = Tile.Floor;
            AddEvent("Сокровищница открыта!");
            foreach (var (cx, cy) in map.VaultChests)
            {
                if (map.Tiles[cy][cx] != Tile.Floor) continue;
                map.Tiles[cy][cx] = Tile.Chest;
                var loot = new Dictionary<string, int>();
                foreach (var item in ItemData.ChestLoot(Math.Max(1, Depth)).Take(3))
                    loot[item] = loot.GetValueOrDefault(item) + 1;
                loot["gold_large"] = loot.GetValueOrDefault("gold_large") + 1;
                map.ChestLoot[(cx, cy)] = loot;
            }
        }
    
        private void KillMonster(Player killer, Entity monster)
        {
            CombatSystem.AwardKill(killer, CurrentMap, monster, Depth, Players.Values.ToList());
            Quests.UpdateKill(monster.MonsterKey ?? "", monster.Ch);
            if (CompanionSystem.TryRaise(killer, CurrentMap, monster))
                AddEvent($"Некромант {killer.ClassName} поднял {monster.Name} как слугу");
            AddEvent($"{killer.ClassName} убил {monster.Name}");
        }
    
        private void PlayerAttack(Player player)
        {
            var outcome = CombatSystem.AttackNearest(player, CurrentMap);
            if (outcome is { Killed: true, Target: not null })
                KillMonster(player, outcome.Target);
        }
    
        private void UseStairs(Player player)
        {
            var tile = CurrentMap.Tiles[player.Y][player.X];
            if (tile is Tile.Gate or Tile.Stairs or Tile.UpStairs or Tile.Exit)
                Projectiles.Clear();
            if (tile == Tile.Gate)
            {
                TravelGate(player);
                return;
            }
            if (tile == Tile.Stairs)
            {
                if (_worldMode == "overworld")
                {
                    _worldMode = "dungeon";
                    Depth = 1;
                    Dungeon = GetOrGenerateFloor(1);
                    AddEvent($"Отряд вошёл в подземелье, этаж {Depth}");
                }
                else
                {
                    // Глубины (#13): потолка нет, трофей — спускающемуся
                    // игроку (та же логика depth_N в BossTrophies, что в SP).
                    Depth++;
                    Dungeon = GetOrGenerateFloor(Depth);
                    AddEvent(Config.IsDepths(Depth)
                        ? $"Глубины: этаж {Depth}"
                        : $"Отряд спустился на этаж {Depth}");
                    if (Config.IsDepths(Depth) && Depth % Config.DepthsTrophyEvery == 0
                        && player.BossTrophies.Add($"depth_{Depth}"))
                    {
                        player.Trophies++;
                        AddEvent($"Глубина {Depth} покорена! +1 трофей ({player.ClassName})");
                    }
                }
                PlacePlayerAtEntry(player);
                Quests.UpdateReach(Depth);
            }
            else if (tile == Tile.UpStairs && _worldMode == "dungeon")
            {
                if (Depth <= 1)
                {
                    _worldMode = "overworld";
                    _currentLocation = null;
                    Dungeon = Overworld;
                    Depth = 0;
                    player.X = Aethelgard.World.Overworld.DungeonPos.Item1;
                    player.Y = Aethelgard.World.Overworld.DungeonPos.Item2;
                    AddEvent("Отряд вернулся на поверхность");
                }
                else
                {
                    Depth--;
                    Dungeon = GetOrGenerateFloor(Depth);
                    PlacePlayerAtEntry(player);
                }
            }
            else if (tile == Tile.Exit && _worldMode == "dungeon")
            {
                _worldMode = "overworld";
                _currentLocation = null;
                Dungeon = Overworld;
                Depth = 0;
                player.X = Aethelgard.World.Overworld.DungeonPos.Item1;
                player.Y = Aethelgard.World.Overworld.DungeonPos.Item2;
                AddEvent("Отряд вернулся на поверхность");
            }
        }
    
        /// <summary>Ворота между локациями в MP.</summary>
        private void TravelGate(Player player)
        {
            var pos = (player.X, player.Y);
            if (!CurrentMap.Transitions.TryGetValue(pos, out var transition)) return;
            var (to, _) = transition;
    
            if (to == "village" || to == "overworld")
            {
                _currentLocation = null;
                _worldMode = "overworld";
                RespawnPlayersNear(Aethelgard.World.Overworld.VillageCenter);
                return;
            }
    
            if (!Locations.All.ContainsKey(to)) return;
            if (!_locationCache.TryGetValue(to, out var map))
            {
                map = Locations.GenerateLocation(to);
                _locationCache[to] = map;
            }
            _currentLocation = map;
            _worldMode = "overworld";
            RespawnPlayersNear((1, map.H / 2));
            AddEvent($"Отряд вошёл в: {Locations.All[to].Name}");
        }
    
        /// <summary>Респавн игроков у входа, без общих клеток (test_net.py).</summary>
        private void RespawnPlayersNear((int X, int Y) center)
        {
            var taken = new HashSet<(int, int)>();
            foreach (var p in Players.Values)
            {
                for (int r = 0; r < 12; r++)
                {
                    bool placed = false;
                    for (int dy = -r; dy <= r && !placed; dy++)
                        for (int dx = -r; dx <= r && !placed; dx++)
                        {
                            int x = center.X + dx, y = center.Y + dy;
                            if (x < 0 || x >= CurrentMap.W || y < 0 || y >= CurrentMap.H) continue;
                            if (!CurrentMap.IsWalkable(x, y)) continue;
                            if (CurrentMap.MonsterAt(x, y) != null) continue;
                            if (taken.Contains((x, y))) continue;
                            p.X = x; p.Y = y;
                            taken.Add((x, y));
                            placed = true;
                        }
                    if (placed) break;
                }
            }
        }
    
        /// <summary>
        /// Средний уровень всех персонажей в мире (MP): от него зависит
        /// уровень монстров на этаже (MonsterData.EffectiveLevel).
        /// </summary>
        public int AveragePartyLevel()
        {
            int sum = 0, count = 0;
            foreach (var p in Players.Values)
            {
                if (p == null) continue;
                sum += p.Level;
                count++;
            }
            return count == 0 ? 0 : (int)Math.Round(sum / (double)count);
        }

        private Dungeon GetOrGenerateFloor(int depth)
        {
            if (_floorCache.TryGetValue(depth, out var floor))
                return floor;
            var newFloor = DungeonGen.Generate(depth, null, AveragePartyLevel());
            _floorCache[depth] = newFloor;
            return newFloor;
        }
    
        private void PlacePlayerAtEntry(Player player)
        {
            for (int y = 0; y < Dungeon.H; y++)
                for (int x = 0; x < Dungeon.W; x++)
                {
                    var t = Dungeon.Tiles[y][x];
                    if (t == Tile.Exit || t == Tile.UpStairs)
                    {
                        player.X = x;
                        player.Y = y;
                        return;
                    }
                }
            player.X = Dungeon.W / 2;
            player.Y = Dungeon.H / 2;
        }
    
        /// <summary>
        /// Update game logic: monster AI, statuses, regen, harvest regrow.
        /// Реген: +1 MP всегда, +1 HP — только с перком regen.
        /// </summary>
        public void Update(float dt)
        {
            // Мировые часы сервера (#17): время суток + погода. Клиенты
            // получают их через снапшот (Snapshot.TimeOfDay/Weather) и
            // применяют в RecvLoop — у гостей ночь/погода как у хоста.
            // Скорость (msg speed/команда /speed) ускоряет именно часы:
            // симуляция боя в MP остаётся реалтайм-серверной.
            WorldClock.Tick(dt);

            // Общий ИИ монстров (тот же, что в синглплеере). Дальняя атака
            // наносит урон сразу, а снаряд летит как визуальный эффект.
            MonsterAI.Update(CurrentMap, Players.Values.ToList(), dt,
                onRanged: (m, p) =>
                {
                    Rules.ResolveAttack(m, p);
                    Projectiles.Add(ProjectileSystem.Create(
                        m, p, CombatSystem.ProjectileKindFor(m), 0, visual: true));
                },
                onBreath: (m, _, _) => AddEvent($"{m.Name} выдыхает огонь!"));
    
            UpdateProjectiles(dt);

            // Расписания горожан («живой город», общий хелпер с SP):
            // NPC ходят по маршрутам CityDefs.NpcSchedules, занятие пишется
            // в ActionLabel и уходит в снапшот (NpcEntry.ActionLabel).
            UpdateNpcSchedules(dt);

            // Status tick
            _statusAccum += dt;
            if (_statusAccum >= Config.StatusTickInterval)
            {
                _statusAccum = 0;
                foreach (var p in Players.Values)
                {
                    p.TickStatuses();
                    p.Recalc(); // истёкший бафф возвращает ATK/DEF
                }
                foreach (var m in CurrentMap.Monsters) m.TickStatuses();
            }

            // Кулдауны активных навыков (общий хелпер с SP). Без этого в MP
            // навык после первого каста оставался «перезаряженным» навсегда.
            foreach (var p in Players.Values)
                SkillSystem.TickCooldowns(p, dt);
    
            // Regen
            _regenTimer += dt;
            if (_regenTimer >= Config.RegenTickInterval)
            {
                _regenTimer = 0;
                foreach (var p in Players.Values)
                {
                    if (!p.Alive) continue;
                    if (p.Hp < p.MaxHp && p.Regen)
                        p.Hp = Math.Min(p.MaxHp, p.Hp + Config.RegenHpPerTick);
                    if (p.Mana < p.MaxMana)
                        p.Mana = Math.Min(p.MaxMana, p.Mana + Config.RegenManaPerTick);
                }
            }
    
            // Respawn dead players with full HP (test_net.py: respawn)
            foreach (var p in Players.Values)
            {
                if (!p.Alive)
                {
                    p.Hp = p.MaxHp;
                    p.Mana = p.MaxMana;
                    p.Statuses.Clear();
                    AddEvent("Игрок возрождён");
                }
            }
    
            // Harvest regrow
            HarvestSystem.Tick(CurrentMap);
    
            // Clear old events
            if (Events.Count > 10)
                Events.RemoveRange(0, Events.Count - 10);
        }
    
        /// <summary>Движение визуальных снарядов; урон наносится в момент каста.</summary>
        private void UpdateProjectiles(float dt)
        {
            var players = Players.Values.ToList();
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                var p = Projectiles[i];
                IReadOnlyList<Entity> targets = p.SourcePid == -1
                    ? players
                    : CurrentMap.Monsters;
                if (ProjectileSystem.Update(p, dt, CurrentMap, targets))
                    Projectiles.RemoveAt(i);
            }
        }

        /// <summary>
        /// Тик расписаний горожан (NpcSchedule.UpdateNpcSchedule — общий с SP).
        /// Городские NPC лежат в Overworld.Monsters (IsNpc; те же, что спавнит
        /// SpawnWorldNpcsOn) и тикают всегда: отряд может быть в подземелье/
        /// локации, город живёт серверно, позиции приходят в снапшот, когда
        /// игроки возвращаются. NPC текущей карты (локации/подземелье, в т.ч.
        /// восстановленные из сейва) — тоже: маршрут подтягивается по NpcType,
        /// у большинства (торговец/доска/Клык) его нет → no-op. Стража в бой
        /// не привлекается — только расписание (бой стражи остаётся SP-only).
        /// canWalk исключает клетки всех игроков: горожанин не шагает на игрока.
        /// </summary>
        private void UpdateNpcSchedules(float dt)
        {
            var playerCells = new HashSet<(int, int)>(
                Players.Values.Select(p => (p.X, p.Y)));

            void TickMapNpcs(Dungeon map)
            {
                foreach (var m in map.Monsters)
                {
                    if (!m.IsNpc || !m.Alive || m.NpcType == null) continue;
                    if (m.Schedule == null
                        && CityData.NpcSchedules.TryGetValue(m.NpcType, out var route))
                        m.Schedule = route;
                    NpcSchedule.UpdateNpcSchedule(m, dt,
                        (x, y) => map.IsWalkable(x, y) && !playerCells.Contains((x, y)));
                }
            }

            TickMapNpcs(Overworld);
            if (!ReferenceEquals(CurrentMap, Overworld)) TickMapNpcs(CurrentMap);
        }
    
        private float _statusAccum;
    
        public void AddEvent(string msg)
        {
            Events.Add(msg);
        }

        /// <summary>
        /// Быстрый FNV-1a хэш карты тайлов: размер + все символы строк.
        /// Любая смена карты (этаж/локация/правка тайла/LoadWorld) меняет
        /// хэш → растёт TilesVersion → клиенты получают полный Tiles один
        /// раз, а не 20 раз в секунду.
        /// </summary>
        public uint ComputeTilesHash()
        {
            var map = CurrentMap;
            uint hash = 2166136261;
            hash = (hash ^ (uint)map.W) * 16777619;
            hash = (hash ^ (uint)map.H) * 16777619;
            foreach (var row in map.Tiles)
                foreach (var t in row)
                    hash = (hash ^ (uint)t) * 16777619;
            return hash;
        }

        /// <summary>
        /// Пересчитывает версию/строки тайлов, только если хеш изменился.
        /// Сервер считает хеш один раз на тик и передаёт его всем клиентам,
        /// чтобы не обходить карту N раз (по разу на игрока).
        /// </summary>
        private void EnsureTilesVersion(uint tilesHash)
        {
            if (_tilesHashValid && tilesHash == _lastTilesHash) return;
            _lastTilesHash = tilesHash;
            _tilesHashValid = true;
            _tilesVersion++;
            _tilesStrings.Clear();
            foreach (var row in CurrentMap.Tiles)
                _tilesStrings.Add(new string(row.Select(t => (char)('0' + (int)t)).ToArray()));
        }
    
        /// <summary>
        /// Build a snapshot for a specific client (their view).
        /// NPC и сток торговца включены (test_mp_ui/test_new_features).
        /// </summary>
        public Snapshot BuildSnapshot(int forPid) =>
            BuildSnapshot(forPid, ComputeTilesHash(), -1);

        /// <summary>
        /// Сборка снапшота с уже посчитанным хешем тайлов и известной
        /// клиенту версией. knownTilesVersion ≥ 0 и совпадает с текущей →
        /// полная карта не копируется (дельта-снапшот).
        /// </summary>
        public Snapshot BuildSnapshot(int forPid, uint tilesHash, int knownTilesVersion)
        {
            var snap = new Snapshot
            {
                Depth = Depth,
                MapW = CurrentMap.W,
                MapH = CurrentMap.H,
                WorldMode = _worldMode,
                StairsPos = CurrentMap.StairsPos is { } sp
                    ? new PointState { X = sp.Item1, Y = sp.Item2 }
                    : null,
                MyPid = forPid,
                // Мир сервера (#17): время/погода едут в каждом снапшоте —
                // клиент применяет в Config и рисует ночь/погоду как хост.
                TimeOfDay = Config.TimeOfDay,
                Weather = (int)Config.Weather,
            };

            // FOV снапшота: клиент не получает сущности за пределами
            // радиуса (античит + трафик). Игроки и тайлы идут целиком.
            Players.TryGetValue(forPid, out var viewer);
            int vx = viewer?.X ?? 0, vy = viewer?.Y ?? 0;
            bool InView(double x, double y) =>
                Config.SnapshotRadius <= 0 ||
                (Math.Abs(x - vx) <= Config.SnapshotRadius &&
                 Math.Abs(y - vy) <= Config.SnapshotRadius);

            // Кооп-рычаги (#14): только ещё НЕ активированные — маркер
            // исчезает с поля, когда рычаг нажат.
            foreach (var (lx, ly) in CurrentMap.Levers)
                if (!CurrentMap.ActivatedLevers.Contains((lx, ly)))
                    snap.Levers.Add(new[] { lx, ly });

            // Карта тайлов (стены/лестницы/ворота рисуются как в сингле).
            // Дельта: полный список строк собирается только при смене
            // FNV-1a хэша карты, номер версии уходит в каждом снапшоте.
            EnsureTilesVersion(tilesHash);
            snap.TilesVersion = _tilesVersion;
            if (knownTilesVersion != _tilesVersion)
                snap.Tiles.AddRange(_tilesStrings);
    
            // Живые узлы ресурсов (E — добыть)
            foreach (var ((hx, hy), rec) in CurrentMap.Harvestables)
                if (rec.Has && InView(hx, hy))
                    snap.Harvests.Add(new PointState { X = hx, Y = hy });
    
            // Players (расширенный набор полей как в snapshot_builder.py)
            foreach (var (pid, p) in Players)
            {
                snap.Players.Add(new Snapshot.PlayerState
                {
                    Pid = pid,
                    X = p.X, Y = p.Y,
                    Hp = p.Hp, MaxHp = p.MaxHp,
                    Mana = p.Mana, MaxMana = p.MaxMana,
                    Level = p.Level,
                    Xp = p.Xp, XpNext = p.XpNext,
                    Gold = p.Gold,
                    ClassKey = p.ClassKey,
                    ClassName = p.ClassName,
                    Ch = p.Ch,
                    Color = p.Color,
                    Alive = p.Alive,
                    Atk = p.Atk, Df = p.Df,
                    FreePoints = p.FreePoints,
                    SkillPoints = p.SkillPoints,
                    ClassTier = p.ClassTier,
                    Statuses = new Dictionary<string, int>(p.Statuses),
                    Inventory = new Dictionary<string, int>(p.Inventory),
                    Str = p.TotalStr, Agi = p.TotalAgi, Vit = p.TotalVit,
                    Luk = p.TotalLuk, DfStat = p.TotalDfStat, IntStat = p.TotalInt,
                    Weapon = p.Weapon, Armor = p.Armor, Head = p.Head,
                    Legs = p.Legs, Boots = p.Boots,
                    Quickbar = p.Quickbar.ToArray(),
                    GoblinRep = p.GoblinRep,
                });
            }
    
            // Monsters
            foreach (var m in CurrentMap.Monsters)
            {
                if (!InView(m.X, m.Y)) continue;
                snap.Monsters.Add(new Snapshot.MonsterState
                {
                    X = m.X, Y = m.Y,
                    Hp = m.Hp, MaxHp = m.MaxHp,
                    Ch = m.Ch,
                    Color = m.Color,
                    Boss = m.Boss,
                    Name = m.Name,
                });
            }
    
            // Items
            foreach (var ((x, y), key) in CurrentMap.Items)
                if (InView(x, y))
                    snap.Items.Add(new Snapshot.ItemState { X = x, Y = y, Key = key });

            // Projectiles (визуальные снаряды — рисуются клиентом)
            foreach (var p in Projectiles)
                if (InView(p.X, p.Y))
                    snap.Projectiles.Add(new Snapshot.VoidObject { X = p.X, Y = p.Y, Kind = p.Kind, Color = p.Color });

            // NPCs (городские + торговец/доска подземелья)
            foreach (var m in CurrentMap.Monsters)
            {
                if (m.IsNpc && m.Alive && InView(m.X, m.Y))
                    snap.Npcs.Add(new Snapshot.NpcEntry
                    {
                        X = m.X, Y = m.Y, Ch = m.Ch, Color = m.Color,
                        Name = m.Name, NpcType = m.NpcType ?? "",
                        ActionLabel = m.ActionLabel ?? "",
                    });
            }
    
            // Merchant stock
            if (_worldMode == "dungeon" && CurrentMap.MerchantStock != null)
            {
                foreach (var e in CurrentMap.MerchantStock)
                    snap.MerchantStock.Add(new Snapshot.ShopEntry
                    {
                        Key = e.Key, Price = e.Price,
                        Sold = e.Sold, Infinite = e.Infinite,
                    });
            }
    
            // Shared quest log
            foreach (var kv in Quests.Active)
                snap.Quests.Add($"{kv.Value.Name}: {kv.Value.Progress}/{kv.Value.Count}");
    
            // Доска квестов для панели L (available + active + completed с ключами)
            foreach (var key in Quests.Available)
            {
                var def = QuestData.Get(key);
                snap.QuestBoard.Add(new Snapshot.QuestBoardEntry
                {
                    Key = key, Name = def?.Name ?? key, Progress = 0,
                    Count = def?.Count ?? 1, State = "available",
                });
            }
            foreach (var gen in Quests.GeneratedBoard)
                snap.QuestBoard.Add(new Snapshot.QuestBoardEntry
                {
                    Key = gen.Key, Name = gen.Name, Progress = 0,
                    Count = gen.Count, State = "available",
                });
            foreach (var kv in Quests.Active)
                snap.QuestBoard.Add(new Snapshot.QuestBoardEntry
                {
                    Key = kv.Key, Name = kv.Value.Name, Progress = kv.Value.Progress,
                    Count = kv.Value.Count, State = "active",
                });
            foreach (var key in Quests.Completed)
            {
                var def = QuestData.Get(key);
                snap.QuestBoard.Add(new Snapshot.QuestBoardEntry
                {
                    Key = key, Name = def?.Name ?? key,
                    Progress = def?.RewardGold ?? 0, Count = def?.RewardGold ?? 1,
                    State = "completed",
                });
            }
    
            // Дерево навыков и доступные повышения (панель N)
            if (viewer != null)
            {
                foreach (var node in SkillTree.GetNodes(viewer))
                    snap.Skills.Add(new Snapshot.SkillEntry
                    {
                        Name = node.Name, Level = node.Level,
                        Learned = viewer.LearnedNodes.Contains(node.Key),
                    });
                foreach (var sk in viewer.ActiveSkills())
                    snap.ActiveSkills.Add(new Snapshot.ActiveSkillEntry
                    {
                        Name = sk.Name, Mana = sk.Mana,
                    });
                snap.Promotions.AddRange(ClassData.AvailablePromotions(viewer));
            }
    
            // Events
            snap.Events.AddRange(Events);
    
            // Chat
            foreach (var c in ChatLog)
                snap.Chat.Add(new Snapshot.ChatEntry { Pid = c.Pid, Text = c.Text });
    
            // Активная сессия обмена для участника (net/core.py:_trade_snapshot)
            if (_trades.TryGetValue(forPid, out var tsn))
                snap.Trade = TradeSnapshotFor(tsn);
    
            return snap;
        }
    
        private static TradeSnapshot TradeSnapshotFor(TradeSession s)
        {
            var t = new TradeSnapshot
            {
                Players = { s.PidA, s.PidB },
                Gold = { [s.PidA.ToString()] = s.GoldA, [s.PidB.ToString()] = s.GoldB },
            };
            t.Offers[s.PidA.ToString()] = new Dictionary<string, int>(s.OfferA);
            t.Offers[s.PidB.ToString()] = new Dictionary<string, int>(s.OfferB);
            if (s.ReadyA) t.Ready.Add(s.PidA);
            if (s.ReadyB) t.Ready.Add(s.PidB);
            if (s.AcceptedA) t.Accepted.Add(s.PidA);
            if (s.AcceptedB) t.Accepted.Add(s.PidB);
            return t;
        }
    
        /// <summary>
        /// Сохранение мира MP-сессии хостом (net/core.py:save_world):
        /// savegame_mp_world.json (мета мира) + savegame_mp_players.json (игроки).
        /// </summary>
        public (string WorldJson, string PlayersJson, int PlayerCount) BuildSaveWorldPayload()
    {
            var dir = Config.DataDir;

            // Мир сервера (#17): NPC ходят по расписаниям — сохраняем их
            // фактические позиции по ВСЕМ картам (оверворлд, этажи,
            // локации), иначе после загрузки горожане/торговцы стояли бы
            // на дефолтных точках спавна. Ключ — NpcType (для торговца/
            // доски/старейшины) или имя (простые горожане без типа).
            var npcPositions = new List<object?>();
            void CollectNpcs(string mapId, Dungeon map)
            {
                foreach (var m in map.Monsters)
                {
                    if (!m.IsNpc) continue;
                    npcPositions.Add(new Dictionary<string, object?>
                    {
                        ["map"] = mapId,
                        ["key"] = m.NpcType ?? m.Name,
                        ["x"] = m.X, ["y"] = m.Y,
                    });
                }
            }
            CollectNpcs("overworld", Overworld);
            foreach (var (fdepth, floor) in _floorCache)
                CollectNpcs($"dungeon:{fdepth}", floor);
            foreach (var (locKey, loc) in _locationCache)
                CollectNpcs($"loc:{locKey}", loc);

            var world = new Dictionary<string, object?>
            {
                ["version"] = 8,
                ["world_mode"] = _worldMode,
                ["depth"] = Depth,
                ["map_w"] = CurrentMap.W,
                ["map_h"] = CurrentMap.H,
                ["tiles"] = CurrentMap.Tiles.Select(r => new string(r.Select(t => (char)('0' + (int)t)).ToArray())).ToList(),
                ["monsters"] = CurrentMap.Monsters.Select(m => new Dictionary<string, object?>
                {
                    ["key"] = m.MonsterKey, ["name"] = m.Name, ["ch"] = m.Ch,
                    ["x"] = m.X, ["y"] = m.Y, ["hp"] = m.Hp, ["max_hp"] = m.MaxHp,
                }).ToList(),
                ["items"] = CurrentMap.Items.Select(kv => new Dictionary<string, object?>
                {
                    ["x"] = kv.Key.Item1, ["y"] = kv.Key.Item2, ["key"] = kv.Value,
                }).ToList(),
                ["harvestables"] = HarvestSystem.Serialize(CurrentMap),
                ["quests"] = Quests.Active.Select(kv => new Dictionary<string, object?>
                {
                    ["key"] = kv.Key, ["progress"] = kv.Value.Progress, ["count"] = kv.Value.Count,
                }).ToList(),
                // Полный журнал квестов: без available/completed/turned_in
                // после перезагрузки мира выполненные квесты (включая
                // «Эхо руин») становились доступными заново. Поля
                // опциональны — старые сейвы без них читаются как раньше.
                ["quests_available"] = Quests.Available.ToList(),
                ["quests_completed"] = Quests.Completed.ToList(),
                ["quests_turned_in"] = Quests.TurnedIn.ToList(),
                // Полное состояние всех посещённых этажей и локаций: без этого
                // после загрузки терялись открытые сундуки, лут, ресурсы и
                // ассортимент торговцев на других картах.
                ["floors"] = _floorCache.OrderBy(kv => kv.Key).Select(kv => new Dictionary<string, object?>
                {
                    ["depth"] = kv.Key,
                    ["floor"] = SaveSystem.FloorToData(kv.Key, kv.Value),
                }).ToList(),
                ["locations"] = _locationCache.OrderBy(kv => kv.Key).Select(kv => new Dictionary<string, object?>
                {
                    ["key"] = kv.Key,
                    ["floor"] = SaveSystem.FloorToData(0, kv.Value),
                }).ToList(),
                ["current_location"] = _currentLocation?.LocationKey,
                // Позиции NPC всех карт (формат: [{map,key,x,y}, ...],
                // map = "overworld" | "dungeon:<depth>" | "loc:<key>").
                ["npc_positions"] = npcPositions,
                ["saved_at"] = DateTime.UtcNow.ToString("o"),
            };
            string worldJson = JsonSerializer.Serialize(world,
                new JsonSerializerOptions { WriteIndented = true });

            var players = new Dictionary<string, object?>();
            foreach (var (pid, p) in Players)
            {
                players[pid.ToString()] = new Dictionary<string, object?>
                {
                    ["class_key"] = p.ClassKey, ["class_name"] = p.ClassName, ["class_tier"] = p.ClassTier,
                    ["class_changes"] = p.ClassChanges,
                    ["level"] = p.Level, ["xp"] = p.Xp, ["gold"] = p.Gold,
                    ["hp"] = p.Hp, ["mana"] = p.Mana,
                    ["str"] = p.Str, ["agi"] = p.Agi, ["vit"] = p.Vit,
                    ["luk"] = p.Luk, ["df_stat"] = p.DfStat, ["int"] = p.IntStat,
                    ["inventory"] = p.Inventory,
                    ["equipment"] = new Dictionary<string, object?>
                    {
                        ["weapon"] = p.Weapon, ["armor"] = p.Armor, ["head"] = p.Head,
                        ["legs"] = p.Legs, ["boots"] = p.Boots,
                    },
                    ["skill_nodes"] = p.LearnedNodes.ToList(),
                    ["skill_points"] = p.SkillPoints,
                    ["blueprints"] = p.Blueprints.ToList(),
                    // Трофеи/титул/репутация гоблинов: без них после
                    // перезагрузки мира сбрасывались бы скидка Скупщика
                    // Клыка и награды квестов. Поля опциональные — старые
                    // сейвы без них читаются как раньше.
                    ["goblin_rep"] = p.GoblinRep,
                    ["trophies"] = p.Trophies,
                    ["boss_trophies"] = p.BossTrophies.ToList(),
                    ["title"] = p.Title,
                };
            }
            string playersJson = JsonSerializer.Serialize(players,
                new JsonSerializerOptions { WriteIndented = true });
            return (worldJson, playersJson, Players.Count);
        }

        /// <summary>
        /// Записывает сейв, собранный <see cref="BuildSaveWorldPayload"/>.
        /// Вызывается вне лока симуляции: диск не должен блокировать сервер.
        /// </summary>
        public void WriteSaveWorldPayload(
            (string WorldJson, string PlayersJson, int PlayerCount) payload)
        {
            var dir = Config.DataDir;
            WriteAtomicWithChecksum(
                Path.Combine(dir, "savegame_mp_world.json"), payload.WorldJson);
            WriteAtomicWithChecksum(
                Path.Combine(dir, "savegame_mp_players.json"), payload.PlayersJson);
            AddEvent("Мир сохранён.");
            LastPersistenceError = null;
        }

        public int SaveWorld()
        {
            try
            {
                var payload = BuildSaveWorldPayload();
                WriteSaveWorldPayload(payload);
                return payload.PlayerCount;
            }
            catch (Exception ex)
            {
                LastPersistenceError = $"SaveWorld: {ex.Message}";
                System.Diagnostics.Debug.WriteLine(LastPersistenceError);
                return -1;
            }
        }

        /// <summary>
        /// Атомарная запись MP-файла: .tmp → .bak → replace + .sha256 sidecar.
        /// Sidecar не защищает от злонамеренной подделки (хеш без ключа), но
        /// ловит обрыв записи/порчу диска — как и checksum SP-сейвов.
        /// </summary>
        private static void WriteAtomicWithChecksum(string path, string json)
        {
            AtomicFile.WriteAllText(path, json, keepBackup: true);
            string hash = Hex(NetCompat.Sha256(Encoding.UTF8.GetBytes(json)));
            AtomicFile.WriteAllText(path + ".sha256", hash);
        }

        private static string Hex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }
    
        /// <summary>Сохранённые игроки (восстанавливаются при «Продолжить игру»).</summary>
        public Dictionary<int, Dictionary<string, object?>> SavedPlayers = new();
    
        /// <summary>
        /// Загрузка мира MP-сессии из сохранения (net/core.py:load_world):
        /// savegame_mp_world.json + savegame_mp_players.json.
        /// Восстанавливает тайлы/существ/предметы/ресурсы/квесты текущей карты,
        /// игроков — по PID при AddPlayer.
        /// </summary>
        public bool LoadWorld()
        {
            try
            {
                var worldPath = Path.Combine(Config.DataDir, "savegame_mp_world.json");
                if (!File.Exists(worldPath)) return false;

                string worldText = File.ReadAllText(worldPath);
                string hashPath = worldPath + ".sha256";
                if (File.Exists(hashPath))
                {
                    string expected = File.ReadAllText(hashPath).Trim();
                    string actual = Hex(NetCompat.Sha256(Encoding.UTF8.GetBytes(worldText)));
                    if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                    {
                        LastPersistenceError = "LoadWorld: checksum mismatch — файл повреждён";
                        return false;
                    }
                }

                using var doc = JsonDocument.Parse(worldText);
                var root = doc.RootElement;
    
                if (root.TryGetProperty("world_mode", out var wm))
                    _worldMode = wm.GetString() ?? "overworld";
                if (root.TryGetProperty("depth", out var d))
                    Depth = d.GetInt32();
    
                string? currentLocation = root.TryGetProperty("current_location", out var cl)
                    ? cl.GetString()
                    : null;
    
                // Все посещённые этажи подземелья.
                _floorCache.Clear();
                if (root.TryGetProperty("floors", out var floors) && floors.ValueKind == JsonValueKind.Array)
                {
                    foreach (var fe in floors.EnumerateArray())
                    {
                        try
                        {
                            int fdepth = fe.TryGetProperty("depth", out var dep) ? dep.GetInt32() : 0;
                            if (!fe.TryGetProperty("floor", out var fl)) continue;
                            var fd = JsonSerializer.Deserialize<SaveSystem.FloorData>(fl.GetRawText());
                            var floor = fd == null ? null : SaveSystem.FloorFromData(fd);
                            if (floor != null) _floorCache[fdepth] = floor;
                        }
                        catch { /* повреждённая запись — пропустить */ }
                    }
                }
    
                // Все посещённые локации.
                _locationCache.Clear();
                if (root.TryGetProperty("locations", out var locations) && locations.ValueKind == JsonValueKind.Array)
                {
                    foreach (var le in locations.EnumerateArray())
                    {
                        try
                        {
                            string key = le.TryGetProperty("key", out var kk) ? kk.GetString() ?? "" : "";
                            if (key.Length == 0 || !le.TryGetProperty("floor", out var fl)) continue;
                            var fd = JsonSerializer.Deserialize<SaveSystem.FloorData>(fl.GetRawText());
                            var loc = fd == null ? null : SaveSystem.FloorFromData(fd);
                            if (loc != null)
                            {
                                loc.LocationKey = key;
                                _locationCache[key] = loc;
                            }
                        }
                        catch { /* повреждённая запись — пропустить */ }
                    }
                }
    
                if (_worldMode == "dungeon")
                {
                    if (_floorCache.TryGetValue(Depth, out var savedFloor))
                        Dungeon = savedFloor;
                    else if (Depth > 0)
                        Dungeon = GetOrGenerateFloor(Depth);
                }
    
                _currentLocation = currentLocation != null
                    && _locationCache.TryGetValue(currentLocation, out var savedLocation)
                        ? savedLocation
                        : null;
    
                var map = CurrentMap;
                bool replacedMap = false;
                if (root.TryGetProperty("map_w", out var mw) && root.TryGetProperty("map_h", out var mh)
                    && (mw.GetInt32() != map.W || mh.GetInt32() != map.H))
                {
                    map = new Dungeon(mw.GetInt32(), mh.GetInt32()) { LocationKey = currentLocation };
                    replacedMap = true;
                    if (_worldMode == "dungeon")
                        Dungeon = map;
                    else if (_currentLocation != null && currentLocation != null)
                    {
                        _locationCache[currentLocation] = map;
                        _currentLocation = map;
                    }
                    else
                        Overworld = map;
                }
    
                // Тайлы строками цифр
                if (root.TryGetProperty("tiles", out var tiles) && tiles.ValueKind == JsonValueKind.Array)
                {
                    int y = 0;
                    foreach (var row in tiles.EnumerateArray())
                    {
                        string line = row.GetString() ?? "";
                        if (y >= map.H) break;
                        for (int x = 0; x < map.W && x < line.Length; x++)
                            if (Enum.TryParse<Tile>(line[x].ToString(), out var t))
                                map.Tiles[y][x] = t;
                        y++;
                    }
                }

                // Карта была заменена новой (несовпадение размеров): новый
                // Dungeon пуст — одни стены без существ. Население восстанав-
                // ливается до разбора «monsters», чтобы сохранённые HP/позиции
                // легли на свежих существ по MonsterKey.
                if (replacedMap)
                    PopulateReplacedMap(map, currentLocation);
    
                // Монстры: HP/позиции по ключу вида
                if (root.TryGetProperty("monsters", out var monsters) && monsters.ValueKind == JsonValueKind.Array)
                {
                    var byKey = map.Monsters
                        .Where(m => !m.IsNpc)
                        .GroupBy(m => m.MonsterKey)
                        .ToDictionary(g => g.Key, g => g.ToList());
                    var used = new HashSet<Entity>();
                    foreach (var me in monsters.EnumerateArray())
                    {
                        string key = me.TryGetProperty("key", out var k) ? k.GetString() ?? "" : "";
                        if (!byKey.TryGetValue(key, out var candidates)) continue;
                        Entity? e = candidates.FirstOrDefault(c => !used.Contains(c));
                        if (e == null) continue;
                        used.Add(e);
                        if (me.TryGetProperty("x", out var mx)) e.X = mx.GetInt32();
                        if (me.TryGetProperty("y", out var my)) e.Y = my.GetInt32();
                        if (me.TryGetProperty("hp", out var mhp)) e.Hp = mhp.GetInt32();
                        if (me.TryGetProperty("max_hp", out var mmhp)) e.MaxHp = mmhp.GetInt32();
                        if (e.Hp <= 0) e.Hp = 0;   // смерть фиксирует общий Update (hp <= 0)
                    }
                }
    
                // Предметы на земле
                map.Items.Clear();
                if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                {
                    foreach (var ie in items.EnumerateArray())
                    {
                        int x = ie.TryGetProperty("x", out var ix) ? ix.GetInt32() : 0;
                        int yy = ie.TryGetProperty("y", out var iy) ? iy.GetInt32() : 0;
                        string key = ie.TryGetProperty("key", out var ik) ? ik.GetString() ?? "" : "";
                        if (key.Length > 0) map.Items[(x, yy)] = key;
                    }
                }
    
                // Ресурсы для добычи
                if (root.TryGetProperty("harvestables", out var harvest) && harvest.ValueKind == JsonValueKind.Array)
                {
                    map.Harvestables.Clear();
                    foreach (var he in harvest.EnumerateArray())
                    {
                        try
                        {
                            int hx = he.TryGetProperty("x", out var hxv) ? hxv.GetInt32() : 0;
                            int hy = he.TryGetProperty("y", out var hyv) ? hyv.GetInt32() : 0;
                            map.Harvestables[(hx, hy)] = new HarvestRecord
                            {
                                Kind = he.TryGetProperty("kind", out var kv) ? kv.GetString() ?? "bush" : "bush",
                                Hp = he.TryGetProperty("hp", out var hv) ? hv.GetInt32() : 1,
                                MaxHp = he.TryGetProperty("max_hp", out var mv) ? mv.GetInt32() : 1,
                                Has = !he.TryGetProperty("has", out var hov) || hov.GetBoolean(),
                                ReadyAt = he.TryGetProperty("ready_at", out var rv) ? rv.GetDouble() : 0,
                                SpawnedAt = he.TryGetProperty("spawned_at", out var sv) ? sv.GetDouble() : 0,
                            };
                        }
                        catch { /* повреждённая запись — пропустить */ }
                    }
                }
    
                // Квесты отряда
                if (root.TryGetProperty("quests", out var quests) && quests.ValueKind == JsonValueKind.Array)
                {
                    Quests.Active.Clear();
                    foreach (var qe in quests.EnumerateArray())
                    {
                        string key = qe.TryGetProperty("key", out var qk) ? qk.GetString() ?? "" : "";
                        if (key.Length == 0) continue;
                        var def = QuestData.Get(key);
                        Quests.Active[key] = new QuestState
                        {
                            Progress = qe.TryGetProperty("progress", out var pr) ? pr.GetInt32() : 0,
                            Count = qe.TryGetProperty("count", out var cn) ? cn.GetInt32() : def?.Count ?? 1,
                            Generated = def?.Generated ?? false,
                            Type = def?.Type ?? "",
                            Target = def?.Target ?? "",
                            Name = def?.Name ?? "",
                            Desc = def?.Desc ?? "",
                            RewardGold = def?.RewardGold ?? 0,
                            RewardXp = def?.RewardXp ?? 0,
                        };
                    }
                }

                // Остальной журнал квестов (available/completed/turned_in —
                // опционально, поля появились вместе с квестом «Эхо руин»).
                Quests.Available.Clear();
                Quests.Completed.Clear();
                Quests.TurnedIn.Clear();
                if (root.TryGetProperty("quests_available", out var qAvailable)
                    && qAvailable.ValueKind == JsonValueKind.Array)
                    foreach (var v in qAvailable.EnumerateArray())
                        Quests.Available.Add(v.GetString() ?? "");
                if (root.TryGetProperty("quests_completed", out var qCompleted)
                    && qCompleted.ValueKind == JsonValueKind.Array)
                    foreach (var v in qCompleted.EnumerateArray())
                        Quests.Completed.Add(v.GetString() ?? "");
                if (root.TryGetProperty("quests_turned_in", out var qTurnedIn)
                    && qTurnedIn.ValueKind == JsonValueKind.Array)
                    foreach (var v in qTurnedIn.EnumerateArray())
                        Quests.TurnedIn.Add(v.GetString() ?? "");
                // Доска дозаполняется статическими квестами: у сейвов без
                // quests_available список available пуст. AddAvailable не
                // трогает active/completed/turned_in — дублей не будет.
                Quests.PopulateBoard();
    
                // Квест «Эхо руин»: сейвы, сделанные до появления квеста,
                // записок на руинах не содержат — досыпаем недостающие
                // (идемпотентно, уже лежащие не дублируются).
                SpawnRuinsEchoNotes(Overworld);

                // Мир сервера (#17): позиции NPC по всем картам — после
                // донора/спавна (replaced map) и восстановления этажей.
                // NPC ищется по (карта, NpcType/имя); отсутствующий на карте
                // ключ (торговец/доска/горожанин) досоздаётся — FloorFromData
                // восстанавливает NPC, но заменённая карта могла остаться без
                // торговца. Поля опциональны — старые сейвы читаются как раньше.
                if (root.TryGetProperty("npc_positions", out var npcPositions)
                    && npcPositions.ValueKind == JsonValueKind.Array)
                {
                    foreach (var ne in npcPositions.EnumerateArray())
                    {
                        try
                        {
                            string mapId = ne.TryGetProperty("map", out var mid)
                                ? mid.GetString() ?? "" : "";
                            string key = ne.TryGetProperty("key", out var nkey)
                                ? nkey.GetString() ?? "" : "";
                            int nx = ne.TryGetProperty("x", out var nxv) ? nxv.GetInt32() : -1;
                            int ny = ne.TryGetProperty("y", out var nyv) ? nyv.GetInt32() : -1;
                            if (key.Length == 0 || nx < 0 || ny < 0) continue;
                            var target = ResolveMapById(mapId);
                            if (target == null) continue;

                            var npc = target.Monsters.FirstOrDefault(m => m.IsNpc
                                && (m.NpcType == key || m.Name == key))
                                ?? CreateNpcByKey(target, key);
                            if (npc == null) continue;

                            int cx = Math.Clamp(nx, 0, target.W - 1);
                            int cy = Math.Clamp(ny, 0, target.H - 1);
                            // Как при спавне: под NPC расчищается стена.
                            if (target.Tiles[cy][cx] == Tile.Wall)
                                target.Tiles[cy][cx] = Tile.Floor;
                            npc.X = cx;
                            npc.Y = cy;
                        }
                        catch { /* повреждённая запись — пропустить */ }
                    }
                }

                // Сохранённые игроки (для восстановления при повторном входе)
                SavedPlayers.Clear();
                var playersPath = Path.Combine(Config.DataDir, "savegame_mp_players.json");
                if (File.Exists(playersPath))
                {
                    string playersText = File.ReadAllText(playersPath);
                    string playersHashPath = playersPath + ".sha256";
                    if (File.Exists(playersHashPath))
                    {
                        string expected = File.ReadAllText(playersHashPath).Trim();
                        string actual = Hex(NetCompat.Sha256(Encoding.UTF8.GetBytes(playersText)));
                        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                        {
                            LastPersistenceError = "LoadWorld: checksum players mismatch — файл повреждён";
                            return false;
                        }
                    }
                    using var pdoc = JsonDocument.Parse(playersText);
                    foreach (var pe in pdoc.RootElement.EnumerateObject())
                        SavedPlayers[int.Parse(pe.Name)] = JsonSerializer
                            .Deserialize<Dictionary<string, object?>>(pe.Value.GetRawText())
                            ?? new Dictionary<string, object?>();
                }
    
                Rules.InitActionTimers(CurrentMap.Monsters);
                AddEvent("Мир загружен из сохранения.");
                LastPersistenceError = null;
                return true;
            }
            catch (Exception ex)
            {
                LastPersistenceError = $"LoadWorld: {ex.Message}";
                System.Diagnostics.Debug.WriteLine(LastPersistenceError);
                return false;
            }
        }

        /// <summary>
        /// Население заменённой карты (LoadWorld, несовпадение размеров
        /// сохранения). Новый Dungeon пуст — одни стены, и монстры из сейва
        /// не с кем матчить. Генерируем «донора» того же типа теми же
        /// методами, что при обычном старте (WorldGen / Locations /
        /// DungeonGen), и переносим его монстров/NPC/сток на карту с
        /// сохранёнными тайлами. Оверворлд дополнительно получает NPC
        /// через SpawnWorldNpcsOn — их донор не создаёт.
        /// </summary>
        private void PopulateReplacedMap(Dungeon map, string? locationKey)
        {
            try
            {
                Dungeon donor;
                bool overworldNpcs;
                if (_worldMode == "dungeon")
                {
                    // Торговец, доска заданий и монстры этажа + сток лавки
                    donor = DungeonGen.Generate(Math.Max(1, Depth), null, AveragePartyLevel());
                    overworldNpcs = false;
                }
                else if (!string.IsNullOrEmpty(locationKey)
                         && Locations.All.ContainsKey(locationKey))
                {
                    donor = Locations.GenerateLocation(locationKey);
                    overworldNpcs = false;
                }
                else
                {
                    donor = WorldGen.GenerateOverworld();
                    overworldNpcs = true;
                }

                // Сток торговца (подземелье); у оверворлда/локации его нет
                map.MerchantStock = donor.MerchantStock;
                map.MerchantReroll = donor.MerchantReroll;

                foreach (var e in donor.Monsters)
                {
                    int x = Math.Clamp(e.X, 0, map.W - 1);
                    int y = Math.Clamp(e.Y, 0, map.H - 1);
                    if (e.IsNpc)
                    {
                        // NPC ставим как при обычном старте: под ним
                        // расчищается стена (SpawnWorldNpcsOn)
                        if (map.Tiles[y][x] == Tile.Wall) map.Tiles[y][x] = Tile.Floor;
                        e.X = x;
                        e.Y = y;
                        map.Monsters.Add(e);
                    }
                    else
                    {
                        // Дикого монстра не оставляем в стене — ищем пол рядом
                        if (!NearbyFloor(map, ref x, ref y)) continue;
                        e.X = x;
                        e.Y = y;
                        map.Monsters.Add(e);
                    }
                }

                if (overworldNpcs)
                    SpawnWorldNpcsOn(map);
            }
            catch
            {
                // Донор-генерация не удалась — загрузка продолжается,
                // но карта останется без населения
            }
        }

        /// <summary>
        /// Карта по идентификатору из секции npc_positions MP-сейва (#17):
        /// «overworld» | «dungeon:&lt;depth&gt;» | «loc:&lt;key&gt;»; неизвестный
        /// идентификатор (карта не посещалась/не восстановилась) — null.
        /// </summary>
        private Dungeon? ResolveMapById(string mapId)
        {
            if (mapId == "overworld") return Overworld;
            if (mapId.StartsWith("dungeon:", StringComparison.Ordinal)
                && int.TryParse(mapId["dungeon:".Length..], out int dep)
                && _floorCache.TryGetValue(dep, out var floor))
                return floor;
            if (mapId.StartsWith("loc:", StringComparison.Ordinal)
                && _locationCache.TryGetValue(mapId["loc:".Length..], out var loc))
                return loc;
            return null;
        }

        /// <summary>
        /// Досоздать NPC по ключу сейва на карте, где его не оказалось
        /// (LoadWorld, #17): торговец/доска/старейшина/горожанин из CityData.
        /// Позицию проставит вызывающий код (npc_positions). Неизвестный
        /// ключ — null (запись пропускается).
        /// </summary>
        private static Entity? CreateNpcByKey(Dungeon map, string key)
        {
            int cx = map.W / 2, cy = map.H / 2;
            if (key == "merchant")
                return new Entity(cx, cy, 10, 10, 0, 0, "Merchant", 'M',
                    Config.ColMerch, 0)
                { IsNpc = true, IsMerchant = true, NpcType = "merchant" };
            if (key == "quest_board")
                return new Entity(cx, cy, 1, 1, 0, 0, "Доска заданий", 'B',
                    new Microsoft.Xna.Framework.Color(206, 170, 96), 0)
                { IsNpc = true, NpcType = "quest_board" };
            if (key == "elder")
                return new Entity(cx, cy, 1, 1, 0, 0, "Старейшина Алдос", 'E',
                    new Microsoft.Xna.Framework.Color(180, 160, 100), 0)
                { IsNpc = true, NpcType = "elder" };
            if (CityData.Npcs.TryGetValue(key, out var def))
                return new Entity(def.Pos.X, def.Pos.Y, 10, 10, 0, 0, def.Name,
                    def.Ch.Length > 0 ? def.Ch[0] : '?', def.Color, 0)
                { IsNpc = true, NpcType = key };
            return null;
        }

        /// <summary>Ближайший проходимый тайл в квадрате радиуса 3.</summary>
        private static bool NearbyFloor(Dungeon map, ref int x, ref int y)
        {
            if (map.IsWalkable(x, y)) return true;
            for (int r = 1; r <= 3; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= map.W || ny >= map.H) continue;
                        if (map.IsWalkable(nx, ny))
                        {
                            x = nx;
                            y = ny;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Квест «Эхо руин» в MP: гарантированные записки lore_note_1..3 в
        /// Руинах древнего города (биом «dead», Overworld.CityRuinsRect).
        /// Мир MP генерируется/загружается без привязки к квесту (WorldGen
        /// вне зоны правки), а сейвы, сделанные до появления квеста, записок
        /// вообще не содержат — досыпаем недостающие при создании мира и в
        /// LoadWorld. Идемпотентно: уже лежащие записки не дублируются,
        /// три ключа кладутся по одному на свободную клетку (Items не
        /// затираются). Пол ищется helper'ом NearbyFloor — точка может
        /// попасть в стену руин; запасной круг — клетки биома «dead»
        /// (Overworld.BiomeAt) на случай карты меньше стандартной.
        /// </summary>
        private void SpawnRuinsEchoNotes(Dungeon map)
        {
            string[] notes = { "lore_note_1", "lore_note_2", "lore_note_3" };
            var present = new HashSet<string>(map.Items.Values);
            // Детерминированно от зерна мира: одинаковый мир даёт одинаковые
            // места записок, а локальный Random не делится между потоками.
            var rng = new Random(Config.WorldSeed ^ map.W ^ (map.H << 16));
            var taken = new HashSet<(int, int)>();
            var (rx, ry, rw, rh) = Aethelgard.World.Overworld.CityRuinsRect;

            foreach (string note in notes)
            {
                if (present.Contains(note)) continue;

                // 1) Прямоугольник руин: случайная точка + вытягивание на пол.
                bool placed = false;
                for (int attempt = 0; attempt < 200 && !placed; attempt++)
                {
                    int x = rx + rng.Next(Math.Max(1, rw));
                    int y = ry + rng.Next(Math.Max(1, rh));
                    if (x < 0 || y < 0 || x >= map.W || y >= map.H) continue;
                    if (!NearbyFloor(map, ref x, ref y)) continue;
                    if (taken.Contains((x, y)) || map.Items.ContainsKey((x, y))) continue;
                    map.Items[(x, y)] = note;
                    taken.Add((x, y));
                    placed = true;
                }

                // 2) Запасной поиск по биому «dead» (заменённая по размеру
                //    карта может остаться без руин в границах).
                for (int attempt = 0; attempt < 200 && !placed; attempt++)
                {
                    int x = rng.Next(map.W), y = rng.Next(map.H);
                    if (Aethelgard.World.Overworld.BiomeAt(x, y) != "dead") continue;
                    if (!NearbyFloor(map, ref x, ref y)) continue;
                    if (taken.Contains((x, y)) || map.Items.ContainsKey((x, y))) continue;
                    map.Items[(x, y)] = note;
                    taken.Add((x, y));
                    placed = true;
                }
            }
        }
    
        /// <summary>
        /// Восстановить сохранённого игрока по PID (вызывается из AddPlayer).
        /// </summary>
        public void RestoreSavedPlayer(int pid, Player player)
        {
            if (!SavedPlayers.TryGetValue(pid, out var s)) return;
            try
            {
                player.ClassKey = s.TryGetValue("class_key", out var ck) ? ck?.ToString() ?? player.ClassKey : player.ClassKey;
                player.ClassName = s.TryGetValue("class_name", out var cn) ? cn?.ToString() ?? player.ClassName : player.ClassName;
                player.ClassTier = s.TryGetValue("class_tier", out var ct) ? int.Parse(ct?.ToString() ?? "1") : player.ClassTier;
                player.ClassPath = ClassData.DefaultClassPath(player.ClassKey);
                // без сохранённого счётчика повышений (старый сейв) — по тиру:
                // иначе Т2 повышался бы дальше с ур. 5 вместо 15
                player.ClassChanges = s.TryGetValue("class_changes", out var cch)
                    ? int.Parse(cch?.ToString() ?? "0") : Math.Max(0, player.ClassTier - 1);
                player.Level = s.TryGetValue("level", out var lv) ? int.Parse(lv?.ToString() ?? "1") : player.Level;
                player.Xp = s.TryGetValue("xp", out var xp) ? int.Parse(xp?.ToString() ?? "0") : player.Xp;
                player.Gold = s.TryGetValue("gold", out var gd) ? int.Parse(gd?.ToString() ?? "0") : player.Gold;
                player.Hp = s.TryGetValue("hp", out var hp) ? int.Parse(hp?.ToString() ?? "1") : player.Hp;
                player.Mana = s.TryGetValue("mana", out var mn) ? int.Parse(mn?.ToString() ?? "0") : player.Mana;
                player.Str = s.TryGetValue("str", out var st) ? int.Parse(st?.ToString() ?? "5") : player.Str;
                player.Agi = s.TryGetValue("agi", out var ag) ? int.Parse(ag?.ToString() ?? "5") : player.Agi;
                player.Vit = s.TryGetValue("vit", out var vt) ? int.Parse(vt?.ToString() ?? "5") : player.Vit;
                player.Luk = s.TryGetValue("luk", out var lk) ? int.Parse(lk?.ToString() ?? "5") : player.Luk;
                player.DfStat = s.TryGetValue("df_stat", out var df) ? int.Parse(df?.ToString() ?? "5") : player.DfStat;
                player.IntStat = s.TryGetValue("int", out var it) ? int.Parse(it?.ToString() ?? "5") : player.IntStat;
                if (s.TryGetValue("inventory", out var inv))
                {
                    var items = JsonSerializer.Deserialize<Dictionary<string, int>>(((JsonElement?)inv)?.GetRawText() ?? "{}");
                    if (items != null) player.Inventory = items;
                }
                if (s.TryGetValue("equipment", out var eq) && eq is JsonElement eqEl)
                {
                    var eqDict = JsonSerializer.Deserialize<Dictionary<string, string?>>(eqEl.GetRawText());
                    if (eqDict != null)
                    {
                        player.Weapon = eqDict.GetValueOrDefault("weapon");
                        player.Armor = eqDict.GetValueOrDefault("armor");
                        player.Head = eqDict.GetValueOrDefault("head");
                        player.Legs = eqDict.GetValueOrDefault("legs");
                        player.Boots = eqDict.GetValueOrDefault("boots");
                    }
                }
                int skillRefund = 0;
                if (s.TryGetValue("skill_nodes", out var sn) && sn is JsonElement snEl)
                {
                    var nodes = JsonSerializer.Deserialize<List<string>>(snEl.GetRawText());
                    if (nodes != null)
                    {
                        // Миграция старых сейвов (parity SaveSystem.ApplyLoad):
                        // легаси-ключи узлов «w_0..w_11»/«m_*»/«r_*»/«a_*» →
                        // «<archetype>:<idx>»; за выброшенные легаси-ключи
                        // возвращаются очки.
                        var (migratedNodes, refund) = SaveSystem.MigrateLearnedNodes(nodes);
                        player.LearnedNodes = new HashSet<string>(migratedNodes);
                        skillRefund = refund;
                    }
                }
                if (s.TryGetValue("skill_points", out var sp))
                    player.SkillPoints = int.Parse(sp?.ToString() ?? "0") + skillRefund;
                else
                    player.SkillPoints += skillRefund;
                if (s.TryGetValue("blueprints", out var bp) && bp is JsonElement bpEl)
                {
                    var bps = JsonSerializer.Deserialize<List<string>>(bpEl.GetRawText());
                    if (bps != null) player.Blueprints = new HashSet<string>(bps);
                }
                // Трофеи/титул/репутация (опциональные поля MP-сейва, см.
                // SaveWorld): репутация задаёт скидку Скупщика Клыка, трофеи —
                // награды боссов и лор-квестов.
                if (s.TryGetValue("goblin_rep", out var gr))
                    player.GoblinRep = int.Parse(gr?.ToString() ?? "0");
                if (s.TryGetValue("trophies", out var tr))
                    player.Trophies = int.Parse(tr?.ToString() ?? "0");
                if (s.TryGetValue("boss_trophies", out var bt) && bt is JsonElement btEl)
                {
                    var bossKeys = JsonSerializer.Deserialize<List<string>>(btEl.GetRawText());
                    if (bossKeys != null) player.BossTrophies = new HashSet<string>(bossKeys);
                }
                if (s.TryGetValue("title", out var ti))
                    player.Title = ti?.ToString() ?? "";
                player.Recalc();
            }
            catch
            {
                // повреждённая запись игрока — оставляем нового
            }
        }
    }
}
