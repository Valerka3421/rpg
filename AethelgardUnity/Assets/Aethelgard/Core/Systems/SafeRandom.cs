using System;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Потокобезопасный генератор случайных чисел.
    ///
    /// Обычный <see cref="Random"/> не является thread-safe: в MP его могут
    /// одновременно дёргать тик сервера, клиентский поток и рендер, что даёт
    /// испорченное состояние и повторяющиеся последовательности. Здесь все
    /// операции сериализуются одним lock, а детерминированные генераторы
    /// по-прежнему создаются как <c>new Random(seed)</c> локально.
    /// </summary>
    public sealed class SafeRandom
    {
        private readonly Random _random;
        private readonly object _gate = new();

        public SafeRandom() => _random = new Random();
        public SafeRandom(int seed) => _random = new Random(seed);

        public int Next()
        {
            lock (_gate) return _random.Next();
        }

        public int Next(int maxValue)
        {
            lock (_gate) return _random.Next(maxValue);
        }

        public int Next(int minValue, int maxValue)
        {
            lock (_gate) return _random.Next(minValue, maxValue);
        }

        public double NextDouble()
        {
            lock (_gate) return _random.NextDouble();
        }

        public float NextSingle()
        {
            lock (_gate) return (float)_random.NextDouble();
        }

        public void NextBytes(byte[] buffer)
        {
            lock (_gate) _random.NextBytes(buffer);
        }
    }
}
