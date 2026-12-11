using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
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

namespace Aethelgard.Net
{

    /// <summary>
    /// TCP client for multiplayer.
    /// Ported from Python net/client.py.
    ///
    /// - Connects to server, валидирует хост (_validate_host)
    /// - Токен игрока: ~/.ethelgard_player_id (UUID, chmod 0600)
    /// - Подписывает сообщения HMAC(session_key) из welcome
    /// - Receives snapshots in background thread
    /// </summary>
    public class GameClient
    {
        private TcpClient? _tcp;
        private Stream? _stream;
        private Thread? _recvThread;
        private volatile bool _running;

        public int MyPid { get; private set; } = -1;
        public string? MyToken { get; private set; }
        public Snapshot? LatestSnapshot { get; private set; }
        public string? ErrorMessage { get; private set; }
        public bool Connected => _running && _tcp?.Connected == true;

        private byte[]? _sessionKey;
        private readonly object _snapLock = new();
        private readonly object _sendLock = new();
        private readonly StringBuilder _lineBuf = new();
        private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();

        // ── Дельта тайлов ──
        // Сервер шлёт полную карту только при смене (TilesVersion растёт);
        // пустой Tiles в снапшоте означает «без изменений» — подставляем
        // кэш, чтобы рендеры продолжали читать snap.Tiles.
        private readonly List<string> _tileCache = new();
        private int _tileCacheVersion;

