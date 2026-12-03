// ── ANIMATION CONTROLLER FOR CHARACTERS (Unity) ──
// Обновление таймеров анимаций и отрисовка состояния

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Aethelgard.Entities
{
    /// <summary>Контроллер анимаций персонажа (отслеживает состояние/таймеры)</summary>
    public static class AnimationController
    {
        // Хранение активных анимаций (по GameObject)
        private static readonly Dictionary<int, List<CharacterAnimation>> _activeAnimations = new();
        
        /// <summary>Создать анимацию для персонажа</summary>
        public static void Create(Player player)
        {
            var anim = CharacterAnimation.Create(player);
            Animations.Add(player, anim);
        }
        
        // Запуск анимации атаки (близко/дально)
        public static void Attack(Entity entity, AnimationDirection direction, float duration = 0.8f)
        {
            var anim = Create(entity);
            anim.StartAttack(direction, duration);
        }
        
        // Запуск анимации магии
        public static void CastMagic(Entity entity, string ability, float duration = 2.0f)
        {
            var anim = Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        // Запуск анимации перемещения (вектор направления)
        public static void Move(Entity entity, Vector2 direction, float speed = 10.0f)
        {
            var anim = Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
        
        // Запуск анимации удара (близко)
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        // Запуск анимации удара (дально)
        public static void RangedAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartMagicCast("fireball", 1.5f);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Контроллер анимаций персонажа</summary>
    public static class AnimationSystem
    {
        // Активные таймеры (по сущности)
        private static readonly Dictionary<Entity, CharacterAnimation> _timers = new();
        
        // Хранение активных анимаций
        private static Dictionary<int, List<CharacterAnimation>> _activeAnimations;
        
        // Запуск анимации для персонажа
        public static void Create(Player player)
        {
            var anim = AnimationSystem.Create(player);
            Animations.Add(player, anim);
        }
        
        // Запуск анимации атаки (близко/дально)
        public static void Attack(Entity entity, AnimationDirection direction, float duration = 0.8f)
        {
            var anim = Create(entity);
            anim.StartAttack(direction, duration);
        }
        
        // Запуск анимации магии
        public static void CastMagic(Entity entity, string ability, float duration = 2.0f)
        {
            var anim = Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        // Запуск анимации перемещения (вектор направления)
        public static void Move(Entity entity, Vector2 direction, float speed = 10.0f)
        {
            var anim = Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
        
        // Запуск анимации удара (близко)
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        // Запуск анимации удара (дально)
        public static void RangedAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartMagicCast("fireball", 1.5f);
        }
        
        // Запуск анимания удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Система анимации для персонажа</summary>
    public static class AnimationController
    {
        // Хранение активных анимаций (по GameObject)
        private static readonly Dictionary<int, List<CharacterAnimation>> _activeAnimations = new();
        
        // Запуск анимации атаки для персонажа
        public static void Attack(Entity entity, AnimationDirection direction, float duration = 0.8f)
        {
            var anim = CharacterAnimation.Create(entity);
            anim.StartAttack(direction, duration);
        }
        
        // Запуск анимации магии
        public static void CastMagic(Entity entity, string ability, float duration = 2.0f)
        {
            var anim = CharacterAnimation.Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        // Запуск анимации перемещения (вектор направления)
        public static void Move(Entity entity, Vector2 direction, float speed = 10.0f)
        {
            var anim = CharacterAnimation.Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
        
        // Запуск анимации удара (близко)
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = CharacterAnimation.Create(entity);
            anim.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        // Запуск анимации удара (дально)
        public static void RangedAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = CharacterAnimation.Create(entity);
            anim.StartMagicCast("fireball", 1.5f);
        }
        
        // Запуск анимания удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = CharacterAnimation.Create(entity);
            anim.StartMagicCast("crit_fireball", 1.5f);
        }
    }
}
