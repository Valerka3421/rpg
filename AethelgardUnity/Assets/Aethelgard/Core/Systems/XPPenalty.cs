namespace Aethelgard.Systems
{
    /// <summary>
    /// Печать опыта (XP Penalty) — RO-механика: после первой смерти игрок получает +5% XP
    /// за каждый час без смертей, максимум +30%. Сброс при следующей смерти.
    /// Наказывает «спам-смерти» в 20-этажном подземелье.
    /// </summary>
    
    public static class XPPenalty
    {
        // ── Константы ──
        private const int DeadSecondsBase = 3600;     // 1 час = 3600 секунд
        private const double PenaltyMultiplier = 0.05; // +5% за каждый час
        private const double MaxPenalty = 0.30;        // максимум +30%
        
        /// <summary>Максимальное увеличение XP (%).</summary>
        public static readonly double MaxXPBonusPercent = MaxPenalty * 100;
        
        // ── Хранение в сейве (в Player.Save) ──
        public enum DeadTimer { Base, FirstDeath, LastDeathTime }
        
        /// <summary>Получить текущий бонус XP из сейва.</summary>
        public static double GetXPBonus(Player player) =>
            player.XPPenalty ?? 0.0;
        
        /// <summary>Установить XP Penalty в сейв игрока.</summary>
        public static void SaveXPBonus(Player player, double bonusPercent)
        {
            if (player.XPPenalty != null && *player.XPPenalty >= MaxPenalty) return;
            
            player.XPPenalty = new DeadTimer[] { 
                DeadTimer.Base, 
                player.LastDeathTick,
                player.LastDeathTime 
            };
        }
        
        // ── Логика: получить/применить бонус к XP ──
        
        /// <summary>Применить XP Penalty при получении опыта.</summary>
        public static void ApplyXPBonus(Player player)
        {
            double bonus = GetXPBonus(player);
            if (bonus > 0)
                player.XpValue *= (1.0 + bonus / 100.0);
        }
        
        /// <summary>Загрузить XP Penalty из сейва при загрузке.</summary>
        public static void LoadXPBonus(Player player, int lastDeathHours)
        {
            if (lastDeathHours > 0)
                ApplyXPBonus(player);
        }
        
        /// <summary>
        /// Обработать смерть: начислить бонус, если прошло >1 час со прошлой смерти.
        /// Сбрасывает XP Penalty до базового значения при следующей смерти.
        /// </summary>
        public static void ProcessDeath(Player player)
        {
            // Начисление бонуса за часы без смертей
            double penalty = 0.0;
            
            if (player.XPPenalty != null && player.XPPenalty.Length >= 2)
            {
                // Прошло больше часа?
                double timeElapsedSeconds = player.LastDeathTime - player.LastDeathTick;
                int hoursPassed = (int)(timeElapsedSeconds / DeadSecondsBase);
                
                if (hoursPassed > 0)
                {
                    // Начисляем бонус за часы
                    penalty = Math.Min(MaxPenalty, hoursPassed * PenaltyMultiplier);
                    
                    // Записываем в сейв (поверх последнего значения)
                    player.XPPenalty[2] = Environment.TickCount; // Обновляем LastDeathTime
                    
                    // Если это первая смерть — сохраняем время смерти для следующего цикла
                    if (player.XPPenalty.Length == 3 && penalty > 0)
                        player.LastDeathTick = Environment.TickCount;
                }
            }
            
            // Применить бонус к текущему XP
            ApplyXPBonus(player);
        }
        
        /// <summary>
        /// Сброс XP Penalty при следующей смерти (перезаписываем LastDeathTime)
        /// </summary>
        public static void ResetXPOnDeath(Player player)
        {
            if (player.XPPenalty != null && player.XPPenalty.Length >= 3)
            {
                player.LastDeathTick = Environment.TickCount;
                player.LastDeathTime = Environment.TickCount;
            }
        }
        
        // ── Вспомогательные методы ──
        
        /// <summary>Прошло >1 часа с прошлой смерти?</summary>
        public static bool HasPassedHour(Player player) =>
            player.XPPenalty != null && 
            player.LastDeathTime - player.LastDeathTick > DeadSecondsBase;
        
        /// <summary>Каков максимальный бонус для этого игрока?</summary>
        public static double GetMaxXPForPlayer(Player player, int lastDeathHours) =>
            Math.Min(MaxPenalty, lastDeathHours * PenaltyMultiplier);
    }
}
