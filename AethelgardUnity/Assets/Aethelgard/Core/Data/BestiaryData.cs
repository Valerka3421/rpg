using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.World;

namespace Aethelgard.Data
{
    /// <summary>
    /// Данные бестиария: раса, размер и короткое описание вида. Раньше
    /// <see cref="MonsterRace"/> и <see cref="MonsterSize"/> были объявлены,
    /// но нигде не заполнялись — карточка вида показывала только статы и
    /// дроп. Здесь же выводятся ареал (биомы поверхности + этажи подземелья)
    /// и стихийные уязвимости, чтобы бестиарий был справочником, а не
    /// списком цифр.
    ///
    /// Таблица применяется к <see cref="MonsterData.Def"/> в статическом
    /// конструкторе MonsterData, поэтому новые виды обязаны получить запись
    /// (это проверяет BestiaryTests).
    /// </summary>
    public static class BestiaryData
    {
        public sealed class Lore
        {
            public MonsterRace Race = MonsterRace.Beast;
            public MonsterSize Size = MonsterSize.Medium;
            public string Desc = "";
        }

        private static readonly Dictionary<string, Lore> LoreByKey = new()
        {
            // ── Подземелье: сюжетные этажи ──
            ["rat"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Суетливый обитатель подвалов и сточных каналов, опасен лишь стаей." },
            ["goblin"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Small,
                Desc = "Мелкий жадный гоблин: бьёт исподтишка и обожает блестящие вещи." },
            ["archer"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Small,
                Desc = "Гоблин-лучник держит дистанцию и осыпает стрелами." },
            ["skeleton"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Оживлённые кости древнего воина, не знающие страха и усталости." },
            ["shaman"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Small,
                Desc = "Гоблинский шаман, мечущий огонь и проклятия." },
            ["orc"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Medium,
                Desc = "Свирепый воин-орк, полагающийся на грубую силу." },
            ["troll"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Large,
                Desc = "Медлительный, но невероятно живучий тролль, регенерирующий раны." },
            ["demon"] = new() { Race = MonsterRace.Demon, Size = MonsterSize.Large,
                Desc = "Порождение Бездны, чей удар обжигает тьмой." },
            ["vampire"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Бледный хищник ночи, восстанавливающий силы чужой кровью." },
            ["dragonling"] = new() { Race = MonsterRace.Dragon, Size = MonsterSize.Medium,
                Desc = "Молодой дракон: дышит огнём и не терпит чужаков." },
            ["golem"] = new() { Race = MonsterRace.Construct, Size = MonsterSize.Large,
                Desc = "Каменный страж, медленный, но почти неуязвимый для стали." },
            ["wraith"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Бесплотный призрак, чьё прикосновение вытягивает жизнь." },
            ["zombie"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Медленный ходячий труп, опасный в толпе." },

            // ── Глубины: новые виды 15+ ──
            ["giant_spider"] = new() { Race = MonsterRace.Insect, Size = MonsterSize.Large,
                Desc = "Паук размером с лошадь; плетёт сети в затопленных залах." },
            ["ogre"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Large,
                Desc = "Огромный дубинщик, сокрушающий всё на своём пути." },
            ["dark_knight"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Павший рыцарь в чёрных латах, служащий тьме и после смерти." },
            ["necromancer"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Medium,
                Desc = "Тёмный маг, поднимающий павших и насылающий порчу." },
            ["wyvern"] = new() { Race = MonsterRace.Dragon, Size = MonsterSize.Large,
                Desc = "Крылатая ящерица с ядовитым жалом, пикирующая с потолка." },
            ["abomination"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Large,
                Desc = "Сшитое из мёртвой плоти чудовище, источающее гниль." },
            ["frost_giant"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Giant,
                Desc = "Ледяной великан, чьи удары сковывают движение." },
            ["hellhound"] = new() { Race = MonsterRace.Demon, Size = MonsterSize.Large,
                Desc = "Гончая Преисподней, оставляющая за собой горящий след." },
            ["void_wraith"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Обрывок пустоты, стирающий саму память о жертве." },

            // ── Поверхность: звери и обитатели биомов ──
            ["deer"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Medium,
                Desc = "Пугливый олень — лёгкая добыча для охотника." },
            ["wolf"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Medium,
                Desc = "Стайный хищник, нападающий на отставших." },
            ["bear"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Large,
                Desc = "Хозяин леса: медлителен, но сокрушителен." },
            ["slime"] = new() { Race = MonsterRace.Elemental, Size = MonsterSize.Small,
                Desc = "Желейная масса, растворяющая снаряжение." },
            ["boar"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Medium,
                Desc = "Вспыльчивый кабан, бьющий клыками без предупреждения." },
            ["crab"] = new() { Race = MonsterRace.Aquatic, Size = MonsterSize.Small,
                Desc = "Панцирный обитатель побережья, больно щиплет." },
            ["murloc"] = new() { Race = MonsterRace.Aquatic, Size = MonsterSize.Small,
                Desc = "Болотный рыболюд, вооружённый костяным копьём." },
            ["turtle"] = new() { Race = MonsterRace.Aquatic, Size = MonsterSize.Medium,
                Desc = "Медленная панцирная черепаха; её панцирь — ценный материал." },
            ["fox"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Хитрая лиса, предпочитающая убегать, а не драться." },
            ["hare"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Быстрый заяц, удирающий при первой опасности." },
            ["badger"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Упрямый барсук, яростно защищающий нору." },
            ["frog"] = new() { Race = MonsterRace.Aquatic, Size = MonsterSize.Small,
                Desc = "Болотная жаба, ядовитая на ощупь." },
            ["snake"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Скользкая гадюка, чей укус отравляет кровь." },
            ["spider"] = new() { Race = MonsterRace.Insect, Size = MonsterSize.Small,
                Desc = "Мелкий паук, чья паутина замедляет добычу." },
            ["raven"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Чёрный ворон-падальщик, кружащий над полем боя." },
            ["hedgehog"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Small,
                Desc = "Колючий ёж, сворачивающийся в шар при угрозе." },
            ["lynx"] = new() { Race = MonsterRace.Beast, Size = MonsterSize.Medium,
                Desc = "Скрытная рысь, нападающая из засады." },

            // ── Боссы ──
            ["boss_g_5"] = new() { Race = MonsterRace.Humanoid, Size = MonsterSize.Large,
                Desc = "Король гоблинов, собравший под знамя всю стаю." },
            ["boss_l_10"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Древний лич, чьи заклинания разъедают плоть." },
            ["boss_v_15"] = new() { Race = MonsterRace.Undead, Size = MonsterSize.Medium,
                Desc = "Повелитель вампиров, правящий тенями склепа." },
            ["boss_a_20"] = new() { Race = MonsterRace.Dragon, Size = MonsterSize.Giant,
                Desc = "Древний дракон — последний страж сюжетного подземелья." },
        };

        /// <summary>Ключи, для которых есть запись бестиария (для тестов).</summary>
        public static IReadOnlyCollection<string> KnownKeys => LoreByKey.Keys;

        /// <summary>Применить расу/размер/описание к реестру видов.</summary>
        public static void ApplyToAll(IReadOnlyDictionary<string, MonsterData.Def> all)
        {
            foreach (var def in all.Values)
            {
                if (!LoreByKey.TryGetValue(def.Key, out var lore)) continue;
                def.Race = lore.Race;
                def.Size = lore.Size;
                def.Desc = lore.Desc;
            }
        }

        /// <summary>
        /// Ареал вида: названия локаций поверхности, где он есть в
        /// <see cref="Locations.BiomePools"/>, и диапазон этажей подземелья.
        /// Боссы получают этаж и (для ротации 25+) пометку «Глубины».
        /// </summary>
        public static List<string> Habitats(MonsterData.Def def)
        {
            var result = new List<string>();
            if (def.Boss)
            {
                if (def.BossDepth > 0) result.Add($"Босс этажа {def.BossDepth}");
                if (MonsterData.DepthsBossRotation.Contains(def.Key))
                    result.Add("Босс Глубин (25+)");
                return result;
            }

            foreach (var loc in Locations.All.Values)
                if (Locations.BiomePools.TryGetValue(loc.Biome, out var pool)
                    && pool.Contains(def.Key))
                    result.Add(loc.Name);

            if (!def.OverworldOnly)
                result.Add($"Подземелье (этаж {Math.Max(1, def.MinDepth)}+)");
            else if (result.Count == 0)
                result.Add("Поверхность");

            return result;
        }

        /// <summary>Все стихии (Enum.GetValues&lt;T&gt;() отсутствует в
        /// профиле .NET Standard 2.1, доступном Unity).</summary>
        private static readonly Element[] AllElements =
            { Element.Neutral, Element.Fire, Element.Water, Element.Earth,
              Element.Wind, Element.Ice, Element.Lightning, Element.Holy,
              Element.Shadow };

        /// <summary>
        /// Стихии, которым вид уязвим: атакующая стихия бьёт по защитной
        /// стихии вида с множителем &gt; 1 (матрица <see cref="Elements"/>).
        /// </summary>
        public static List<Element> Weaknesses(Element defense) =>
            AllElements
                .Where(a => a != Element.Neutral && Elements.Multiplier(a, defense) > 1.0)
                .ToList();

        /// <summary>Стихии, против которых вид сопротивляется (множитель &lt; 1).</summary>
        public static List<Element> Resistances(Element defense) =>
            AllElements
                .Where(a => Elements.Multiplier(a, defense) < 1.0)
                .ToList();

        /// <summary>HP/ATK/DEF вида на глубине depth (боссы — мягче).</summary>
        public static (int Hp, int Atk, int Df) StatsAt(MonsterData.Def def, int depth)
        {
            depth = Math.Max(1, depth);
            return def.Boss
                ? MonsterData.ScaleBossStats(def.Hp, def.Atk, def.Df, depth)
                : MonsterData.ScaleStats(def.Hp, def.Atk, def.Df, depth);
        }

        /// <summary>XP вида на глубине depth (см. MonsterData.ScaleXp).</summary>
        public static int XpAt(MonsterData.Def def, int depth) =>
            MonsterData.ScaleXp(def.Xp, Math.Max(1, depth));
    }
}
