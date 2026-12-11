using System;
using System.Collections.Generic;
using Aethelgard.Entities;
using Microsoft.Xna.Framework;

namespace Aethelgard.Data
{

    /// <summary>Стихия атаки/защиты (RO-подобная система).</summary>
    public enum Element
    {
        Neutral = 0,
        Fire = 1,
        Water = 2,
        Earth = 3,
        Wind = 4,
        Ice = 5,
        Lightning = 6,
        Holy = 7,
        Shadow = 8,
    }

    /// <summary>Раса монстра — хранится в бестиарии и показывается в UI.</summary>
    public enum MonsterRace
    {
        Beast = 0,
        Humanoid = 1,
        Undead = 2,
        Demon = 3,
        Dragon = 4,
        Elemental = 5,
        Insect = 6,
        Plant = 7,
        Construct = 8,
        Aquatic = 9,
    }

    /// <summary>Размер монстра — влияет на масштаб спрайта и читаемость в бою.</summary>
    public enum MonsterSize
    {
        Small = 0,
        Medium = 1,
        Large = 2,
        Giant = 3,
    }

    /// <summary>
    /// Единая матрица стихийных множителей: урон = базовый × Multiplier(атака, защита).
    /// Одна таблица на весь проект — её читают Rules (ближний бой, снаряды, магия),
    /// CombatSystem (сообщения/флоаты) и UI (подсказки).
    /// </summary>
    public static class Elements
    {
        private const int Count = 9;

        // Строка — стихия атаки, столбец — стихия защиты.
        // 1.0 — нейтрально, >1 — сильнее, <1 — слабее.
        private static readonly double[,] Matrix = BuildMatrix();

        private static double[,] BuildMatrix()
        {
            var m = new double[Count, Count];
            for (int a = 0; a < Count; a++)
                for (int d = 0; d < Count; d++)
                    m[a, d] = 1.0;

            // Одноимённая стихия сопротивляется сама себе.
            for (int i = 1; i < Count; i++) m[i, i] = 0.5;

            // Fire: силён против льда и земли, слаб против воды.
            m[(int)Element.Fire, (int)Element.Ice] = 2.0;
            m[(int)Element.Fire, (int)Element.Earth] = 1.5;
            m[(int)Element.Fire, (int)Element.Water] = 0.5;

            // Water: гасит огонь, размывает землю, слаб против ветра/молний.
            m[(int)Element.Water, (int)Element.Fire] = 2.0;
            m[(int)Element.Water, (int)Element.Earth] = 1.5;
            m[(int)Element.Water, (int)Element.Wind] = 0.5;
            m[(int)Element.Water, (int)Element.Lightning] = 0.5;

            // Earth: заземляет молнии, слаб против ветра и огня.
            m[(int)Element.Earth, (int)Element.Lightning] = 2.0;
            m[(int)Element.Earth, (int)Element.Wind] = 0.5;
            m[(int)Element.Earth, (int)Element.Fire] = 0.5;

            // Wind: сдувает землю и воду, слаб против льда.
            m[(int)Element.Wind, (int)Element.Earth] = 2.0;
            m[(int)Element.Wind, (int)Element.Water] = 1.5;
            m[(int)Element.Wind, (int)Element.Ice] = 0.5;

            // Ice: сковывает ветер, слаб против огня.
            m[(int)Element.Ice, (int)Element.Wind] = 1.5;
            m[(int)Element.Ice, (int)Element.Fire] = 0.5;

            // Lightning: бьёт по воде и ветру, бесполезен против земли.
            m[(int)Element.Lightning, (int)Element.Water] = 2.0;
            m[(int)Element.Lightning, (int)Element.Wind] = 1.5;
            m[(int)Element.Lightning, (int)Element.Earth] = 0.25;

            // Свет и тьма — взаимно сильны.
            m[(int)Element.Holy, (int)Element.Shadow] = 2.0;
            m[(int)Element.Shadow, (int)Element.Holy] = 2.0;

            return m;
        }

