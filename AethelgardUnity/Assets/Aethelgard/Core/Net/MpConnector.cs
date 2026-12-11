using System;
using System.Threading;

namespace Aethelgard.Net
{

    /// <summary>
    /// Запуск/подключение MP-сессии: создание сервера, TLS-соединение,
    /// ожидание welcome и проверка ошибок авторизации. Вынесено из
    /// <c>GameController</c>, чтобы контроллер не совмещал ввод, мир и
    /// сетевой жизненный цикл.
    /// </summary>
    public static class MpConnector
    {
        public const int HandshakeTimeoutMs = 2000;

        /// <summary>
        /// Поднять локальный сервер и подключить к нему локального игрока.
        /// null — запуск/подключение/авторизация не удались.
        /// </summary>
        public static (GameServer Server, GameClient Client)? StartHost(
            bool freshStart, string classKey)
        {
            var server = new GameServer();
            try
            {
                // Мир грузим ДО Start(): после Start() потоки сервера тикают
                // Core.Update под _lock, и LoadWorld без блокировки гонял бы
                // Dungeon/квесты параллельно с апдейтом.
                if (!freshStart)
                    server.Core.LoadWorld();
                server.Start(GameServer.DefaultPort);

                var client = new GameClient();
                if (!client.Connect("localhost", server.Port, classKey, null))
                {
                    server.Stop();
                    return null;
                }

                if (!WaitForWelcome(client))
                {
                    client.Disconnect();
                    server.Stop();
                    return null;
                }

                // Локальный игрок — всегда host, даже если remote успел первым.
                server.Core.SetHost(client.MyPid);
                return (server, client);
            }
            catch
            {
                try { server.Stop(); } catch { }
                return null;
            }
        }

        /// <summary>
        /// Подключиться к чужому серверу по "host:port". null — ошибка.
        /// </summary>
        public static GameClient? Join(string hostPort)
        {
            try
            {
                var parts = hostPort.Split(':');
                string host = parts[0];
                int port = parts.Length > 1 && int.TryParse(parts[1], out var p) ? p : 9000;
                var client = new GameClient();
                if (!client.Connect(host, port, "warrior", null))
                    return null;
                if (!WaitForWelcome(client))
                {
                    client.Disconnect();
                    return null;
                }
                return client;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Ждёт welcome (MyPid) или ошибку сервера. Ошибка авторизации
        /// приходит асинхронно, поэтому нельзя входить в игру сразу после
        /// Connect: иначе UI окажется в сессии без снапшотов.
        /// </summary>
        private static bool WaitForWelcome(GameClient client)
        {
            int steps = HandshakeTimeoutMs / 20;
            for (int i = 0; i < steps && client.MyPid <= 0
                && string.IsNullOrEmpty(client.ErrorMessage); i++)
                Thread.Sleep(20);
            return client.MyPid > 0 && string.IsNullOrEmpty(client.ErrorMessage);
        }
    }
}
