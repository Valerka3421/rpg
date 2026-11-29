using Microsoft.Xna.Framework;
    
    namespace Aethelgard.Entities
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
    /// Точка маршрута горожанина: позиция, пауза (сек) и занятие
    /// («куёт мечи»). Маршруты — CityDefs.NpcSchedules; движение —
    /// NpcSchedule.UpdateNpcSchedule (шаг каждые 0.5 с, ~2 клетки/сек).
    /// </summary>
    public class NpcWaypoint
    {
        public int X, Y;
        public float Wait;
        public string Action = "";

        public NpcWaypoint() { }

        public NpcWaypoint(int x, int y, float wait, string action)
        {
            X = x;
            Y = y;
            Wait = wait;
            Action = action;
        }
    }

    /// <summary>
    /// Житель города: стражник, торговец или горожанин с расписанием.
    /// Фабрика строит существо из NpcDef таблицы CityData (в стиле фабрики
    /// Spawn из проекта «Пример»).
    /// </summary>
    public class Npc : Entity
    {
        private Npc() { }

        /// <summary>Создать NPC из описания в таблице города.</summary>
        public static Npc Spawn(CityData.NpcDef def, int x, int y)
        {
            var npc = new Npc
            {
                X = x,
                Y = y,
                Name = def.Name,
                Ch = def.Ch.Length > 0 ? def.Ch[0] : '?',
                Color = def.Color,
                // Стража бессмертна и бьёт мобов (UpdateGuard); горожане — 10 HP
                Hp = def.IsGuard ? 9999 : 10,
                MaxHp = def.IsGuard ? 9999 : 10,
                Atk = def.IsGuard ? 3 : 0,
                Df = 0,
                IsNpc = true,
                NpcType = def.Key,
                IsMerchant = def.IsShop,
                Immortal = def.IsGuard,
                HomeX = x,
                HomeY = y,
            };
            // Расписание из таблицы города (дом → работа → рынок → дом)
            if (CityData.NpcSchedules.TryGetValue(def.Key, out var route))
                npc.AttachSchedule(route);
            return npc;
        }

        /// <summary>Привязать маршрут расписания (путь + действия).</summary>
        public void AttachSchedule(NpcWaypoint[] route)
        {
            Schedule = route;
            WaypointIndex = 0;
            WaitTimer = 0f;
            StepTimer = 0f;
        }
    
        /// <summary>Доска заданий (B) и старейшина (E) — особые NPC города.</summary>
        public static Npc SpawnSpecial(string npcType, string name, char ch,
                                       Color color, int x, int y)
        {
            return new Npc
            {
                X = x,
                Y = y,
                Name = name,
                Ch = ch,
                Color = color,
                Hp = 1,
                MaxHp = 1,
                IsNpc = true,
                NpcType = npcType,
            };
        }
    }
}
