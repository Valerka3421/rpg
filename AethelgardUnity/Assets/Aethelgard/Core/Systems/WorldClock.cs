using System;

    namespace Aethelgard.Systems
    {

    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Aethelgard.BaseClass;
    using Aethelgard.Entities;
    using Aethelgard.Entities.Monsters;
    using Aethelgard.Structs;
    using Aethelgard.World;
    using Aethelgard.Systems;
    using Aethelgard.Data;
    using Aethelgard.Net;
    using Aethelgard.Audio;
    /// <summary>
    /// Мировые часы авторитарного MP-сервера: время суток + погода.
    /// Формулы те же, что в SP GameController.Update/UpdateWeather (день за
    /// Config.DayLengthSec реальных секунд с учётом Config.GameSpeed, wrap
    /// 0..24; погода меняется раз в 120–300 с, шансы Clear/Rain/Fog = 60/25/15),
    /// но SP-контроллер тикает своё и не трогается: сервер вызывает Tick(dt)
    /// из GameCore.Update, клиенты получают время/погоду через снапшот.
    /// </summary>
    public static class WorldClock
    {
        /// <summary>Таймер погоды (сек реального времени до следующей смены).</summary>
        private static float _weatherTimer = 180f;

        private static readonly SafeRandom WeatherRng = new();

        /// <summary>
        /// Тик серверных часов. dt — секунды РЕАЛЬНОГО времени (как в SP):
        /// время суток течёт с учётом Config.GameSpeed, погода — по реальному
        /// времени (UpdateWeather в SP тоже не масштабируется скоростью).
        /// </summary>
        public static void Tick(float dt)
        {
            // День/ночь: сутки за Config.DayLengthSec реального времени
            // (учитывают GameSpeed), wrap 0..24.
            Config.TimeOfDay = (Config.TimeOfDay
                + dt * Config.GameSpeed * 24f / Config.DayLengthSec) % 24f;
            if (Config.TimeOfDay < 0f) Config.TimeOfDay += 24f;

            // Погода: раз в 120–300 с реального времени случайный выбор
            // Clear/Rain/Fog с шансами 60/25/15.
            _weatherTimer -= dt;
            if (_weatherTimer > 0f) return;
            _weatherTimer = 120f + (float)WeatherRng.NextDouble() * 180f;
            double roll = WeatherRng.NextDouble();
            Config.Weather = roll < 0.60 ? Weather.Clear
                : roll < 0.85 ? Weather.Rain
                : Weather.Fog;
        }
    }
}
