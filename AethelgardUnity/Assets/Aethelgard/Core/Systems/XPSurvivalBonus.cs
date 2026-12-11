using System;
using Aethelgard.Entities;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Бонус к опыту за выживание: +5% за каждый час без смерти,
    /// максимум +30%. Смерть сбрасывает серию.
    /// Время последней смерти хранится в <see cref="Player.LastDeathUtcTicks"/>
    /// и переживает сохранение/загрузку.
    /// </summary>
    public static class XPSurvivalBonus
    {
        /// <summary>Прибавка к опыту за каждый час без смерти.</summary>
        public const double BonusPerHour = 0.05;
        /// <summary>Потолок бонуса (30%).</summary>
        public const double MaxBonus = 0.30;
        public const int SecondsPerHour = 3600;

        /// <summary>Текущий бонус (0..0.30) на момент <paramref name="utcNow"/>.</summary>
        public static double Bonus(Player player, DateTime utcNow)
        {
            if (player.LastDeathUtcTicks <= 0) return 0;
            var last = new DateTime(player.LastDeathUtcTicks, DateTimeKind.Utc);
            double hours = (utcNow - last).TotalHours;
            if (hours <= 0) return 0;
            return Math.Min(MaxBonus, hours * BonusPerHour);
        }

        public static double Bonus(Player player) => Bonus(player, DateTime.UtcNow);

        /// <summary>Применить бонус к порции опыта.</summary>
        public static int Apply(Player player, int xp) => Apply(player, xp, DateTime.UtcNow);

        public static int Apply(Player player, int xp, DateTime utcNow)
        {
            if (xp <= 0) return xp;
            double bonus = Bonus(player, utcNow);
            return bonus <= 0 ? xp : (int)Math.Round(xp * (1.0 + bonus));
        }

        /// <summary>Зафиксировать смерть — серия выживания начинается заново.</summary>
        public static void OnDeath(Player player) => OnDeath(player, DateTime.UtcNow);

        public static void OnDeath(Player player, DateTime utcNow) =>
            player.LastDeathUtcTicks = utcNow.Ticks;
    }
}
