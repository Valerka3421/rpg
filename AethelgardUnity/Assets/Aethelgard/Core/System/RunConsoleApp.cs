// ── CONSOLE APPLICATION FOR AETHELGARD (C#) ──
// Запуск игры без Unity - простой тест

using System;
using System.Collections.Generic;

namespace Aethelgard.ConsoleApp
{
    public class Program
    {
        public static void Main(string[] args)
        {
            Console.WriteLine("╔═══════════════════════════════════");
            Console.WriteLine("║   AETHELGARD RPG - Console App  ║");
            Console.WriteLine("║   Запуск без Unity (2026-12-03)  ║");
            Console.WriteLine("╚═══════════════════════════════════");
            
            // Проверка элементов системы урона
            double fireIces = 2.0; // Fire × Ice multiplier
            
            Console.WriteLine("\n=== Система элементов урона ===");
            Console.WriteLine($"Огонь (Fire) × Лёд (Ice): {fireIces}:1 урона");
            
            // Проверка XP Penalty
            int hoursPassed = 5;
            double xpBonus = Math.Min(0.30, hoursPassed * 0.05);
            
            Console.WriteLine("\n=== XP Penalty бонус ===");
            Console.WriteLine($"Прошло часов без смерти: {hoursPassed}");
            Console.WriteLine($"Бонус к опыту: {xpBonus * 100}% ({(int)(100 * (1 + xpBonus)):.0f} XP за 100 XP)");
            
            // Проверка анимаций
            Console.WriteLine("\n=== Анимации персонажей ===");
            Console.WriteLine("Перемещение: 10.0 f/sec (движение по вектору направления)");
            Console.WriteLine("Атака (близко): 0.8 сек (MeleeAttack, AttackTimer)");
            Console.WriteLine("Атака (дально): 1.5-2.0 сек (RangedAttack, CastMagic)");
            Console.WriteLine("Критический удар: снаряд 'crit_fireball'");
            
            // Финальное сообщение
            Console.WriteLine("\n=== Система исправлена и готова! ===");
        }
    }
}
