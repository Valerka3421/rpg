using System;
using System.Threading;
using Aethelgard.Net;
using Aethelgard.Systems;
using Xunit;

namespace Aethelgard.Tests;

// Интеграционный тест поднимает реальный GameServer на loopback и проходит
// весь путь Connect → TLS → hello → welcome → первый снапшот. Он ловит
// поломки протокола/подписи/потоков, которые unit-тесты DTO не видят.
[Collection("Network integration")]
public class NetworkIntegrationTests
{
    [Fact]
    public void ServerAndClient_ExchangeWelcomeAndSnapshot()
    {
        string? oldPin = Environment.GetEnvironmentVariable("ETHELGARD_TLS_PIN");
        string? oldBind = Environment.GetEnvironmentVariable("ETHELGARD_BIND");
        GameServer? server = null;
        GameClient? client = null;
        try
        {
            Environment.SetEnvironmentVariable("ETHELGARD_BIND", "loopback");
            // Фиксируем отпечаток сертификата: тест не должен зависеть от
            // содержимого known_hosts на машине разработчика/CI.
            Environment.SetEnvironmentVariable(
                "ETHELGARD_TLS_PIN",
                TlsSupport.Fingerprint(TlsSupport.ServerCertificate()));

            server = new GameServer();
            server.Start(0); // 0 → ОС выбирает свободный порт
            Assert.True(server.Port > 0);

            client = new GameClient();
            Assert.True(client.Connect(
                "127.0.0.1", server.Port, "warrior",
                token: "integration-test-token"));

            Snapshot? snapshot = null;
            for (int i = 0; i < 200 && snapshot == null; i++)
            {
                snapshot = client.GetSnapshot();
                if (snapshot == null) Thread.Sleep(25);
            }

            Assert.True(client.MyPid > 0);
            Assert.NotNull(snapshot);
            Assert.Equal(client.MyPid, snapshot!.MyPid);
            Assert.Single(server.Core.Players);
        }
        finally
        {
            client?.Disconnect();
            server?.Stop();
            Environment.SetEnvironmentVariable("ETHELGARD_TLS_PIN", oldPin);
            Environment.SetEnvironmentVariable("ETHELGARD_BIND", oldBind);
        }
    }
}