        /// <summary>
        /// Токен игрока: ~/.ethelgard_player_id, при создании chmod 0600
        /// (net/client.py:16-38).
        /// </summary>
        public static string GetOrCreateToken()
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile), ".ethelgard_player_id");
                if (File.Exists(path))
                    return File.ReadAllText(path).Trim();
                string token = Guid.NewGuid().ToString();
                File.WriteAllText(path, token);
                try
                {
                    // .NET Standard 2.1: File.SetUnixFileMode отсутствует (Windows — права не применимы)
                }
                catch { /* Windows — права не применимы */ }
                return token;
            }
            catch { return $"tok_{Environment.TickCount}"; }
        }

        /// <summary>
        /// Валидация хоста: срезает http://, порт, слеши; проверяет IP/имя
        /// (net/client.py:41-71). IPv6: "[::1]:9000" — скобки снимаются,
        /// порт отбрасывается; голый v6-литерал (больше одного ':') — это
        /// хост без порта: срез «порта» по LastIndexOf(':') портил
        /// «2001:db8::1» → «2001:db8:».
        /// </summary>
        public static string ValidateHost(string raw)
        {
            string host = raw.Trim();
            host = host.Replace("http://", "").Replace("https://", "");
            int slash = host.IndexOf('/');
            if (slash >= 0) host = host[..slash];

            if (host.StartsWith('['))
            {
                // Скобочная форма: "[v6]" или "[v6]:порт"; после ']'
                // допускается только ":порт".
                int close = host.IndexOf(']');
                if (close < 0) throw new ArgumentException("Invalid host");
                if (close + 1 < host.Length
                    && (host[close + 1] != ':'
                        || !int.TryParse(host[(close + 2)..], out _)))
                    throw new ArgumentException("Invalid host");
                host = host[1..close];
            }
            else if (host.Count(c => c == ':') > 1)
            {
                // Голый IPv6 без порта (::1, 2001:db8::1) — оставляем как есть
            }
            else
            {
                // IPv4/имя хоста, возможно с ":порт"
                int colon = host.LastIndexOf(':');
                if (colon > 0 && int.TryParse(host[(colon + 1)..], out _))
                    host = host[..colon];
            }

            host = host.Trim();
            if (host.Length == 0) throw new ArgumentException("Empty host");
            if (host.Contains(' ')) throw new ArgumentException("Invalid host");
            return host;
        }

        /// <summary>
        /// Connect to a server.
        /// </summary>
        public bool Connect(string host, int port, string classKey,
            string? password = null, string? token = null)
        {
            try
            {
                host = ValidateHost(host);
                _tcp = new TcpClient();
                _tcp.ReceiveTimeout = 5000;
                _tcp.SendTimeout = 5000;
                // ConnectAsync + таймаут: TcpClient.Connect на недоступный
                // адрес может висеть десятки секунд и замораживать UI.
                if (!_tcp.ConnectAsync(host, port).Wait(5000))
                    throw new TimeoutException("connection timeout");
                // TLS: пароль, токен и снапшоты больше не идут открытым текстом.
                _stream = TlsSupport.WrapClient(_tcp.GetStream(), host, port);
                _tcp.ReceiveTimeout = 0;
                // SendTimeout=0 означал «ждать вечно»: зависший сервер
                // блокировал игровой поток на Write. Ограничиваем запись.
                try { _stream.WriteTimeout = 5000; } catch { }
                _tcp.SendTimeout = 5000;
                _running = true;

                // Send hello with persistent player token
                var hello = new ClientMsg
                {
                    Type = "hello",
                    Class = classKey,
                    Token = token ?? GetOrCreateToken(),
                    ServerPassword = password,
                };
                SendMsg(hello);

                // Start receiving
                _recvThread = new Thread(RecvLoop) { IsBackground = true };
                _recvThread.Start();

                return true;
            }
            catch (Exception e)
            {
                ErrorMessage = e is System.Security.Authentication.AuthenticationException
                    ? "TLS: сертификат сервера отклонён. Проверьте ETHELGARD_TLS_PIN " +
                      "или удалите known_hosts и подтвердите новый отпечаток. " + e.Message
                    : e.Message;
                try { _stream?.Dispose(); } catch { }
                try { _tcp?.Close(); } catch { }
                _stream = null;
                _tcp = null;
                _running = false;
                return false;
            }
        }

        /// <summary>
        /// Disconnect from server.
        /// </summary>
        public void Disconnect()
        {
            _running = false;
            try
            {
                SendMsg(new ClientMsg { Type = "disconnect" });
            }
            catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
        }

        /// <summary>
        /// Send input to server.
        /// </summary>
        public void SendInput(int dx, int dy)
        {
            SendMsg(new ClientMsg { Type = "input", Dx = dx, Dy = dy });
        }

        public void SendAttack()
        {
            SendMsg(new ClientMsg { Type = "input", Attack = true });
        }

        public void SendUseStairs()
        {
            SendMsg(new ClientMsg { Type = "input", UseStairs = true });
        }

        public void SendUsePotion()
        {
            SendMsg(new ClientMsg { Type = "input", UsePotion = true });
        }

        public void SendChat(string text)
        {
            SendMsg(new ClientMsg { Type = "chat", ChatText = text });
        }

        public void SendUseItem(string key) =>
            SendMsg(new ClientMsg { Type = "input", UseItemKey = key });

        public void SendUnequip(string slot) =>
            SendMsg(new ClientMsg { Type = "input", UnequipSlot = slot });

        public void SendAllocateStat(string stat) =>
            SendMsg(new ClientMsg { Type = "input", AllocateStat = stat });

        public void SendCraft(string itemKey, int qty, double accuracy) =>
            SendMsg(new ClientMsg { Type = "input", CraftKey = itemKey, CraftQty = qty,
                CraftAccuracy = accuracy });

        public void SendBuy(int idx) =>
            SendMsg(new ClientMsg { Type = "input", BuyIdx = idx });

        public void SendSell(int idx) =>
            SendMsg(new ClientMsg { Type = "input", SellIdx = idx });

        public void SendReroll() =>
            SendMsg(new ClientMsg { Type = "input", Reroll = true });

        public void SendQuest(string key, bool accept) =>
            SendMsg(new ClientMsg { Type = "input", QuestKey = key,
                QuestAccept = accept, QuestTurnIn = !accept });

        public void SendHarvest(int x, int y) =>
            SendMsg(new ClientMsg { Type = "input", HarvestX = x, HarvestY = y });

        public void SendSkill(int idx) =>
            SendMsg(new ClientMsg { Type = "input", SkillIdx = idx });

        public void SendTrade(int target, string action,
            string? itemKey = null, int count = 1, int gold = 0) =>
            SendMsg(new ClientMsg { Type = "input", TradeTarget = target,
                TradeAction = action, TradeItemKey = itemKey,
                TradeCount = count, TradeGold = gold });

        /// <summary>wait — пропуск хода (net/core.py:wait).</summary>
        public void SendWait() =>
            SendMsg(new ClientMsg { Type = "input", Wait = true });

        /// <summary>duel_request — вызов игрока на дуэль.</summary>
        public void SendDuelRequest(int target) =>
            SendMsg(new ClientMsg { Type = "input", DuelTarget = target });

        /// <summary>quest_talk — разговор с NPC/доской заданий.</summary>
        public void SendQuestTalk(string npcType) =>
            SendMsg(new ClientMsg { Type = "input", QuestTalk = npcType });

        /// <summary>save_world — запрос сохранения MP-мира (хост).</summary>
        public void SendSaveWorld() =>
            SendMsg(new ClientMsg { Type = "save_world" });

        /// <summary>speed — смена скорости серверных часов (MP, #16); null — сброс ×1.</summary>
        public void SendSpeed(float? speed) =>
            SendMsg(new ClientMsg { Type = "speed", Speed = speed });

        /// <summary>Изучить узел дерева навыков по индексу (0–6, как в SP).</summary>
        public void SendLearnNode(int nodeIdx) =>
            SendMsg(new ClientMsg { Type = "input", LearnNodeIdx = nodeIdx });

        /// <summary>Повышение класса (P, change_class).</summary>
        public void SendPromote() =>
            SendMsg(new ClientMsg { Type = "input", Promote = true });

        /// <summary>Назначить предмет в слот хотбара (Shift+1–8 в SP).</summary>
        public void SendQuickbar(int slot, string? itemKey) =>
            SendMsg(new ClientMsg { Type = "input", QuickbarSlot = slot, QuickbarKey = itemKey });

        /// <summary>
        /// Get the latest snapshot (thread-safe). Дельта тайлов: если сервер
        /// прислал пустой Tiles при версии, совпадающей с кэшем, — подставляем
        /// кэшированные строки прямо в снапшот. Мутация на месте сохраняет
        /// ссылочное равенство объектов снапшотов (дедупликация рендера в
        /// GameController), а рендеры продолжают читать snap.Tiles.
        /// </summary>
        public Snapshot? GetSnapshot()
        {
            lock (_snapLock)
            {
                var snap = LatestSnapshot;
                if (snap != null && snap.Tiles.Count == 0 && _tileCache.Count > 0
                    && snap.TilesVersion == _tileCacheVersion)
                {
                    snap.Tiles.AddRange(_tileCache);
                }
                return snap;
            }
        }

        private void RecvLoop()
        {
            var buf = new byte[65536];
            var chars = new char[Encoding.UTF8.GetMaxCharCount(buf.Length)];

            while (_running && _tcp?.Connected == true)
            {
                try
                {
                    int read = _stream!.Read(buf, 0, buf.Length);
                    if (read == 0)
                    {
                        if (_running) ErrorMessage = "Соединение закрыто сервером";
                        break;
                    }

                    // Декодируем через stateful Decoder: иначе многобайтовый
                    // UTF-8 (кириллица) может разорваться между чтениями.
                    _lineBuf.Append(chars, 0, _decoder.GetChars(buf, 0, read, chars, 0));

                    // Как на сервере: строка без \n больше лимита — разрыв,
                    // чтобы битый/злонамеренный сервер не раздувал память.
                    if (_lineBuf.Length > Config.MaxMsgSize)
                    {
                        _running = false;
                        ErrorMessage = "Слишком длинное сообщение от сервера";
                        break;
                    }

                    while (true)
                    {
                        string data = _lineBuf.ToString();
                        int nl = data.IndexOf('\n');
                        if (nl < 0) break;

                        string line = data[..nl];
                        _lineBuf.Remove(0, nl + 1);

                        // Тип пакета определяется по дешёвому признаку, без
                        // исключений как потока управления. Снапшот — только
                        // одна десериализация, ServerMsg — одна.
                        if (Protocol.LooksLikeSnapshot(line))
                        {
                            Snapshot? snap = null;
                            try { snap = Protocol.Deserialize<Snapshot>(line); }
                            catch { }
                            if (snap != null && snap.MyPid > 0)
                            {
                                lock (_snapLock)
                                {
                                    // Дельта тайлов: полный список строк
                                    // приходит только при смене карты
                                    // (TilesVersion растёт) — обновляем кэш.
                                    if (snap.TilesVersion > 0 && snap.Tiles.Count > 0)
                                    {
                                        _tileCache.Clear();
                                        _tileCache.AddRange(snap.Tiles);
                                        _tileCacheVersion = snap.TilesVersion;
                                    }
                                    LatestSnapshot = snap;
                                    // Мир сервера (#17): время/погода сервера
                                    // применяются в Config — рендеры (ночной
                                    // тинт/дождь, часы в HUD) и ночная логика
                                    // расписаний NPC видят их как на хосте.
                                    Config.TimeOfDay = snap.TimeOfDay;
                                    Config.Weather = (Weather)Math.Clamp(
                                        snap.Weather, 0, 2);
                                }
                            }
                            // Битая строка, похожая на снапшот, отбрасывается;
                            // как ServerMsg её парсить бессмысленно.
                            continue;
                        }

                        // Server message
                        try
                        {
                            var msg = Protocol.Deserialize<ServerMsg>(line);
                            if (msg == null) continue;

                            if (msg.Type == "welcome")
                            {
                                MyPid = msg.Pid ?? -1;
                                MyToken = msg.YourToken;
                                // Сессионный ключ для HMAC-подписи
                                if (!string.IsNullOrEmpty(msg.SessionKey))
                                {
                                    try { _sessionKey = Convert.FromBase64String(msg.SessionKey); }
                                    catch { _sessionKey = null; }
                                }
                            }
                            else if (msg.Type == "error")
                            {
                                ErrorMessage = msg.Msg;
                                _running = false;
                            }
                        }
                        catch { }
                    }
                }
                catch (Exception ex)
                {
                    if (_running) ErrorMessage = $"recv: {ex.Message}";
                    break;
                }
            }

            _running = false;
        }

        private void SendMsg(ClientMsg msg)
        {
            if (_stream == null) return;
            lock (_sendLock)
            {
                try
                {
                    // HMAC-подпись сессионным ключом (после hello)
                    if (_sessionKey != null && msg.Type != "hello")
                        msg.Sig = Protocol.Sign(Protocol.SignedPayload(msg), _sessionKey);

                    var json = Protocol.Serialize(msg) + "\n";
                    var bytes = Encoding.UTF8.GetBytes(json);
                    _stream.Write(bytes, 0, bytes.Length);
                }
                catch (Exception ex)
                {
                    ErrorMessage = $"send {msg.Type}: {ex.Message}";
                    _running = false;
                }
            }
        }
    }
}
