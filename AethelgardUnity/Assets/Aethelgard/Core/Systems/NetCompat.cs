// NetCompat: обёртки API, отсутствующие в .NET Standard 2.1 (Unity).
// Живёт в Core/Systems, а не в Shim/: на него ссылаются Net/MonsterAI/
// PasswordHasher, которые компилируются и в десктоп-сборке (Shim туда
// не входит — из-за этого десктоп не находил NetCompat).

namespace Aethelgard.Systems
{

    public static partial class NetCompat
    {
        /// <summary>
        /// Random.Shared отсутствует в .NET Standard 2.1, а обычный Random
        /// не потокобезопасен. SafeRandom сериализует доступ внутри lock.
        /// </summary>
        public static readonly SafeRandom RandomShared = new();

        /// <summary>HMACSHA256.HashData — отсутствует в .NET Standard 2.1.</summary>
        public static byte[] HashSha256(byte[] key, byte[] data)
        {
            using var hmac = new System.Security.Cryptography.HMACSHA256(key);
            return hmac.ComputeHash(data);
        }

        /// <summary>RandomNumberGenerator.GetBytes — отсутствует в .NET Standard 2.1.</summary>
        /// <summary>SHA256.HashData отсутствует в Unity/.NET Standard 2.1.</summary>
        public static byte[] Sha256(byte[] data)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            return sha.ComputeHash(data);
        }

        public static byte[] GetRandomBytes(int count)
        {
            var b = new byte[count];
            System.Security.Cryptography.RandomNumberGenerator.Fill(b);
            return b;
        }

        /// <summary>Rfc2898DeriveBytes.Pbkdf2 — отсутствует в .NET Standard 2.1.</summary>
        public static byte[] Pbkdf2(byte[] password, byte[] salt, int iterations,
            System.Security.Cryptography.HashAlgorithmName algo, int length)
        {
            using var derive = new System.Security.Cryptography.Rfc2898DeriveBytes(
                password, salt, iterations, algo);
            return derive.GetBytes(length);
        }
    }
}
