using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Screens = Aethelgard.Systems.ScreenMode;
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
    /// Мультиплеерная часть GameController: старт/стоп сессии, ввод в MP
    /// и применение снапшотов. Вынесена из god-класса отдельным partial-файлом.
    /// </summary>
    public partial class GameController
    {

        // ── Multiplayer ──

        /// <summary>
        /// Старт MP-игры как клиент (подключение к чужому серверу).
        /// </summary>
        public void StartMultiplayer(GameClient client, string classKey)
        {
            MpClient = client;
            IsMultiplayer = true;
            ScreenMode = Screens.MpGame;
            Player = new Player(string.IsNullOrEmpty(classKey) ? "warrior" : classKey);
        }

        /// <summary>
        /// Стать хостом: поднять сервер, при продолжении — загрузить мир из
        /// сейва (menu_multiplayer: «Продолжить игру»), иначе — новая игра.
        /// Класс выбирается на class_select (python: хост всегда выбирает класс).
        /// </summary>
        public bool StartMpHost(bool freshStart, string classKey)
        {
            var session = MpConnector.StartHost(freshStart, classKey);
            if (session == null) return false;
            MpServer = session.Value.Server;
            StartMultiplayer(session.Value.Client, classKey);
            return true;
        }

        /// <summary>
        /// Подключиться к хосту по адресу "host:port" (menu_mp_join).
        /// </summary>
        public bool StartMpJoin(string hostPort)
        {
            var client = MpConnector.Join(hostPort);
            if (client == null) return false;
            StartMultiplayer(client, "warrior");
            return true;
        }

        /// <summary>Отключиться от MP-сессии и остановить сервер хоста.</summary>
        public void StopMultiplayer()
        {
            MpClient?.Disconnect();
            MpClient = null;
            MpServer?.Stop();
            MpServer = null;
            IsMultiplayer = false;
            MpSnapshot = null;
            MpPanel = "";
            ChatLog.Clear();
            CloseChatInput();
            // Дедупликаторы и интерполяция: без сброса повторный вход в MP
            // терял бы новые события и лерпил от позиций прошлой сессии
            _seenMpChat.Clear();
            _seenMpEvents.Clear();
            MpPrevPlayerPos.Clear();
            MpSinceSnapshot = 0f;
            _lastMpSnapshotForRender = null;
            MpPopupPid = null;
            MpPopupName = "";
        }

        /// <summary>
        /// Открытая панель MP-клиента: "" | "inventory" | "stats" | "skills" |
        /// "quests" | "shop" — те же экраны, что в синглплеере (I/C/N/L/B).
        /// </summary>
        public string MpPanel = "";
        public int MpPage = 0;          // инвентарь: страница по 8 слотов
        public int MpShopPage = 0;      // магазин: страница по 9
        public bool MpShopSell = false; // магазин: режим продажи
        public bool MpSkillCast = false;// навыки: false — учить (1–7), true — кастовать (1–8)
        public int MpTradeSel = 0;      // обмен: выбранный предмет моего предложения

        /// <summary>
        /// Handle input in multiplayer mode — send to server.
        /// Клавиши повторяют синглплеер: WASD/Space/F/E/T/H/M/P, панели I/C/N/L/B,
        /// хотбар 1–8, дуэль Z, ожидание X, чат Y/Enter, сохранение мира F5.
        /// </summary>
        private void HandleMpInput(KeyboardState keys, KeyboardState prevKeys)
        {
            if (MpClient == null) return;
            var snap = MpSnapshot;
            var my = snap?.Players.FirstOrDefault(p => p.Pid == snap.MyPid);
            bool shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);

            // ── Ввод чата ──
            // Общая строка ввода с SP (EditChatLine): TextInput из Unity
            // понимает русскую раскладку, TextKeyMap — фолбэк.
            if (ChatInputOpen)
            {
                bool submit, cancel;
                EditChatLine(keys, prevKeys, ref ChatLogInput, shift, out submit, out cancel);
                if (submit || cancel)
                {
                    if (submit && ChatLogInput.Trim().Length > 0)
                    {
                        string line = ChatLogInput.Trim();
                        MpClient.SendChat(line);
                        ChatLog.Add($"[me] {line}");
                    }
                    CloseChatInput();
                }
                return;
            }

            // Чат: Y или Enter
            if ((keys.IsKeyDown(Keys.Y) && !prevKeys.IsKeyDown(Keys.Y))
                || (keys.IsKeyDown(Keys.Enter) && !prevKeys.IsKeyDown(Keys.Enter)))
            {
                OpenChatInput();
                return;
            }

            if (snap == null || my == null) return;

            // Окно обмена открывается и закрывается снапшотом
            // (net/view.py:_apply_trade).
            if (snap.Trade != null && snap.Trade.Players.Contains(snap.MyPid))
            {
                if (MpPanel == "") { MpPanel = Screens.Trade; MpTradeSel = 0; }
            }
            else if (MpPanel == Screens.Trade)
            {
                MpPanel = "";
            }

            // ── Панели (экраны MP дублируют SP-экраны) ──
            if (MpPanel != "")
            {
                HandleMpPanelInput(keys, prevKeys, snap, my, shift);
                return;
            }

            // Открытие панелей — те же клавиши, что в сингле
            if (keys.IsKeyDown(Keys.I) && !prevKeys.IsKeyDown(Keys.I))
            { MpPanel = Screens.Inventory; MpPage = 0; return; }
            if (keys.IsKeyDown(Keys.C) && !prevKeys.IsKeyDown(Keys.C))
            { MpPanel = Screens.Stats; return; }
            if (keys.IsKeyDown(Keys.N) && !prevKeys.IsKeyDown(Keys.N))
            { MpPanel = Screens.Skills; MpSkillCast = false; return; }
            if (keys.IsKeyDown(Keys.L) && !prevKeys.IsKeyDown(Keys.L))
            { MpPanel = Screens.Quests; return; }
            if (keys.IsKeyDown(Keys.B) && !prevKeys.IsKeyDown(Keys.B))
            { MpPanel = Screens.Shop; MpShopPage = 0; MpShopSell = false; return; }

            // Движение
            int dx = 0, dy = 0;
            if (keys.IsKeyDown(Keys.W) || keys.IsKeyDown(Keys.Up)) dy = -1;
            else if (keys.IsKeyDown(Keys.S) || keys.IsKeyDown(Keys.Down)) dy = 1;
            else if (keys.IsKeyDown(Keys.A) || keys.IsKeyDown(Keys.Left)) dx = -1;
            else if (keys.IsKeyDown(Keys.D) || keys.IsKeyDown(Keys.Right)) dx = 1;

            if ((dx != 0 || dy != 0) && _moveCooldown <= 0)
            {
                MpClient.SendInput(dx, dy);
                _moveCooldown = Config.PlayerMoveCooldown;
            }

            // Атака (Space)
            if (keys.IsKeyDown(Keys.Space) && !prevKeys.IsKeyDown(Keys.Space))
                MpClient.SendAttack();

            // Лестницы/выход/ворота (F — как в сингле)
            if (keys.IsKeyDown(Keys.F) && !prevKeys.IsKeyDown(Keys.F))
                MpClient.SendUseStairs();

            // Добыча ресурса (E — как в сингле): смежный живой узел из снапшота
            if (keys.IsKeyDown(Keys.E) && !prevKeys.IsKeyDown(Keys.E))
            {
                foreach (var node in snap.Harvests)
                {
                    if (Math.Max(Math.Abs(node.X - my.X), Math.Abs(node.Y - my.Y)) <= 1)
                    {
                        MpClient.SendHarvest(node.X, node.Y);
                        break;
                    }
                }
            }

            // Поговорить с NPC (T — как в сингле): смежный NPC по NpcType
            if (keys.IsKeyDown(Keys.T) && !prevKeys.IsKeyDown(Keys.T))
            {
                foreach (var npc in snap.Npcs)
                {
                    if (!string.IsNullOrEmpty(npc.NpcType)
                        && Math.Max(Math.Abs(npc.X - my.X), Math.Abs(npc.Y - my.Y)) <= 1)
                    {
                        MpClient.SendQuestTalk(npc.NpcType);
                        break;
                    }
                }
            }

            // Быстрое зелье (H — как в сингле)
            if (keys.IsKeyDown(Keys.H) && !prevKeys.IsKeyDown(Keys.H))
                MpClient.SendUsePotion();

            // Ожидание хода (X — net/core.py:wait)
            if (keys.IsKeyDown(Keys.X) && !prevKeys.IsKeyDown(Keys.X))
                MpClient.SendWait();

            // Дуэль (Z — net/core.py:duel_request): ближайший другой игрок
            if (keys.IsKeyDown(Keys.Z) && !prevKeys.IsKeyDown(Keys.Z))
            {
                int bestPid = -1, bestDist = int.MaxValue;
                foreach (var p in snap.Players)
                {
                    if (p.Pid == snap.MyPid) continue;
                    int d = Math.Max(Math.Abs(p.X - my.X), Math.Abs(p.Y - my.Y));
                    if (d < bestDist) { bestDist = d; bestPid = p.Pid; }
                }
                if (bestPid >= 0) MpClient.SendDuelRequest(bestPid);
            }

            // Обмен (G — соседняя с Z клавиша; в python обмен вызывается кликом
            // по игроку): предложение обмена ближайшему игроку в клетке рядом.
            if (keys.IsKeyDown(Keys.G) && !prevKeys.IsKeyDown(Keys.G))
            {
                int bestPid = -1, bestDist = int.MaxValue;
                foreach (var p in snap.Players)
                {
                    if (p.Pid == snap.MyPid) continue;
                    int d = Math.Max(Math.Abs(p.X - my.X), Math.Abs(p.Y - my.Y));
                    if (d < bestDist) { bestDist = d; bestPid = p.Pid; }
                }
                if (bestPid >= 0 && bestDist <= 1) MpClient.SendTrade(bestPid, "request");
            }

            // Повышение класса (P — как в сингле)
            if (keys.IsKeyDown(Keys.P) && !prevKeys.IsKeyDown(Keys.P))
                MpClient.SendPromote();

            // Хотбар 1–8 (как в сингле): использовать назначенный предмет
            for (int i = 0; i < 8 && i < my.Quickbar.Length; i++)
            {
                var key = Keys.D1 + i;
                if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key)
                    && !shift && my.Quickbar[i] != null)
                {
                    MpClient.SendUseItem(my.Quickbar[i]!);
                }
            }

            // Сохранение мира хостом (F5 — аналог быстрого сохранения)
            if (keys.IsKeyDown(Keys.F5) && !prevKeys.IsKeyDown(Keys.F5))
                MpClient.SendSaveWorld();
        }

        /// <summary>
        /// Ввод на открытой MP-панели: раскладка клавиш повторяет
        /// HandleInventoryInput / HandleStatsInput / HandleSkillsInput /
        /// HandleQuestInput / HandleShopInput синглплеера.
        /// </summary>
        private void HandleMpPanelInput(KeyboardState keys, KeyboardState prevKeys,
            Snapshot snap, Snapshot.PlayerState my, bool shift)
        {
            // Esc / повторная клавиша панели — закрыть
            if (keys.IsKeyDown(Keys.Escape) && !prevKeys.IsKeyDown(Keys.Escape))
            { MpPanel = ""; return; }

            switch (MpPanel)
            {
                case Screens.Inventory:
                {
                    if (keys.IsKeyDown(Keys.I) && !prevKeys.IsKeyDown(Keys.I))
                    { MpPanel = ""; return; }

                    // Q/E — страницы (как в SP)
                    if (keys.IsKeyDown(Keys.Q) && !prevKeys.IsKeyDown(Keys.Q))
                        MpPage = Math.Max(0, MpPage - 1);
                    if (keys.IsKeyDown(Keys.E) && !prevKeys.IsKeyDown(Keys.E))
                        MpPage++;

                    // U/V/H/B/N — снять weapon/armor/head/legs/boots (как в SP)
                    var unequips = new (Keys Key, string Slot)[]
                    {
                        (Keys.U, "weapon"), (Keys.V, "armor"), (Keys.H, "head"),
                        (Keys.B, "legs"), (Keys.N, "boots"),
                    };
                    foreach (var (key, slot) in unequips)
                    {
                        if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key))
                        {
                            MpClient!.SendUnequip(slot);
                            return;
                        }
                    }

                    var items = my.Inventory.Keys.ToList();
                    // Shift+1–8 — назначить предмет в хотбар (как в SP)
                    if (shift)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            var key = Keys.D1 + i;
                            int idx = MpPage * 8 + i;
                            if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key)
                                && idx < items.Count)
                                MpClient!.SendQuickbar(i, items[idx]);
                        }
                        return;
                    }

                    // 1–8 — использовать/экипировать предмет (как в SP)
                    for (int i = 0; i < 8; i++)
                    {
                        var key = Keys.D1 + i;
                        int idx = MpPage * 8 + i;
                        if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key)
                            && idx < items.Count)
                            MpClient!.SendUseItem(items[idx]);
                    }
                    break;
                }

                case Screens.Stats:
                {
                    if (keys.IsKeyDown(Keys.C) && !prevKeys.IsKeyDown(Keys.C))
                    { MpPanel = ""; return; }
                    // 1–6 — вложить очко (str/agi/vit/luk/df/int, как в SP)
                    string[] stats = { "str", "agi", "vit", "luk", "df_stat", "int" };
                    for (int i = 0; i < 6; i++)
                    {
                        var key = Keys.D1 + i;
                        if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key))
                            MpClient!.SendAllocateStat(stats[i]);
                    }
                    break;
                }

                case Screens.Skills:
                {
                    if (keys.IsKeyDown(Keys.N) && !prevKeys.IsKeyDown(Keys.N))
                    { MpPanel = ""; return; }

                    // Q/E — переключение «учить / кастовать» (как табы в SP)
                    if ((keys.IsKeyDown(Keys.Q) && !prevKeys.IsKeyDown(Keys.Q))
                        || (keys.IsKeyDown(Keys.E) && !prevKeys.IsKeyDown(Keys.E)))
                        MpSkillCast = !MpSkillCast;

                    // P — повышение класса (как в SP)
                    if (keys.IsKeyDown(Keys.P) && !prevKeys.IsKeyDown(Keys.P))
                    {
                        MpClient!.SendPromote();
                        return;
                    }

                    if (!MpSkillCast)
                    {
                        // 1–7 — изучить узел (как HandleSkillsInput в SP)
                        for (int i = 0; i < 7; i++)
                        {
                            var key = Keys.D1 + i;
                            if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key))
                                MpClient!.SendLearnNode(i);
                        }
                    }
                    else
                    {
                        // 1–8 — применить активный навык (как F1–F8 в SP)
                        for (int i = 0; i < 8; i++)
                        {
                            var key = Keys.D1 + i;
                            if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key))
                                MpClient!.SendSkill(i);
                        }
                    }
                    break;
                }

                case Screens.Quests:
                {
                    if (keys.IsKeyDown(Keys.L) && !prevKeys.IsKeyDown(Keys.L))
                    { MpPanel = ""; return; }
                    // 1–9: принять доступный / сдать выполненный (как в SP)
                    var available = snap.QuestBoard.Where(q => q.State == "available").ToList();
                    var completed = snap.QuestBoard.Where(q => q.State == "completed").ToList();
                    for (int i = 0; i < 9; i++)
                    {
                        var key = Keys.D1 + i;
                        if (!keys.IsKeyDown(key) || prevKeys.IsKeyDown(key)) continue;
                        if (i < available.Count)
                            MpClient!.SendQuest(available[i].Key, true);
                        else
                        {
                            int cIdx = i - available.Count;
                            if (cIdx < completed.Count)
                                MpClient!.SendQuest(completed[cIdx].Key, false);
                        }
                    }
                    break;
                }

                case Screens.Shop:
                {
                    if (keys.IsKeyDown(Keys.B) && !prevKeys.IsKeyDown(Keys.B))
                    { MpPanel = ""; return; }

                    // S — купить/продать (как в SP)
                    if (keys.IsKeyDown(Keys.S) && !prevKeys.IsKeyDown(Keys.S))
                    { MpShopSell = !MpShopSell; MpShopPage = 0; }

                    // Left/Right — страницы (как в SP)
                    if (keys.IsKeyDown(Keys.Left) && !prevKeys.IsKeyDown(Keys.Left))
                        MpShopPage = Math.Max(0, MpShopPage - 1);
                    if (keys.IsKeyDown(Keys.Right) && !prevKeys.IsKeyDown(Keys.Right))
                        MpShopPage++;

                    // R — реролл стока торговца (как в SP)
                    if (keys.IsKeyDown(Keys.R) && !prevKeys.IsKeyDown(Keys.R))
                        MpClient!.SendReroll();

                    // 1–9 — купить/продать
                    for (int i = 0; i < 9; i++)
                    {
                        var key = Keys.D1 + i;
                        if (!keys.IsKeyDown(key) || prevKeys.IsKeyDown(key)) continue;
                        int idx = MpShopPage * Config.ShopPageSize + i;
                        if (MpShopSell) MpClient!.SendSell(idx);
                        else MpClient!.SendBuy(idx);
                    }
                    break;
                }

                case Screens.Trade:
                {
                    var trade = snap.Trade;
                    if (trade == null) { MpPanel = ""; return; }
                    int myPid = snap.MyPid;
                    int other = trade.Players.FirstOrDefault(p => p != myPid);
                    if (other <= 0) { MpPanel = ""; return; }
                    bool accepted = trade.Accepted.Contains(myPid);

                    // Esc — отмена (decline до подтверждения, cancel после)
                    if (keys.IsKeyDown(Keys.Escape) && !prevKeys.IsKeyDown(Keys.Escape))
                    {
                        MpClient!.SendTrade(other, accepted ? "cancel" : "decline");
                        MpPanel = "";
                        return;
                    }

                    // Y — принять заявку
                    if (!accepted && keys.IsKeyDown(Keys.Y) && !prevKeys.IsKeyDown(Keys.Y))
                    { MpClient!.SendTrade(other, "accept"); return; }

                    if (!accepted) return;

                    var myOffer = trade.Offers.GetValueOrDefault(myPid.ToString())
                        ?? new Dictionary<string, int>();
                    var myKeys = myOffer.Keys.OrderBy(k => k).ToList();
                    if (MpTradeSel >= myKeys.Count) MpTradeSel = Math.Max(0, myKeys.Count - 1);

                    // R — подтвердить (net/core.py:trade_ready)
                    if (keys.IsKeyDown(Keys.R) && !prevKeys.IsKeyDown(Keys.R))
                    { MpClient!.SendTrade(other, "ready"); return; }

                    // Q/E — выбор предмета моего предложения
                    if (keys.IsKeyDown(Keys.Q) && !prevKeys.IsKeyDown(Keys.Q))
                        MpTradeSel = Math.Max(0, MpTradeSel - 1);
                    if (keys.IsKeyDown(Keys.E) && !prevKeys.IsKeyDown(Keys.E))
                        MpTradeSel = Math.Min(myKeys.Count - 1, MpTradeSel + 1);

                    // X — убрать выбранный предмет из предложения
                    if (keys.IsKeyDown(Keys.X) && !prevKeys.IsKeyDown(Keys.X)
                        && myKeys.Count > 0 && MpTradeSel < myKeys.Count)
                    { MpClient!.SendTrade(other, "remove", myKeys[MpTradeSel]); return; }

                    // Золото: C +10 · V −10 · B +100 (в python — кнопки в окне)
                    int myGold = trade.Gold.GetValueOrDefault(myPid.ToString());
                    if (keys.IsKeyDown(Keys.C) && !prevKeys.IsKeyDown(Keys.C)
                        && myGold + 10 <= my.Gold)
                        MpClient!.SendTrade(other, "gold", null, 1, myGold + 10);
                    if (keys.IsKeyDown(Keys.V) && !prevKeys.IsKeyDown(Keys.V)
                        && myGold - 10 >= 0)
                        MpClient!.SendTrade(other, "gold", null, 1, myGold - 10);
                    if (keys.IsKeyDown(Keys.B) && !prevKeys.IsKeyDown(Keys.B)
                        && myGold + 100 <= my.Gold)
                        MpClient!.SendTrade(other, "gold", null, 1, myGold + 100);

                    // 1–9 — добавить предмет из инвентаря (×1)
                    var inv = my.Inventory.Keys.OrderBy(k => k).ToList();
                    for (int i = 0; i < 9 && i < inv.Count; i++)
                    {
                        var key = Keys.D1 + i;
                        if (keys.IsKeyDown(key) && !prevKeys.IsKeyDown(key))
                        { MpClient!.SendTrade(other, "add", inv[i]); return; }
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// Update multiplayer state — fetch latest snapshot.
        /// </summary>
        public void UpdateMp(float dt)
        {
            if (MpClient == null) return;

            // Обрыв связи: сервер упал или нас кикнули — выходим в меню вместо
            // вечного зависания на последнем снапшоте.
            if (!MpClient.Connected)
            {
                LastMessage = string.IsNullOrEmpty(MpClient.ErrorMessage)
                    ? "Соединение потеряно"
                    : MpClient.ErrorMessage;
                ScreenMode = Screens.MenuMultiplayer;
                StopMultiplayer();
                return;
            }

            MpSnapshot = MpClient.GetSnapshot();

            if (MpSnapshot != null)
            {
                // Лог чата целиком синхронизируется со снапшотом (сервер —
                // источник истины), без мерджа через Contains: повторяющиеся
                // сообщения иначе терялись бы навсегда.
                var entries = new List<string>();
                foreach (var chat in MpSnapshot.Chat)
                    entries.Add($"[P{chat.Pid}] {chat.Text}");
                if (entries.Count > 20)
                    entries.RemoveRange(0, entries.Count - 20);
                ChatLog.Clear();
                ChatLog.AddRange(entries);

                // Новые реплики — во вкладку «Общение» журнала
                foreach (var entry in entries)
                    if (_seenMpChat.Add(entry))
                        GameChat.Instance.Social(entry);
                if (_seenMpChat.Count > 400) _seenMpChat.Clear();

                // События сервера (киллы/обмены/квесты) — «Бой» + строка лога
                foreach (var ev in MpSnapshot.Events)
                {
                    if (_seenMpEvents.Add(ev))
                    {
                        ChatLog.Add(ev);
                        GameChat.Instance.Combat(ev);
                    }
                }
                if (_seenMpEvents.Count > 400) _seenMpEvents.Clear();

                // Интерполяция движения (MpRenderer лерпит между снапшотами):
                // на новом снапшоте запоминаем позиции и сбрасываем таймер.
                if (!ReferenceEquals(MpSnapshot, _lastMpSnapshotForRender))
                {
                    MpPrevPlayerPos.Clear();
                    foreach (var p in MpSnapshot.Players)
                        MpPrevPlayerPos[p.Pid] = (p.X, p.Y);
                    MpSinceSnapshot = 0f;
                    _lastMpSnapshotForRender = MpSnapshot;
                }
                else
                    MpSinceSnapshot = Math.Min(MpSinceSnapshot + dt, 0.5f);
            }

            // Message timer
            if (MessageTimer > 0)
                MessageTimer -= dt;

            // Move cooldown
            _moveCooldown -= dt;
        }

    }
}
