using System;
using System.IO;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Aethelgard.Systems;

namespace Aethelgard.Net
{

    /// <summary>
    /// TLS для мультиплеера: шифрование, целостность и anti-replay на уровне
    /// транспорта. Сертификат сервера создаётся один раз и сохраняется в
    /// user-data; клиент использует trust-on-first-use (TOFU) по SHA-256.
    ///
    /// Это сознательно не «enterprise PKI»: для LAN-кооператива достаточно
    /// self-signed сертификата, но пассивный сниффинг и подмена потока
    /// закрываются, а смена сертификата обнаруживается.
    /// </summary>
    public static class TlsSupport
    {
        // Пароль PFX не должен быть константой в репозитории: он всё равно
        // не «секрет» (файл лежит в профиле пользователя), но хардкод
        // позволял импортировать сертификат любому, у кого есть исходники.
        // Деривация от машины/пользователя + фиксированная соль.
        private const string LegacyPfxPassword = "aethelgard-local-tls";
        private static X509Certificate2? _serverCertificate;
        private static readonly object _lock = new();

        private static string PfxPassword()
        {
            string material = "Aethelgard|" + Environment.MachineName + "|" +
                              Environment.UserName;
            byte[] hash = NetCompat.Sha256(Encoding.UTF8.GetBytes(material));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }

        /// <summary>Единый каталог данных (см. Config.DataDir).</summary>
        public static string DataDir => Config.DataDir;

        /// <summary>Необязательный приёмник логов TLS (отпечаток, отказ пина).</summary>
        public static Action<string>? Log { get; set; }

        /// <summary>SHA-256 отпечаток сертификата в hex (без разделителей).</summary>
        public static string Fingerprint(X509Certificate certificate) =>
            ConvertToHexStringCompat(NetCompat.Sha256(certificate.GetRawCertData()));

        private static string NormalizeFingerprint(string value)
        {
            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (Uri.IsHexDigit(c)) sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        public static X509Certificate2 ServerCertificate()
        {
            lock (_lock)
            {
                if (_serverCertificate != null) return _serverCertificate;

                Directory.CreateDirectory(DataDir);
                string path = Path.Combine(DataDir, "server.pfx");
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    try
                    {
                        _serverCertificate = new X509Certificate2(
                            bytes, PfxPassword(), X509KeyStorageFlags.Exportable);
                    }
                    catch (CryptographicException)
                    {
                        // Совместимость: старые установки использовали
                        // константный пароль. Читаем их и сразу перешифровываем
                        // файл новым (деривированным) паролем.
                        _serverCertificate = new X509Certificate2(
                            bytes, LegacyPfxPassword, X509KeyStorageFlags.Exportable);
                        try
                        {
                            byte[] upgraded = _serverCertificate.Export(
                                X509ContentType.Pfx, PfxPassword());
                            File.WriteAllBytes(path, upgraded);
                        }
                        catch { /* не смогли перешифровать — работаем как есть */ }
                    }
                    return _serverCertificate;
                }

                using var rsa = RSA.Create(2048);
                var request = new CertificateRequest(
                    "CN=Aethelgard Local Server",
                    rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                request.CertificateExtensions.Add(
                    new X509BasicConstraintsExtension(false, false, 0, false));
                request.CertificateExtensions.Add(
                    new X509KeyUsageExtension(
                        X509KeyUsageFlags.DigitalSignature |
                        X509KeyUsageFlags.KeyEncipherment, false));
                request.CertificateExtensions.Add(
                    new X509EnhancedKeyUsageExtension(
                        new OidCollection
                        {
                            new Oid("1.3.6.1.5.5.7.3.1"), // serverAuth
                        }, false));

                var san = new SubjectAlternativeNameBuilder();
                san.AddDnsName("localhost");
                san.AddIpAddress(System.Net.IPAddress.Loopback);
                request.CertificateExtensions.Add(san.Build());

                using var cert = request.CreateSelfSigned(
                    DateTimeOffset.UtcNow.AddDays(-1),
                    DateTimeOffset.UtcNow.AddYears(5));
                string pfxPassword = PfxPassword();
                byte[] pfx = cert.Export(X509ContentType.Pfx, pfxPassword);
                File.WriteAllBytes(path, pfx);
                _serverCertificate = new X509Certificate2(
                    pfx, pfxPassword, X509KeyStorageFlags.Exportable);
                return _serverCertificate;
            }
        }

        public static SslStream WrapServer(Stream inner)
        {
            var ssl = new SslStream(inner, leaveInnerStreamOpen: false);
            // Tls12 явно: Mono/IL2CPP в Unity не всегда корректно
            // обрабатывает SslProtocols.None.
            ssl.AuthenticateAsServer(ServerCertificate(), false,
                SslProtocols.Tls12, checkCertificateRevocation: false);
            return ssl;
        }

        public static SslStream WrapClient(Stream inner, string host, int port)
        {
            string hostKey = $"{host}:{port}";
            var ssl = new SslStream(inner, leaveInnerStreamOpen: false,
                (_, certificate, _, _) => ValidatePinned(hostKey, certificate));
            ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
            return ssl;
        }

        /// <summary>
        /// Trust-on-first-use: первый сертификат для host:port запоминается,
        /// последующая его смена считается атакой и отклоняется.
        /// </summary>
        private static bool ValidatePinned(string hostKey, X509Certificate? certificate)
        {
            if (certificate == null) return false;
            string actual = Fingerprint(certificate);

            // Явный пин из окружения (ETHELGARD_TLS_PIN=hex) закрывает
            // MITM на первом контакте: без совпадения соединение не поднимется.
            string? required = Environment.GetEnvironmentVariable("ETHELGARD_TLS_PIN");
            if (!string.IsNullOrWhiteSpace(required))
            {
                string pin = NormalizeFingerprint(required);
                bool match = string.Equals(pin, actual, StringComparison.OrdinalIgnoreCase);
                if (!match)
                    Log?.Invoke($"TLS: сертификат {hostKey} не совпал с ETHELGARD_TLS_PIN (got {actual})");
                return match;
            }

            try
            {
                Directory.CreateDirectory(DataDir);
                string path = Path.Combine(DataDir, "known_hosts");
                if (!File.Exists(path))
                {
                    File.WriteAllText(path, $"{hostKey} {actual}{Environment.NewLine}");
                    return true;
                }

                foreach (string line in File.ReadAllLines(path))
                {
                    string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 2) continue;
                    if (!string.Equals(parts[0], hostKey, StringComparison.Ordinal)) continue;
                    return string.Equals(parts[1], actual, StringComparison.OrdinalIgnoreCase);
                }

                File.AppendAllText(path, $"{hostKey} {actual}{Environment.NewLine}");
                return true;
            }
            catch
            {
                // Не смогли прочитать pin-файл: не принимаем неизвестный сертификат.
                return false;
            }
        }

        private static string ConvertToHexStringCompat(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }
    }

}
