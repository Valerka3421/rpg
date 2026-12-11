using System;
using Aethelgard.Entities;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Лёгкая боевая анимация: выпад при атаке и вспышка/сжатие при уроне.
    /// Модуль чистый (без Unity API): хранит только таймеры на сущности и
    /// считает смещение/масштаб. WorldRenderer читает эти значения и двигает
    /// спрайт, поэтому одна и та же логика работает в SP и MP и покрывается
    /// EditMode-тестами.
    /// </summary>
    public static class AnimationSystem
    {
        /// <summary>Длительность выпада при атаке, сек.</summary>
        public const float AttackDuration = 0.18f;
        /// <summary>Длительность вспышки при получении урона, сек.</summary>
        public const float HurtDuration = 0.22f;
        /// <summary>Пик выпада в пикселях дизайн-координат (тайл = Config.TileSize).</summary>
        public const float MaxLunge = 6f;
        /// <summary>Максимальное сжатие спрайта при уроне (12%).</summary>
        public const float HurtSquash = 0.12f;

        // ── Триггеры (вызываются из боевых систем) ──

        public static void OnAttack(Entity? entity)
        {
            if (entity != null) entity.AttackAnim = AttackDuration;
        }

        public static void OnHurt(Entity? entity)
        {
            if (entity != null) entity.HurtAnim = HurtDuration;
        }

        // ── Тик таймеров ──

        /// <summary>Продвинуть анимацию на dt секунд (отрицательный dt игнорируется).</summary>
        public static void Update(Entity? entity, float dt)
        {
            if (entity == null || dt <= 0f) return;
            entity.AnimTime += dt;
            entity.AttackAnim = Math.Max(0f, entity.AttackAnim - dt);
            entity.HurtAnim = Math.Max(0f, entity.HurtAnim - dt);
        }

        public static bool IsAttacking(Entity? entity) =>
            entity != null && entity.AttackAnim > 0f;

        public static bool IsHurt(Entity? entity) =>
            entity != null && entity.HurtAnim > 0f;

        // ── Чистая математика для рендера ──

        /// <summary>Прогресс выпада: 0 — начало, 1 — конец. Вне атаки — 1.</summary>
        public static float AttackProgress(Entity? entity)
        {
            if (entity == null || entity.AttackAnim <= 0f) return 1f;
            return 1f - Clamp01(entity.AttackAnim / AttackDuration);
        }

        /// <summary>Смещение выпада в тайловых координатах (в пикселях):
        /// sin(π·t) даёт плавный выпад вперёд и возврат назад.</summary>
        public static (float Dx, float Dy) LungeOffset(Entity? entity)
        {
            if (entity == null || entity.AttackAnim <= 0f) return (0f, 0f);
            float amount = (float)Math.Sin(Math.PI * AttackProgress(entity)) * MaxLunge;
            var (fx, fy) = entity.Facing;
            return (fx * amount, fy * amount);
        }

        /// <summary>Сила вспышки урона: 1 сразу после удара → 0 к концу HurtDuration.</summary>
        public static float HurtFlash(Entity? entity) =>
            entity == null || entity.HurtAnim <= 0f
                ? 0f
                : Clamp01(entity.HurtAnim / HurtDuration);

        /// <summary>Масштаб спрайта при уроне: 1.0 — норма, до 1.12 в пике.</summary>
        public static float HurtScale(Entity? entity) =>
            1f + HurtSquash * HurtFlash(entity);

        private static float Clamp01(float value) =>
            value <= 0f ? 0f : value >= 1f ? 1f : value;
    }
}
