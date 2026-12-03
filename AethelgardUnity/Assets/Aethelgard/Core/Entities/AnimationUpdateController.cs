// ── ANIMATION UPDATE CONTROLLER (Unity) ──
// Обновление таймеров анимаций и отрисовка состояния

using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace Aethelgard.Entities
{
    /// <summary>Контроллер анимаций персонажа с обновлением таймеров</summary>
    public static class AnimationUpdateController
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
        
        // Запуск анимания магии
        public static void CastMagic(Entity entity, string ability, float duration = 2.0f)
        {
            var anim = Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        // Запуск анимация перемещения (вектор направления)
        public static void Move(Entity entity, Vector2 direction, float speed = 10.0f)
        {
            var anim = Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
        
        // Запуск анимация удара (близко)
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        // Запуск анимания удара (дально)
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
        
        /// <summary>Обновить анимации (каждый кадр/секунду)</summary>
        public static void Update(AnimationState state, float deltaTime)
        {
            // Обновление таймера анимации (в секундах)
            if (_activeAnimations[state == AnimationState.Attack])
            {
                // Завершение анимации атаки
                _attackTimer += deltaTime;
                
                if (_attackTimer >= AnimationTimers.AttackDuration && state == AnimationState.Attack)
                {
                    state = AnimationState.Idle;
                    _attackTimer = 0f;
                }
            }
            
            // Обновление таймера магии (в секундах)
            if (_activeAnimations[state == AnimationState.CastMagic])
            {
                // Завершение анимации магии
                _castTimer += deltaTime;
                
                if (_castTimer >= AnimationTimers.CastMagicDuration && state == AnimationState.CastMagic)
                {
                    state = AnimationState.Idle;
                    _castTimer = 0f;
                }
            }
            
            // Перемещение (вектор направления)
            if (state == AnimationState.Move && !_direction.Equals(Vector2.zero))
            {
                // Движение по вектору (кадр/сек * deltaTime)
                X += _direction.X * deltaTime * MoveSpeed;
                Y += _direction.Y * deltaTime * MoveSpeed;
                state = AnimationState.Idle;
            }
            
            // Уклонение (вектор направления)
            if (state == AnimationState.Dodge && !_direction.Equals(Vector2.zero))
            {
                // Уклонение от противника (противоположное направление)
                X += -_direction.X * deltaTime * 8f;
                Y += -_direction.Y * deltaTime * 8f;
                state = AnimationState.Idle;
            }
            
            // Оглушение (стоит на месте)
            if (state == AnimationState.Stunned)
            {
                _stunnedTimer += deltaTime;
                
                if (_stunnedTimer >= AnimationTimers.StunnedDuration)
                {
                    state = AnimationState.Idle;
                    _stunnedTimer = 0f;
                }
            }
        }
        
        public bool IsAttacking => state == AnimationState.Attack;
        public bool IsCastMagic => state == AnimationState.CastMagic;
        public bool IsMoving => state == AnimationState.Move;
    }
}
