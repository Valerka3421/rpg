// ── ANIMATION GAME CONTROLLER (Unity) ──
// Интеграция анимаций в GameplayController

using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace Aethelgard.Systems
{
    /// <summary>Контроллер анимаций игрока с обновлением таймеров</summary>
    public static class AnimationGameController
    {
        // ── Таймеры и состояния анимации ──
        private float _animationTimer = 0f;
        private AnimationState _animationState = AnimationState.Idle;
        
        /// <summary>Обновить анимацию (таймеры)</summary>
        public void UpdateAnimation(float deltaTime, float currentTime)
        {
            // Анимация атаки (таймер в секундах)
            if (_animationTimer >= 0.8f && _animationState == AnimationState.Attack)
            {
                _animationState = AnimationState.Idle;
                _animationTimer = 0f;
            }
            
            // Анимация магии (таймер в секундах)
            if (_animationTimer >= 1.5f && _animationState == AnimationState.CastMagic)
            {
                _animationState = AnimationState.Idle;
                _animationTimer = 0f;
            }
        }
        
        /// <summary>Запустить анимацию перемещения (вектор направления)</summary>
        public void StartMove(Player player, Vector2 direction, float speed = 10.0f)
        {
            _animationState = AnimationState.Move;
            _animationTimer = 0f;
            
            // Движение по вектору (кадр/сек * deltaTime)
            Player.X += direction.X * deltaTime * speed;
            Player.Y += direction.Y * deltaTime * speed;
        }
        
        /// <summary>Запустить анимацию удара (близко)</summary>
        public void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            _animationState = AnimationState.Attack;
            _animationTimer = 0f;
            
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - Player.X, targetPos.Y - Player.Y);
            
            // Удар (близко)
            CombatSystem.MeleeAttack(Player, targetPos);
        }
        
        /// <summary>Запустить анимацию удара (дально)</summary>
        public void RangedAttack(Entity entity, Vector2 targetPos)
        {
            _animationState = AnimationState.CastMagic;
            _animationTimer = 0f;
            
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - Player.X, targetPos.Y - Player.Y);
            
            // Удар (дально) с магией
            CombatSystem.RangedAttack(Player, targetPos);
        }
        
        /// <summary>Запустить анимания удара (дально) с критиком</summary>
        public void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            _animationState = AnimationState.CastMagic;
            _animationTimer = 0f;
            
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - Player.X, targetPos.Y - Player.Y);
            
            // Удар (дально) с критиком
            CombatSystem.CriticalAttack(Player, targetPos);
        }
    }
    
    /// <summary>Анимация для игрового контроллера</summary>
    public static class AnimationGameController
    {
        // Хранение активных анимаций (по GameObject)
        private static readonly Dictionary<int, List<CharacterAnimation>> _activeAnimations = new();
        
        // Запуск анимации атаки (близко/дально)
        public static void Attack(Entity entity, AnimationDirection direction, float duration = 0.8f)
        {
            var anim = CharacterAnimation.Create(entity);
            anim.StartAttack(direction, duration);
        }
        
        // Запуск анимания магии
        public static void CastMagic(Entity entity, string ability, float duration = 2.0f)
        {
            var anim = CharacterAnimation.Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        // Запуск анимация перемещения (вектор направления)
        public static void Move(Entity entity, Vector2 direction, float speed = 10.0f)
        {
            var anim = CharacterAnimation.Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
        
        // Запуск анимация удара (близко)
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = CharacterAnimation.Create(entity);
            anim.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        // Запуск анимания удара (дально)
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