        public static double Multiplier(Element attack, Element defense)
        {
            int a = (int)attack, d = (int)defense;
            if (a < 0 || a >= Count || d < 0 || d >= Count) return 1.0;
            return Matrix[a, d];
        }

        public static Element Parse(string? value) =>
            Enum.TryParse<Element>(value, ignoreCase: true, out var e) ? e : Element.Neutral;

        public static MonsterRace ParseRace(string? value) =>
            Enum.TryParse<MonsterRace>(value, ignoreCase: true, out var r) ? r : MonsterRace.Beast;

        public static MonsterSize ParseSize(string? value) =>
            Enum.TryParse<MonsterSize>(value, ignoreCase: true, out var s) ? s : MonsterSize.Medium;

        public static string Name(Element e) => e switch
        {
            Element.Fire => "Огонь",
            Element.Water => "Вода",
            Element.Earth => "Земля",
            Element.Wind => "Ветер",
            Element.Ice => "Лёд",
            Element.Lightning => "Молния",
            Element.Holy => "Свет",
            Element.Shadow => "Тьма",
            _ => "Нейтраль",
        };

        public static string RaceName(MonsterRace r) => r switch
        {
            MonsterRace.Humanoid => "Гуманоид",
            MonsterRace.Undead => "Нежить",
            MonsterRace.Demon => "Демон",
            MonsterRace.Dragon => "Дракон",
            MonsterRace.Elemental => "Элементаль",
            MonsterRace.Insect => "Насекомое",
            MonsterRace.Plant => "Растение",
            MonsterRace.Construct => "Конструкт",
            MonsterRace.Aquatic => "Водный",
            _ => "Зверь",
        };

        public static string SizeName(MonsterSize s) => s switch
        {
            MonsterSize.Small => "мелкий",
            MonsterSize.Large => "крупный",
            MonsterSize.Giant => "гигантский",
            _ => "средний",
        };

        public static float SizeScale(MonsterSize s) => s switch
        {
            MonsterSize.Small => 0.8f,
            MonsterSize.Large => 1.35f,
            MonsterSize.Giant => 1.8f,
            _ => 1.0f,
        };

        /// <summary>Цвет стихии для UI/флоатов.</summary>
        public static Color ColorOf(Element e) => e switch
        {
            Element.Fire => new Color(255, 120, 60),
            Element.Water => new Color(80, 150, 255),
            Element.Earth => new Color(160, 120, 70),
            Element.Wind => new Color(150, 230, 170),
            Element.Ice => new Color(160, 220, 255),
            Element.Lightning => new Color(255, 235, 90),
            Element.Holy => new Color(255, 245, 190),
            Element.Shadow => new Color(150, 100, 200),
            _ => new Color(210, 210, 210),
        };

        /// <summary>
        /// Стихия атаки сущности: у игрока — стихия оружия (иначе Neutral),
        /// у монстра — поле Element из бестиария.
        /// </summary>
        public static Element AttackElementOf(Entity attacker)
        {
            if (attacker is Player player)
            {
                var (baseKey, _) = ItemData.ParseItemKey(player.Weapon);
                var weapon = ItemData.Get(baseKey);
                return weapon != null && weapon.Element != Element.Neutral
                    ? weapon.Element
                    : Element.Neutral;
            }
            return attacker.Element;
        }

        /// <summary>Стихия защиты сущности: у игрока — стихия брони, у монстра — бестиарий.</summary>
        public static Element DefenseElementOf(Entity defender)
        {
            if (defender is Player player)
            {
                var (baseKey, _) = ItemData.ParseItemKey(player.Armor);
                var armor = ItemData.Get(baseKey);
                return armor != null && armor.Element != Element.Neutral
                    ? armor.Element
                    : Element.Neutral;
            }
            return defender.Element;
        }

        /// <summary>Подпись «Огонь vs Лёд ×2» для сообщений и UI.</summary>
        public static string Describe(Element attack, Element defense)
        {
            double m = Multiplier(attack, defense);
            return $"{Name(attack)} vs {Name(defense)} ×{m:0.##}";
        }
    }
}
