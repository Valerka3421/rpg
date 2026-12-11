using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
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
    /// TCP server for cooperative multiplayer.
    /// Ported from Python net/server.py.
    ///
    /// - Accepts connections on port 9000 (+20 при занятости)
    /// - Assigns player IDs, максимум MaxPlayers (5-й получает error)
    /// - Receives input from clients (MAX_MSG_SIZE: буфер без \n больше 64К → разрыв)
    /// - Sends snapshots 20 times/sec
    /// - Пароль сервера — constant-time сравнение (hmac.compare_digest)
    /// - HMAC-подпись сообщений сессионным ключом (os.urandom(32))
    /// </summary>
    public class GameServer
    {
        public const int DefaultPort = 9000;
        public const int MaxPlayers = 4;
        public const int MaxConnections = 16;  // жёсткий потолок сокетов (DoS-щит)
        public const int MaxMsgSize = Config.MaxMsgSize;  // 65536
        public const float SnapshotInterval = 0.05f;  // 20 Hz

        private TcpListener? _listener;
        private Thread? _acceptThread;
        private Thread? _updateThread;
        private volatile bool _running;
        private int _nextPid = 1;
        private readonly Dictionary<int, TcpClient> _clients = new();
        private readonly Dictionary<int, Stream> _streams = new();
        private readonly Dictionary<int, byte[]> _sessionKeys = new();
        private readonly Dictionary<int, bool> _authenticated = new();
        // Последняя доставленная клиенту версия тайлов (дельта снапшотов).
        // 0 — «клиент ещё ничего не получал», первый снапшот всегда с Tiles.
        private readonly Dictionary<int, int> _lastTilesVersion = new();
        private readonly Dictionary<int, object> _sendLocks = new();
        private readonly object _lock = new();
        // Запись сейва сериализуется отдельно и не держит _lock: иначе
        // медленный диск останавливал бы симуляцию и приём ввода.
        private readonly object _saveLock = new();
        private DateTime _lastWorldSave = DateTime.MinValue;

        // ── Очередь исходящих снапшотов ──
        // Логический поток только собирает DTO и кладёт байты в очередь;
        // запись в сокет делает отдельный sender. Медленный клиент больше
        // не может заморозить симуляцию (WriteTimeout + bounded queue).
        private sealed record Outbound(int Pid, Stream Stream, byte[] Bytes, int TilesVersion);
        private readonly Queue<Outbound> _outbox = new();
        private readonly object _outboxLock = new();
        private Thread? _sendThread;
        private const int MaxOutbox = 512;
        private const int SendTimeoutMs = 5000;

        public GameCore Core { get; } = new();
        public int Port { get; private set; }

        /// <summary>Последняя сетевая ошибка (для UI/диагностики).</summary>
        public string? LastError { get; private set; }
        /// <summary>Необязательный приёмник логов; по умолчанию Debug.WriteLine.</summary>
        public Action<string>? Log { get; set; }

        private void Report(string message)
        {
            LastError = message;
            if (Log != null) Log(message);
            else System.Diagnostics.Debug.WriteLine(message);
        }

        /// <summary>Читает флаг аутентификации под тем же lock, что и запись.</summary>
        private bool IsAuthenticated(int pid)
        {
            lock (_lock) return _authenticated.GetValueOrDefault(pid);
        }

        // Хранится только хеш. Setter принимает либо готовый PBKDF2-хеш,
        // либо открытый пароль (тогда он сразу хешируется).
        private string? _serverPasswordHash;
        public string? ServerPassword
        {
            get => _serverPasswordHash;
            set => _serverPasswordHash = string.IsNullOrEmpty(value)
                ? null
                : value.StartsWith("pbkdf2_sha256$", StringComparison.Ordinal)
                    ? value
                    : PasswordHasher.Hash(value);
        }

        public void Start(int port = DefaultPort)
        {
            // Сертификат готовим до bind: если TLS недоступен, сервер не
            // должен молча подниматься в plaintext-режиме.
            TlsSupport.Log = message =>
            {
                if (Log != null) Log(message);
                else System.Diagnostics.Debug.WriteLine(message);
            };
            Action<string> tlsLog = TlsSupport.Log;
            var cert = TlsSupport.ServerCertificate();
            tlsLog($"TLS fingerprint: {TlsSupport.Fingerprint(cert)}");
            Port = port;
            _running = true;

            // Bind: по умолчанию вся LAN (кооператив), но интерфейс можно
            // ограничить через ETHELGARD_BIND (IP или "loopback").
            IPAddress bindAddress = ResolveBindAddress();
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    _listener = new TcpListener(bindAddress, Port);
                    _listener.Start();
                    // Порт 0 → ОС выбирает свободный; фиксируем фактический.
                    Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                    break;
                }
                catch
                {
                    Port++;
                }
            }

            if (_listener == null)
                throw new Exception("Could not bind to any port");

            Report($"Сервер слушает {bindAddress}:{Port}");

            _sendThread = new Thread(SendLoop) { IsBackground = true };
            _sendThread.Start();

            _acceptThread = new Thread(AcceptLoop) { IsBackground = true };
            _acceptThread.Start();

            _updateThread = new Thread(UpdateLoop) { IsBackground = true };
            _updateThread.Start();
        }

        private static IPAddress ResolveBindAddress()
        {
            string? raw = Environment.GetEnvironmentVariable("ETHELGARD_BIND");
            if (string.IsNullOrWhiteSpace(raw)) return IPAddress.Any;
            if (string.Equals(raw, "loopback", StringComparison.OrdinalIgnoreCase))
                return IPAddress.Loopback;
            return IPAddress.TryParse(raw, out var address) ? address : IPAddress.Any;
        }

        public void Stop()
        {
            _running = false;
            _listener?.Stop();
            lock (_outboxLock) Monitor.PulseAll(_outboxLock);
            lock (_lock)
            {
                foreach (var client in _clients.Values)
                {
                    try { client.Close(); } catch { }
                }
                foreach (var stream in _streams.Values)
                {
                    try { stream.Dispose(); } catch { }
                }
                _clients.Clear();
                _streams.Clear();
                _sessionKeys.Clear();
                _authenticated.Clear();
                _lastTilesVersion.Clear();
                _sendLocks.Clear();
            }
            try { _sendThread?.Join(500); } catch { }
            _sendThread = null;
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener!.AcceptTcpClient();
                    // Дешёвый DoS-щит: сверх потолка сокет закрывается сразу,
                    // без потока и welcome. Лимит игроков (MaxPlayers)
                    // проверяется позже, на hello.
                    lock (_lock)
                    {
                        if (_clients.Count >= MaxConnections)
                        {
                            try { client.Close(); } catch { }
                            continue;
                        }
                    }
                    client.ReceiveTimeout = 5000; // hello должен прийти за 5 секунд
                    var pid = _nextPid++;
                    lock (_lock)
                    {
                        _clients[pid] = client;
                        _lastTilesVersion[pid] = 0;
                        _sendLocks[pid] = new object();
                    }
                    var thread = new Thread(() => HandleClient(pid, client))
                    {
                        IsBackground = true
                    };
                    thread.Start();
                }
                catch (Exception ex)
                {
                    if (_running) Report($"accept: {ex.Message}");
                    break;
                }
            }
        }

        private void HandleClient(int pid, TcpClient client)
        {
            try
            {
                // TLS: дальше по коду stream — уже шифрованный канал.
                Stream stream = TlsSupport.WrapServer(client.GetStream());
                try
                {
                    stream.ReadTimeout = 0;
                    stream.WriteTimeout = SendTimeoutMs;
                }
                catch { /* не все Stream поддерживают таймауты */ }
                lock (_lock) { _streams[pid] = stream; }
                var buf = new byte[8192];
                var lineBuf = new StringBuilder();
                var decoder = Encoding.UTF8.GetDecoder();
                var chars = new char[Encoding.UTF8.GetMaxCharCount(buf.Length)];

                // Простой rate limit: не более 240 команд в секунду с одного клиента.
                var rateWindow = DateTime.UtcNow;
                int rateCount = 0;

                // Session key for HMAC message signing (os.urandom(32))
                var sessionKey = NetCompat.GetRandomBytes(32);
                lock (_lock) { _sessionKeys[pid] = sessionKey; _authenticated[pid] = false; }
                int helloAttempts = 0;

                while (_running && client.Connected)
                {
                    int read = stream.Read(buf, 0, buf.Length);
                    if (read == 0) break;

                    lineBuf.Append(chars, 0, decoder.GetChars(buf, 0, read, chars, 0));

                    // MAX_MSG_SIZE: буфер без \n больше лимита → разрыв соединения
                    if (lineBuf.Length > MaxMsgSize)
                        break;

                    if ((DateTime.UtcNow - rateWindow).TotalSeconds >= 1.0)
                    {
                        rateWindow = DateTime.UtcNow;
                        rateCount = 0;
                    }

                    // Process complete lines
                    bool kill = false;   // фатальные нарушения протокола → разрыв
                    while (true)
                    {
                        string data = lineBuf.ToString();
                        int nl = data.IndexOf('\n');
                        if (nl < 0) break;

                        string line = data[..nl];
                        lineBuf.Remove(0, nl + 1);

                        if (line.Length > MaxMsgSize) { kill = true; break; }

                        if (++rateCount > 240)
                        {
                            kill = true;  // flood — рвём соединение
                            break;
                        }

                        ClientMsg? msg = null;
                        try
                        {
                            msg = Protocol.Deserialize<ClientMsg>(line);
                        }
                        catch { /* invalid JSON — не роняет сервер */ }
                        if (msg == null || string.IsNullOrEmpty(msg.Type)) continue;

                        // До hello нельзя слать input/chat/save_world и т.п.
                        if (msg.Type != "hello" && !IsAuthenticated(pid))
                        {
                            kill = true;
                            break;
                        }

                        // HMAC-подпись: обязательна для аутентифицированных
                        // после hello (отсутствие подписи = подделка).
                        // Payload — тот же объект без Sig, а не
                        // строковая хирургия исходного JSON.
                        if (IsAuthenticated(pid))
                        {
                            if (msg.Sig == null || !VerifyHmac(pid, msg))
                            {
                                kill = true;  // подделка — разрыв
                                break;
                            }
                        }

                        if (msg.Type == "hello")
                        {
                            // Повторный hello на уже аутентифицированном
                            // соединении — попытка сбросить состояние игрока.
                            if (IsAuthenticated(pid))
                            {
                                kill = true;
                                break;
                            }
                            // PBKDF2 дорогой: ограничиваем число попыток
                            // подбора пароля на одно TCP-соединение.
                            if (++helloAttempts > 5)
                            {
                                kill = true;
                                break;
                            }
                            if (msg.ProtocolVersion != Protocol.Version)
                            {
                                SendMsg(stream, new ServerMsg
                                {
                                    Type = "error",
                                    Msg = $"protocol mismatch: server={Protocol.Version}, client={msg.ProtocolVersion}"
                                }, pid);
                                kill = true;
                                break;
                            }
                            // MaxPlayers: пятый клиент получает error
                            bool full;
                            lock (_lock) full = Core.Players.Count >= MaxPlayers;
                            if (full)
                            {
                                SendMsg(stream, new ServerMsg { Type = "error", Msg = "server full" }, pid);
                                kill = true;
                                break;
                            }
                            string classKey = msg.Class ?? "warrior";
                            // Пароль сервера — PBKDF2-хеш + constant-time проверка.
                            if (!string.IsNullOrEmpty(_serverPasswordHash))
                            {
                                if (!PasswordHasher.Verify(msg.ServerPassword ?? "", _serverPasswordHash))
                                {
                                    SendMsg(stream, new ServerMsg
                                    {
                                        Type = "error",
                                        Msg = "Wrong server password"
                                    }, pid);
                                    kill = true;
                                    break;
                                }
                            }
                            // Welcome — только после успешного hello: до
                            // авторизации клиент не получает ни pid, ни ключ
                            // подписи. Пока _authenticated=false, снапшоты
                            // этому клиенту не отправляются.
                            lock (_lock)
                            {
                                Core.AddPlayer(pid, classKey);
                                // Выделенный сервер (без локального MpConnector)
                                // иначе остался бы без хоста: первый вошедший
                                // получает host-права на save_world/speed.
                                if (Core.HostPid <= 0) Core.SetHost(pid);
                            }
                            SendMsg(stream, new ServerMsg
                            {
                                Type = "welcome",
                                Pid = pid,
                                // Непредсказуемый идентификатор сессии, а не
                                // DateTime.Now.Ticks (его легко угадать).
                                YourToken = Convert.ToBase64String(
                                    NetCompat.GetRandomBytes(24)),
                                SessionKey = Convert.ToBase64String(sessionKey),
                            }, pid);
                            lock (_lock) _authenticated[pid] = true;
                            try { client.ReceiveTimeout = 0; } catch { }
                        }
                        else if (msg.Type == "input")
                        {
                            lock (_lock)
                            {
                                Core.ProcessInput(pid, msg);
                            }
                        }
                        else if (msg.Type == "chat")
                        {
                            lock (_lock)
                            {
                                string clean = Config.SanitizeChat(msg.ChatText ?? "");
                                // Скорость игры (#16): chat-команда «/speed N»
                                // (или «/speed» — сброс ×1) — не попадает в чат.
                                if (GameCore.TryParseSpeedCommand(clean, out float cmdSpeed))
                                    Core.SetSpeed(pid, cmdSpeed);
                                else if (clean.Length > 0) Core.ChatLog.Add((pid, clean));
                            }
                        }
                        else if (msg.Type == "save_world")
                        {
                            // Под локом только проверка и снятие консистентного
                            // снимка. Запись на диск — вне _lock: иначе SaveWorld
                            // блокировал симуляцию и всех клиентов на время I/O.
                            (string WorldJson, string PlayersJson, int PlayerCount)? payload = null;
                            lock (_lock)
                            {
                                if (!Core.IsHost(pid))
                                {
                                    Core.AddEvent($"P{pid}: save_world разрешён только host.");
                                }
                                else if ((DateTime.UtcNow - _lastWorldSave).TotalSeconds < 5)
                                {
                                    Core.AddEvent("save_world: слишком часто, подождите.");
                                }
                                else
                                {
                                    _lastWorldSave = DateTime.UtcNow;
                                    try
                                    {
                                        payload = Core.BuildSaveWorldPayload();
                                    }
                                    catch (Exception ex)
                                    {
                                        Core.AddEvent($"save_world: {ex.Message}");
                                    }
                                }
                            }
                            if (payload is { } snapshot)
                            {
                                try
                                {
                                    lock (_saveLock)
                                        Core.WriteSaveWorldPayload(snapshot);
                                }
                                catch (Exception ex)
                                {
                                    Report($"save_world: {ex.Message}");
                                }
                            }
                        }
                        else if (msg.Type == "speed")
                        {
                            // Скорость игры (#16): принято от любого игрока,
                            // смена пишется в общий лог событий (GameCore.SetSpeed).
                            lock (_lock)
                            {
                                Core.SetSpeed(pid, msg.Speed);
                            }
                        }
                        else if (msg.Type == "disconnect")
                        {
                            break;
                        }
                        // мусорные пакеты без известного типа молча игнорируются
                    }
                    // Фатальные нарушения (flood, HMAC, oversize) — разрыв
                    // соединения, а не только выход из разбора строк.
                    if (kill) break;
                }
            }
            catch (IOException)
            {
                // Клиент закрыл соединение — это нормальный выход, не ошибка.
            }
            catch (Exception ex)
            {
                Report($"client pid={pid}: {ex.Message}");
            }
            finally
            {
                lock (_lock)
                {
                    Core.RemovePlayer(pid);
                    _clients.Remove(pid);
                    if (_streams.Remove(pid, out var stream))
                    {
                        try { stream.Dispose(); } catch { }
                    }
                    _sessionKeys.Remove(pid);
                    _authenticated.Remove(pid);
                    _lastTilesVersion.Remove(pid);
                    _sendLocks.Remove(pid);
                }
                try { client.Close(); } catch { }
            }
        }

        /// <summary>
        /// Проверка HMAC-подписи: HMACSHA256(session_key, canonical payload).
        /// Payload — тот же DTO без поля Sig, сериализованный теми же опциями,
        /// что и на клиенте. Никакой строковой хирургии исходного JSON.
        /// </summary>
        private bool VerifyHmac(int pid, ClientMsg msg)
        {
            byte[]? key = null;
            lock (_lock)
            {
                _sessionKeys.TryGetValue(pid, out key);
            }
            if (key == null || string.IsNullOrEmpty(msg.Sig)) return false;

            string payload = Protocol.SignedPayload(msg);
            return Protocol.Verify(payload, msg.Sig, key);
        }

        private void UpdateLoop()
        {
            float snapshotTimer = 0;
            var lastTime = DateTime.UtcNow;

            while (_running)
            {
                var now = DateTime.UtcNow;
                // Cap dt: после паузы системы/отладчика гигантский шаг сломал
                // бы симуляцию и копил очередь снапшотов.
                float dt = Math.Min((float)(now - lastTime).TotalSeconds, 0.1f);
                lastTime = now;

                lock (_lock)
                {
                    Core.Update(dt);
                }

                // Аккумулятор, но не более одного снапшота за тик: иначе
                // после подвисания в очередь уходил залп «догоняющих»
                // снапшотов, который только усиливал отставание.
                snapshotTimer += dt;
                if (snapshotTimer >= SnapshotInterval)
                {
                    snapshotTimer = Math.Min(
                        snapshotTimer - SnapshotInterval, SnapshotInterval);
                    SendSnapshots();
                }

                Thread.Sleep(16);  // ~60fps logic
            }
        }

        private void SendSnapshots()
        {
            // Хеш тайлов считается ОДИН раз на тик, а не по разу на игрока.
            // Сборка DTO — под _lock (читаем живое состояние), сериализация
            // и запись — в отдельном потоке (см. SendLoop).
            var built = new List<(Stream Stream, int Pid, Snapshot Snap)>();
            lock (_lock)
            {
                uint tilesHash = Core.ComputeTilesHash();
                foreach (var (pid, client) in _clients)
                {
                    if (!client.Connected) continue;
                    // Снапшоты — только после успешного hello.
                    if (!_authenticated.GetValueOrDefault(pid)) continue;
                    if (!_streams.TryGetValue(pid, out var stream)) continue;
                    try
                    {
                        int known = _lastTilesVersion.GetValueOrDefault(pid);
                        var snap = Core.BuildSnapshot(pid, tilesHash, known);
                        built.Add((stream, pid, snap));
                    }
                    catch (Exception ex)
                    {
                        Report($"snapshot build pid={pid}: {ex.Message}");
                    }
                }
            }

            // Сериализация — уже вне глобального lock: она дорогая и не
            // требует доступа к живому состоянию.
            foreach (var (stream, pid, snap) in built)
            {
                try
                {
                    var json = Protocol.Serialize(snap) + "\n";
                    var bytes = Encoding.UTF8.GetBytes(json);
                    Enqueue(new Outbound(pid, stream, bytes, snap.TilesVersion));
                }
                catch (Exception ex)
                {
                    Report($"snapshot serialize pid={pid}: {ex.Message}");
                }
            }
        }

        private void Enqueue(Outbound item)
        {
            lock (_outboxLock)
            {
                // Ограниченная очередь: лучше потерять устаревший снапшот,
                // чем копить память и отставание. Управляющие сообщения
                // (welcome/error) идут синхронно через SendMsg и сюда не
                // попадают, поэтому дропать их нельзя.
                if (_outbox.Count >= MaxOutbox)
                {
                    Report($"outbox переполнен — снапшот pid={item.Pid} пропущен");
                    return;
                }
                _outbox.Enqueue(item);
                Monitor.Pulse(_outboxLock);
            }
        }

        private void SendLoop()
        {
            while (_running)
            {
                Outbound? item = null;
                lock (_outboxLock)
                {
                    while (_running && _outbox.Count == 0)
                        Monitor.Wait(_outboxLock, 250);
                    if (!_running) break;
                    if (_outbox.Count > 0) item = _outbox.Dequeue();
                }
                if (item == null) continue;

                try
                {
                    lock (SendLock(item.Pid))
                    {
                        item.Stream.Write(item.Bytes, 0, item.Bytes.Length);
                    }
                    // Версия считается доставленной только после успешной
                    // записи: при сбое следующий тик пошлёт тайлы снова.
                    lock (_lock)
                    {
                        _lastTilesVersion[item.Pid] = item.TilesVersion;
                    }
                }
                catch (Exception ex)
                {
                    Report($"snapshot send pid={item.Pid}: {ex.Message}");
                    DropClient(item.Pid);
                }
            }
        }

        /// <summary>Аварийно закрыть клиента (sender обнаружил обрыв).</summary>
        private void DropClient(int pid)
        {
            lock (_lock)
            {
                _authenticated[pid] = false;
                if (_clients.Remove(pid, out var client))
                {
                    try { client.Close(); } catch { }
                }
                if (_streams.Remove(pid, out var stream))
                {
                    try { stream.Dispose(); } catch { }
                }
            }
        }

        private object SendLock(int pid)
        {
            lock (_lock)
            {
                if (!_sendLocks.TryGetValue(pid, out var gate))
                {
                    gate = new object();
                    _sendLocks[pid] = gate;
                }
                return gate;
            }
        }

        private void SendMsg(Stream stream, ServerMsg msg, int pid)
        {
            try
            {
                var json = Protocol.Serialize(msg) + "\n";
                var bytes = Encoding.UTF8.GetBytes(json);
                lock (SendLock(pid))
                {
                    stream.Write(bytes, 0, bytes.Length);
                }
            }
            catch (Exception ex)
            {
                Report($"send pid={pid}: {ex.Message}");
            }
        }
    }
}
