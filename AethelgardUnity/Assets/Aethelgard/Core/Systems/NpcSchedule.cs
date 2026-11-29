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
        /// Отправить NPC домой (телепорт к первому вэйпоинту маршрута = дом).
        /// Для резких сценариев (нужный спавн, MP): обычный SP-тик ночью ведёт
        /// NPC домой шагами (см. UpdateNpcSchedule).
        /// </summary>
        public static void SendHome(Entity npc)
        {
            var route = npc.Schedule;
            if (route == null || route.Length == 0) return;
            npc.WaypointIndex = 0;
            npc.X = route[0].X;
            npc.Y = route[0].Y;
            npc.WaitTimer = 0f;
            npc.StepTimer = 0f;
            npc.ActionLabel = Config.IsNight() ? "спит" : "дома";
        }

        /// <summary>
        /// Тик расписания NPC. canWalk — проверка проходимости клетки
        /// (SP передаёт IsWalkable карты + исключение клетки игрока; MP —
        /// свою карту). Маршрут/точки — npc.Schedule (CityDefs.NpcSchedules).
        /// Ночью (Config.IsNight) NPC с маршрутом идут к первому вэйпоинту
        /// (дом) и спят там: подпись «спит»/«дома» в npc.ActionLabel.
        /// </summary>
        public static void UpdateNpcSchedule(Entity npc, float dt,
            Func<int, int, bool>? canWalk = null)
        {
            var route = npc.Schedule;
            if (route == null || route.Length == 0) return;

            // Ночь: пока NPC не дома — идёт к первому вэйпоинту маршрута;
            // у дома — спит (без шагов и пауз расписания).
            bool night = Config.IsNight();
            var wp = route[night ? 0 : npc.WaypointIndex];
            if (night && npc.X == wp.X && npc.Y == wp.Y)
            {
                npc.WaypointIndex = 0;
                npc.ActionLabel = "спит";
                return;
            }

            // Пауза на точке (или секундное ожидание, если путь перекрыт)
            if (npc.WaitTimer > 0f)
            {
                npc.WaitTimer -= dt;
                return;
            }

            npc.ActionLabel = night ? "домой" : wp.Action;
            npc.StepTimer += dt;
            while (npc.StepTimer >= StepInterval)
            {
                npc.StepTimer -= StepInterval;

                if (npc.X == wp.X && npc.Y == wp.Y)
                {
                    // Точка достигнута: пауза + подпись действия. Днём —
                    // следующая точка маршрута (цикл по массиву); ночью —
                    // стоим на доме (индекс 0, утром маршрут пойдёт с дома).
                    npc.WaitTimer = Math.Max(0f, wp.Wait);
                    npc.ActionLabel = night ? "спит" : wp.Action;
                    npc.WaypointIndex = night
                        ? 0
                        : (npc.WaypointIndex + 1) % route.Length;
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
