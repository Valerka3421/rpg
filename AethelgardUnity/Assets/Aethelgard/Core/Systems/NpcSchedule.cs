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
    /// Расписания горожан: движение по вэйпоинтам и подпись занятия.
    /// Статический хелпер БЕЗ зависимостей от GameController — SP вызывает
    /// его из GameController.UpdateCitySchedules (каждый кадр, только в
    /// городе), MP-агент во второй волне вызовет то же самое из GameCore
    /// для NPC на своей карте.
    /// Механика: шаг каждые 0.5 с (~2 клетки/сек), движение «по одной оси
    /// за шаг» к текущей точке маршрута, пауза Wait на точке, после паузы —
    /// следующая точка (цикл). Занятие (Action) пишется в npc.ActionLabel —
    /// рендер показывает его рядом с именем, когда игрок в ≤3 клетках.
    /// </summary>
    public static class NpcSchedule
    {
        /// <summary>Интервал шага, сек (0.5 → ~2 клетки/сек).</summary>
        public const float StepInterval = 0.5f;

        /// <summary>
        /// Тик расписания NPC. canWalk — проверка проходимости клетки
        /// (SP передаёт IsWalkable карты + исключение клетки игрока; MP —
        /// свою карту). Маршрут/точки — npc.Schedule (CityDefs.NpcSchedules).
        /// </summary>
        public static void UpdateNpcSchedule(Entity npc, float dt,
            Func<int, int, bool>? canWalk = null)
        {
            var route = npc.Schedule;
            if (route == null || route.Length == 0) return;

            // Пауза на точке (или секундное ожидание, если путь перекрыт)
            if (npc.WaitTimer > 0f)
            {
                npc.WaitTimer -= dt;
                return;
            }

            var wp = route[npc.WaypointIndex];
            npc.ActionLabel = wp.Action;
            npc.StepTimer += dt;
            while (npc.StepTimer >= StepInterval)
            {
                npc.StepTimer -= StepInterval;

                if (npc.X == wp.X && npc.Y == wp.Y)
                {
                    // Точка достигнута: пауза + подпись действия, далее —
                    // следующая точка маршрута (цикл по массиву)
                    npc.WaitTimer = Math.Max(0f, wp.Wait);
                    npc.ActionLabel = wp.Action;
                    npc.WaypointIndex = (npc.WaypointIndex + 1) % route.Length;
                    break;
                }

                if (!TryStep(npc, wp, canWalk))
                {
                    // Путь перекрыт (игрок/моб встал в дверях) — секундная
                    // пауза и новая попытка, без телепортов и застреваний.
                    npc.WaitTimer = 1f;
                    break;
                }
            }
        }

        /// <summary>Один шаг по оси к точке маршрута (сначала X, затем Y).
        /// false — оба направления перекрыты.</summary>
        private static bool TryStep(Entity npc, NpcWaypoint wp,
            Func<int, int, bool>? canWalk)
        {
            int dx = Math.Sign(wp.X - npc.X);
            int dy = Math.Sign(wp.Y - npc.Y);
            if (dx != 0 && CanEnter(x: npc.X + dx, y: npc.Y, canWalk))
            {
                npc.X += dx;
                return true;
            }
            if (dy != 0 && CanEnter(x: npc.X, y: npc.Y + dy, canWalk))
            {
                npc.Y += dy;
                return true;
            }
            return false;
        }

        private static bool CanEnter(int x, int y, Func<int, int, bool>? canWalk) =>
            canWalk == null || canWalk(x, y);
    }
}
