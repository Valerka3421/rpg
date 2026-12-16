using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.World;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.Systems;
using Aethelgard.Net;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Combat rules: attack resolution, damage, XP, gold, loot, magic.
    /// Ported from Python core/rules.py. Shared between single-player and MP.
    /// </summary>
    public static class Rules
    {
        private static readonly SafeRandom Rng = new();

        // ── Модификаторы окружения (день/ночь, погода) ──

        /// <summary>Ночью монстры бьют на +20% (применяется в ResolveAttack
        /// к урону по игроку; днём — 1).</summary>
        public static float NightAtkMul => Config.IsNight() ? 1.2f : 1f;

        /// <summary>Скорость движения игрока: в дождь −10% (применяется к
        /// кулдауну шага в SP; иначе — 1).</summary>
        public static float PlayerSpeedMul => Config.Weather == Weather.Rain ? 0.9f : 1f;

        /// <summary>Поправка радиуса видимости/тьмы: ночь −1, туман −2
        /// (сумма; кламп ≥2 — в месте применения).</summary>
        public static int ViewRadiusMod =>
            (Config.IsNight() ? -1 : 0) + (Config.Weather == Weather.Fog ? -2 : 0);
    
        public class AttackResult
        {
            public int Damage;
            public bool Crit;
            public bool Dodged;
            public double ElementMultiplier = 1.0;
            public string? StatusApplied;
            public int Healed;       // вампиризм
            public int ThornsDamage; // ответный урон шипов
        }

        /// <summary>
        /// Доля урона, которую срезает DEF: 3% за пункт, не более 75%.
        /// Защита процентная, а не вычитаемая — иначе при DEF ≥ ATK
        /// персонаж получал ровно 1 урон и был неуязвим.
        /// </summary>
        public static double DefenseReduction(Entity defender)
        {
            if (defender == null) return 0.0;
            return Math.Min(Config.DefReductionCap,
                            Math.Max(0, defender.Df) * Config.DefReductionPerPoint);
        }

        /// <summary>Урон после процентной защиты: atk × (1 − reduction), минимум 1.</summary>
        public static int DamageAfterDefense(int atk, Entity defender)
        {
            double incoming = Math.Max(1, atk);
            return Math.Max(1, (int)Math.Round(incoming * (1.0 - DefenseReduction(defender))));
        }
    
        /// <summary>
        /// Resolve a melee attack: attacker → defender.
        /// Уклонение — только у игрока-защитника, крит — только у игрока-атакера
        /// (как в core/rules.py:resolve_attack).
        /// </summary>
        public static AttackResult ResolveAttack(Entity attacker, Entity defender, bool ranged = false)
        {
            var result = new AttackResult();
            AnimationSystem.OnAttack(attacker);
    
            // Dodge check (only vs player)
            float dodge = 0f;
            if (defender is Player p) dodge = p.DodgeChance;
            if (Rng.NextDouble() < dodge)
            {
                result.Dodged = true;
                return result;
            }
    
            // Base damage: процентная защита DEF (3%/пункт, потолок 75%),
            // затем случайный разброс ±DmgSpread.
            int baseDmg = DamageAfterDefense(attacker.Atk, defender);
            baseDmg += Rng.Next(-Config.DmgSpread, Config.DmgSpread + 1);

            // Ночь: монстры бьют больнее (NightAtkMul ×1.2) — только урон
            // ПО ИГРОКУ от неигрового атакующего (ближний бой и снаряды).
            if (defender is Player && attacker is not Player)
                baseDmg = (int)(baseDmg * NightAtkMul);

            // Crit (only player attacker)
            float crit = 0f;
            if (attacker is Player ap) crit = ap.CritChance;
            if (Rng.NextDouble() < crit)
            {
                double critMult = Config.CritMult
                    + (attacker is Player cp ? cp.Effect("crit_mult") : 0.0);
                baseDmg = (int)(baseDmg * critMult);
                result.Crit = true;
            }
    
            // Rage bonus (эффект rage при HP < 50%)
            if (attacker is Player rap) baseDmg = (int)(baseDmg * rap.RageBonus);

            // Стихии: урон × множитель(атака, защита).
            result.ElementMultiplier = Elements.Multiplier(
                Elements.AttackElementOf(attacker), Elements.DefenseElementOf(defender));
            if (result.ElementMultiplier != 1.0)
                baseDmg = Math.Max(1, (int)Math.Round(baseDmg * result.ElementMultiplier));

            // Ниндзя: дальняя атака оружием ближнего боя добавляет урон
            // самого оружия (эффект ranged_melee), а не только общий ATK.
            if (ranged && attacker is Player rmp && rmp.Effect("ranged_melee") > 0)
                baseDmg += Math.Max(1, rmp.RangedMeleeBonus);
    
            result.Damage = Math.Max(1, baseDmg);
            defender.Hp -= result.Damage;
            AnimationSystem.OnHurt(defender);
    
            // Apply ability status (ABILITY_TO_STATUS из statuses.json)
            if (!string.IsNullOrEmpty(attacker.Ability) && result.Damage > 0 &&
                StatusData.AbilityToStatus.TryGetValue(attacker.Ability, out var status))
            {
                defender.AddStatus(status);
                result.StatusApplied = status;
            }
    
            // Маг воды: шанс замедлить цель обычной атакой (slow_hit).
            if (attacker is Player slowAtt && defender.Alive && result.Damage > 0)
            {
                double slowChance = slowAtt.Effect("slow_hit");
                if (slowChance > 0 && Rng.NextDouble() < slowChance)
                {
                    defender.AddStatus("slow");
                    result.StatusApplied = "slow";
                }
            }
    
            // Vampire / lifesteal: heal = max(1, damage * pct), минимум 5% у перка
            if (attacker is Player vamp && result.Damage > 0)
            {
                double pct = vamp.Lifesteal;
                if (vamp.Vampire) pct = Math.Max(pct, 0.05);
                if (pct > 0)
                {
                    int heal = Math.Max(1, (int)(result.Damage * pct));
                    int before = vamp.Hp;
                    vamp.Hp = Math.Min(vamp.MaxHp, vamp.Hp + heal);
                    result.Healed = vamp.Hp - before;
                }
            }

            // Способность монстра «vampire»: высасывает 50% нанесённого урона
            // (раньше вампир травил — Ability «poison» по переносу из JSON;
            // чемпионский модификатор «Кровопийца» — отдельный хук
            // CombatSystem.OnMonsterHitPlayer, обычный вампир лечится здесь).
            if (attacker.Ability == "vampire" && result.Damage > 0 && attacker.Hp > 0)
            {
                int heal = Math.Max(1, result.Damage / 2);
                int before = attacker.Hp;
                attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + heal);
                result.Healed += attacker.Hp - before;
            }

            // Thorns: ответный урон
            if (defender is Player dp && dp.Thorns && result.Damage > 0 && attacker.Alive)
            {
                attacker.Hp -= Config.ThornsDamage;
                result.ThornsDamage = Config.ThornsDamage;
            }
    
            return result;
        }
    
        /// <summary>
        /// Двойной удар: перк double_strike даёт второй удар с шансом 0.15.
        /// Возвращает результат второго удара или null.
        /// </summary>
        public static AttackResult? TryDoubleStrike(Player attacker, Entity defender, bool ranged = false)
        {
            if (!attacker.DoubleStrike) return null;
            if (Rng.NextDouble() >= Config.DoubleStrikeChance) return null;
            if (!defender.Alive || !attacker.Alive) return null;
            return ResolveAttack(attacker, defender, ranged);
        }
    
        /// <summary>
        /// Award kill rewards: XP (в MP — 70/30), gold, drops, mana crystals.
        /// Золото: randint(2, 5+depth), босс +30+depth*10, greedy ×1.5.
        /// (core/rules.py:kill_reward, net/core.py — делёж XP 70/30)
        /// </summary>
        public static void AwardKill(Player killer, Entity monster, int depth = 1,
            List<Player>? allPlayers = null)
        {
            // XP: в MP убийце 70%, остальным — делёж 30%
            if (allPlayers != null && allPlayers.Count > 1)
                AwardKillXp(killer, monster, allPlayers);
            else
                killer.GainXp(monster.XpValue);
    
            // Gold
            var def = MonsterData.Get(!string.IsNullOrEmpty(monster.MonsterKey)
                ? monster.MonsterKey : null)
                ?? MonsterData.ByCh(monster.Ch.ToString());
            if (def == null || def.Gold)
            {
                int gold = Rng.Next(2, 6 + Math.Max(0, depth));
                if (monster.Boss) gold += 30 + depth * 10;
                // Элита вдвое опаснее обычной особи (ApplyElite: HP/ATK ×2),
                // поэтому и кошелёк толще; чемпион — промежуточный множитель.
                // Применяется ДО Greedy/GoldPct, чтобы процентные бонусы
                // считались уже от увеличенной суммы.
                if (monster.Elite) gold *= 3;
                else if (monster.Champion != 0) gold = gold * 3 / 2;
                if (killer.Greedy) gold = (int)(gold * 1.5);
                if (killer.GoldPct > 0) gold += Math.Max(1, (int)(gold * killer.GoldPct));
                killer.Gold += gold;
            }
    
            // Drops (таблица MONSTER_DROPS по глифу + BOSS_DROPS + шанс
            // снаряжения). drop_pct из узлов/класса повышает шанс каждой
            // строки таблицы и шанс предмета. Элита/чемпион передаются в
            // ролл: у них выше шанс экипировки, а AddLootItem крутит
            // аффиксную редкость как у босса (редкий/мастерский лут).
            string monsterKey = !string.IsNullOrEmpty(monster.MonsterKey)
                ? monster.MonsterKey : def?.Key ?? "";
            bool champion = monster.Champion != 0;
            foreach (var drop in DungeonGen.RollDrops(
                         monsterKey, monster.Ch, depth, killer.Effect("drop_pct"),
                         elite: monster.Elite, champion: champion))
                killer.AddLootItem(drop, 1,
                    boss: monster.Boss || monster.Elite || champion);
    
            // Mana crystal: шанс 8% с любого моба (размер по max_hp)
            var crystal = MonsterData.RollManaCrystal(monster);
            if (crystal != null) killer.AddItem(crystal, 1);
        }
    
        /// <summary>
        /// MP-награда за килл: 70% XP убийце, 30% делятся остальные
        /// (net/core.py:1039-1049).
        /// </summary>
        public static void AwardKillXp(Player killer, Entity monster,
            IEnumerable<Player> allPlayers)
        {
            int total = monster.XpValue;
            killer.GainXp((int)Math.Round(total * 0.70));
            var others = allPlayers.Where(pl => pl != killer && pl.Alive).ToList();
            if (others.Count == 0) return;
            int share = Math.Max(1, (int)Math.Round(total * 0.30) / others.Count);
            foreach (var pl in others) pl.GainXp(share);
        }
    
        // ── Магия: свитки и руны (core/rules.py:_use_scroll + items.py) ──
    
        public class CastResult
        {
            public bool Ok;
            public string Message = "";
            public List<(int X, int Y, int Damage)> Hits = new();
            public int Healed;
            public string? StatusApplied;
        }
    
        /// <summary>Радиус AOE огненного шара 3×3 (радиус 1).</summary>
        public const int FireballRadius = 1;
        /// <summary>Радиус заморозки — 5 клеток.</summary>
        public const int FreezeRadius = 5;
    
        /// <summary>
        /// Применить свиток или руну. Списывает ману только если эффект сработал.
        /// scroll_fireball — урон 3×3 вокруг целевой клетки; scroll_freeze — slow
        /// монстрам в радиусе 5; молния — одиночная цель (ТЗ), лечащие — HP.
        /// </summary>
        public static CastResult CastMagic(Player player, Dungeon map, string baseKey)
        {
            var def = ItemData.Get(baseKey);
            var result = new CastResult();
            if (def == null)
            {
                result.Message = "Неизвестное заклинание.";
                return result;
            }

            int cost = def.ManaCost;
            if (player.Mana < cost)
            {
                result.Message = $"Not enough mana ({cost} MP required).";
                return result;
            }

            // Поле Effect имеет приоритет; старые ключи без него определяются
            // по имени (совместимость с рунами/свитками).
            string effect = def.Effect ?? "";
            string key = baseKey;
            if (string.IsNullOrEmpty(effect))
            {
                if (key.Contains("heal")) effect = "heal";
                else if (key.Contains("ward") || key.Contains("guard")) effect = "ward";
                else if (key.Contains("lightning")) effect = "lightning";
                else if (key.Contains("freeze") || key.Contains("frost")) effect = "freeze";
                else if (key.Contains("fire") || key.Contains("inferno") || key.Contains("flame"))
                    effect = "fireball";
            }

            int baseDmg = Math.Max(0, def.IntValue);
            int dmg = baseDmg + Math.Max(0, player.TotalInt);
            bool cast = false;

            switch (effect)
            {
                case "heal":
                {
                    int heal = def.Heal > 0 ? def.Heal : def.IntValue;
                    if (heal <= 0)
                    {
                        result.Message = "Свиток не сработал.";
                        return result;
                    }
                    if (player.Hp >= player.MaxHp)
                    {
                        result.Message = "HP уже полное.";
                        return result;
                    }
                    int before = player.Hp;
                    player.Hp = Math.Min(player.MaxHp, player.Hp + heal);
                    result.Healed = player.Hp - before;
                    cast = result.Healed > 0;
                    break;
                }

                case "ward":
                {
                    // ward → каменная кожа (в данных нет статуса «ward»).
                    player.AddStatus("stone_skin", 20);
                    player.Recalc(); // статус меняет кэшированные ATK/DEF
                    result.StatusApplied = "stone_skin";
                    cast = true;
                    break;
                }

                case "lightning":
                {
                    var target = NearestMonster(map, player.X, player.Y, 8);
                    if (target == null)
                    {
                        result.Message = "Нет целей для молнии.";
                        return result;
                    }
                    target.Hp -= dmg;
                    target.AddStatus("slow", 2);
                    result.Hits.Add((target.X, target.Y, dmg));
                    result.StatusApplied = "slow";
                    cast = true;
                    break;
                }

                case "fireball":
                {
                    var target = NearestMonster(map, player.X, player.Y, 8);
                    if (target == null)
                    {
                        result.Message = "Нет целей для огня.";
                        return result;
                    }
                    foreach (var m in map.Monsters.Where(m => m.Alive).ToList())
                    {
                        if (Math.Abs(m.X - target.X) <= FireballRadius &&
                            Math.Abs(m.Y - target.Y) <= FireballRadius)
                        {
                            m.Hp -= dmg;
                            m.AddStatus("burning", 3);
                            result.Hits.Add((m.X, m.Y, dmg));
                        }
                    }
                    cast = result.Hits.Count > 0;
                    break;
                }

                case "freeze":
                {
                    int dur = Math.Max(1, def.IntValue);
                    foreach (var m in map.Monsters.Where(m => m.Alive))
                    {
                        if (Math.Abs(m.X - player.X) <= FreezeRadius &&
                            Math.Abs(m.Y - player.Y) <= FreezeRadius)
                        {
                            m.AddStatus("slow", dur);
                            result.StatusApplied = "slow";
                            cast = true;
                        }
                    }
                    if (!cast)
                    {
                        result.Message = "Рядом нет врагов.";
                        return result;
                    }
                    break;
                }

                default:
                    // Неизвестный эффект — применяем явный статус предмета ниже.
                    break;
            }

            // Явный статус предмета (не путать с эффектом).
            if (!string.IsNullOrEmpty(def.Status) && result.StatusApplied == null)
            {
                player.AddStatus(def.Status);
                player.Recalc(); // статус меняет кэшированные ATK/DEF
                result.StatusApplied = def.Status;
                cast = true;
            }

            if (!cast)
            {
                result.Message = "Свиток не сработал — нет подходящей цели.";
                return result;
            }

            player.Mana -= cost;
            result.Ok = true;
            result.Message = $"Cast {def.Name} (-{cost} MP).";
            return result;
        }

        /// <summary>Ближайший живой монстр в радиусе (манхэттенское расстояние).</summary>
        private static Entity? NearestMonster(Dungeon map, int x, int y, int maxDist)
        {
            Entity? best = null;
            int bestDist = int.MaxValue;
            foreach (var m in map.Monsters)
            {
                if (!m.Alive || m.IsNpc) continue;
                int dist = Math.Abs(m.X - x) + Math.Abs(m.Y - y);
                if (dist <= maxDist && dist < bestDist)
                {
                    bestDist = dist;
                    best = m;
                }
            }
            return best;
        }
    
        // HitArea удалён: fireball в CastMagic сам бьёт по области 3×3
        // (FireballRadius = 1); отдельный помощник не использовался.
    
        // ── Крафт (core/rules.py:craft_item) ──
    
        public class CraftResult
        {
            public bool Ok;
            public string Message = "";
            public string? ItemKey;
            public int Quality;      // +N качество
            public double Accuracy;  // точность мини-игры
            public int CraftXp;
        }
    
        /// <summary>Качество из точности мини-игры (py quality_from_accuracy):
        /// ≥0.93→+3, ≥0.72→+2, ≥0.42→+1, иначе 0; плюс целый бонус узлов
        /// веток (craft_quality_bonus), кламп 0..3.</summary>
        public static int QualityFromAccuracy(double accuracy, int bonus = 0)
        {
            int quality = accuracy >= 0.93 ? 3 : accuracy >= 0.72 ? 2
                : accuracy >= 0.42 ? 1 : 0;
            return Math.Max(0, Math.Min(3, quality + bonus));
        }

        /// <summary>Качество без мини-игры (py roll_craft_quality): редкий
        /// шанс бонуса, растущий от узлов ветки — roll < 0.05+0.05·bonus → 1,
        /// roll < 0.015+0.01·bonus → 2, roll < 0.004 → 3; затем + bonus,
        /// кламп 0..3.</summary>
        public static int RollCraftQuality(int bonus)
        {
            double roll = Rng.NextDouble();
            int quality = 0;
            if (roll < 0.05 + 0.05 * bonus) quality = 1;
            if (roll < 0.015 + 0.01 * bonus) quality = 2;
            if (roll < 0.004) quality = 3;
            return Math.Max(0, Math.Min(3, quality + bonus));
        }
    
        /// <summary>
        /// Множитель опыта крафта. Оставлен для обратной совместимости:
        /// теперь множители приходят из ClassData.Def.Effects.
        /// </summary>
        public static double CraftClassMultiplier(string classKey) => classKey switch
        {
            "blacksmith" or "magic_engineer" or "alchemist" or "herbalist" => 2.5,
            "potionmaker" => 1.5,
            "apprentice" => 1.25,
            "artisan" => 1.10,
            _ => 1.0,
        };
    
        /// <summary>
        /// Скрафтить предмет. Требует материалы (qty партий), уровень ветки
        /// ≥ skill_req, чертёж — для особых рецептов, класс ветки artisan —
        /// для craft_classes. Качество +N — только для снаряжения.
        /// </summary>
        public static CraftResult CraftItem(Player player, string itemKey, int qty,
            double accuracy, int recipeIndex = 0)
        {
            var result = new CraftResult();
            var def = ItemData.Get(itemKey);
            if (def == null || !def.HasRecipe)
            {
                result.Message = "Неизвестный рецепт.";
                return result;
            }
    
            qty = Math.Max(1, Math.Min(9, qty));
    
            // Гейт ветки ремесла
            string branch = ItemData.CategoryOf(itemKey);
            int branchLevel = player.CraftLevels.GetValueOrDefault(branch, 1);
            if (def.SkillReq > branchLevel)
            {
                result.Message = $"Requires {branch} level {def.SkillReq}.";
                return result;
            }
    
            // Особые рецепты: чертёж + класс ветки artisan
            if (!string.IsNullOrEmpty(def.BlueprintRequired) &&
                !player.Blueprints.Contains(def.BlueprintRequired))
            {
                result.Message = "Требуется чертёж.";
                return result;
            }
            // Классовый гейт: рецепт доступен только перечисленным классам
            // (зелья баффов — алхимик, яды/эликсиры — знахарь и т.п.).
            // Базовый ремесленник не обходит гейт: иначе эксклюзивные
            // рецепты повышений теряли бы смысл.
            if (def.CraftClasses.Length > 0 && !def.CraftClasses.Contains(player.ClassKey))
            {
                result.Message = "Этот предмет могут создавать только ремесленники.";
                return result;
            }
    
            // Материалы: qty партий
            var (mats, count, idx) = ItemData.SelectRecipe(itemKey, player.Inventory, recipeIndex);
            if (mats == null)
            {
                result.Message = "Рецепта нет.";
                return result;
            }
            int batches = qty / Math.Max(1, count);
            if (batches < 1)
            {
                result.Message = "Недостаточно материалов даже на одну партию.";
                return result;
            }
            foreach (var (mat, need) in mats)
            {
                if (player.ItemCount(mat) < need * batches)
                {
                    result.Message = $"Not enough {ItemData.DisplayName(mat)}.";
                    return result;
                }
            }
            foreach (var (mat, need) in mats)
                player.RemoveItem(mat, need * batches);
    
            // Качество — только снаряжение (EQUIP_TYPES). Формулы py rules.py:
            // с мини-игрой — quality_from_accuracy(accuracy, bonus), без неё
            // (accuracy < 0, py quality=None) — roll_craft_quality; bonus —
            // целый craft_quality_bonus из узлов веток, итог клампится 0..3.
            int quality = 0;
            if (ItemData.IsEquipment(def))
            {
                int qBonus = (int)player.Effect("craft_quality");
                quality = accuracy >= 0.0
                    ? QualityFromAccuracy(accuracy, qBonus)
                    : RollCraftQuality(qBonus);
            }
            string outKey = ItemData.MakeLootKey(itemKey, quality);
    
            // Кузнец: extra_stats (0..3) — дополнительные характеристики
            // сверх качества +0..3. Каждая партия получает свой набор аффиксов,
            // поэтому ключи уникальны и предметы не слипаются в один стек.
            int extraStats = Math.Clamp((int)player.Effect("extra_stats"), 0, 3);
            bool extraOnEquipment = extraStats > 0 && ItemData.IsEquipment(def);
            for (int i = 0; i < batches; i++)
            {
                string craftedKey = extraOnEquipment
                    ? ItemData.MakeCraftedAffixKey(itemKey, quality, extraStats)
                    : outKey;
                player.AddItem(craftedKey, 1);
                if (i == 0) outKey = craftedKey;
            }
    
            // Опыт ветки: (6 + tier*4 + level_req*2) * count * множители.
            // Множители берутся из эффектов класса (craft_xp + профильная ветка).
            int xpPer = (6 + def.Tier * 4 + def.SkillReq * 2) * Math.Max(1, count);
            string branchXpKey = branch switch
            {
                "blacksmith" => "smithing_xp",
                "alchemy" => "alchemy_xp",
                "magic_engineering" => "engineering_xp",
                _ => "craft_xp",
            };
            double mult = 1.0 + player.Effect("craft_xp") + player.Effect(branchXpKey);
            int xp = Math.Max(1, (int)Math.Round(xpPer * batches * mult));
            AddCraftXp(player, branch, xp);
    
            result.Ok = true;
            result.ItemKey = outKey;
            result.Quality = quality;
            result.Accuracy = accuracy;
            result.CraftXp = xp;
            result.Message = $"Создано: {ItemData.DisplayName(outKey)}" +
                (quality > 0 ? $" (+{quality})" : "") + $" (+{xp} XP)";
            return result;
        }
    
        /// <summary>Начислить опыт ветки ремесла с уровнем по кривой.</summary>
        public static void AddCraftXp(Player player, string branch, int xp)
        {
            int cur = player.CraftXp.GetValueOrDefault(branch);
            int level = player.CraftLevels.GetValueOrDefault(branch, 1);
            cur += xp;
            while (level < Config.SkillCap && cur >= RecipeData.SkillXpToNext(level))
            {
                cur -= RecipeData.SkillXpToNext(level);
                level++;
            }
            player.CraftXp[branch] = cur;
            player.CraftLevels[branch] = level;
        }
    
        // ── Сундук и запертая дверь ──
    
        /// <summary>
        /// Open a chest at (x,y) — items go to player inventory.
        /// </summary>
        public static string? OpenChest(Dungeon dungeon, Player player, int x, int y)
        {
            if (dungeon.TileAt(x, y) != Tile.Chest) return null;
    
            // Pre-generated loot (по стекам из ChestLoot или единичный Items-ключ).
            // Снаряжение из сундуков может получить аффиксную редкость
            // (AddLootItem: редкий 8%, мастерский 2%).
            string? lootKey = null;
            if (dungeon.ChestLoot.TryGetValue((x, y), out var lootStack))
            {
                foreach (var (key, count) in lootStack)
                {
                    if (count > 0) player.AddLootItem(key, count);
                    lootKey = key;
                }
                dungeon.ChestLoot.Remove((x, y));
            }
            else if (dungeon.Items.TryGetValue((x, y), out var key2))
            {
                player.AddLootItem(key2, 1);
                lootKey = key2;
            }
    
            dungeon.Tiles[y][x] = Tile.Floor;
            dungeon.Items.Remove((x, y));
            return lootKey;
        }
    
        /// <summary>
        /// Try to unlock a locked door — requires boss_key in inventory.
        /// Открывает все клетки запертой двери (BossDoorCells).
        /// </summary>
        public static bool TryUnlockDoor(Player player, Dungeon dungeon, int x, int y)
        {
            if (dungeon.TileAt(x, y) != Tile.LockedDoor) return false;
            if (!player.Inventory.ContainsKey("boss_key")) return false;
    
            player.RemoveItem("boss_key", 1);
            dungeon.Tiles[y][x] = Tile.Floor;
            foreach (var (dx, dy) in dungeon.BossDoorCells)
                if (dungeon.TileAt(dx, dy) == Tile.LockedDoor)
                    dungeon.Tiles[dy][dx] = Tile.Floor;
            dungeon.BossDoorCells.Clear();
            return true;
        }
    
        /// <summary>
        /// Initialize action timers for all monsters (jittered ±20%,
        /// боссы — 0.55 c, обычные — 0.35 c: MONSTER_ACTION_INTERVAL).
        /// </summary>
        public static void InitActionTimers(List<Entity> monsters)
        {
            foreach (var m in monsters)
            {
                float interval = m.Boss ? Config.BossActionInterval : Config.MonsterActionInterval;
                m.ActionTimer = interval * (1f + (float)(Rng.NextDouble() - 0.5) * 2f * Config.MonsterActionJitter);
            }
        }
    }
}
