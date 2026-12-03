// ── ANIMATION SYSTEM FOR CHARACTERS (Unity) ──
// Оптимизация: таймеры атаки, перемещения, спрайты

using System;
using Microsoft.Xna.Framework;

namespace Aethelgard.Entities
{
    /// <summary>Состояние анимации персонажа</summary>
    public enum AnimationState
    {
        Idle = 0,          // Ждёт ввода
        Move,              // Перемещается по карте
        Attack,            // Атакует (близко/дально)
        CastMagic,         // Кастует магию
        Dodge,             // Уклонение
        Stunned,           // Оглушение (при статус-эффекте)
    }
    
    /// <summary>Константы таймеров анимации персонажа (секунды)</summary>
    public static class AnimationTimers
    {
        public const float AttackDuration = 0.8f;     // Длительность атаки
        public const float CastMagicDuration = 2.0f;  // Длительность магии
        public const float MoveSpeed = 10.0f;         // Скорость перемещения
    }
    
    /// <summary>Таймер анимации персонажа</summary>
    public class CharacterAnimation
    {
        // ── Поля ──
        private Vector2 _direction = Vector2.zero;  // Фикс: объявлен как поле
        
        // Скорость перемещения (кадр/сек)
        public float MoveSpeed { get; set; } = AnimationTimers.MoveSpeed;
        
        /// <summary>Обновить анимацию (каждый кадр/секунду)</summary>
        public void Update(float deltaTime)
        {
            // Перемещение по вектору (кадр/сек * deltaTime)
            X += _direction.X * deltaTime * MoveSpeed;
            Y += _direction.Y * deltaTime * MoveSpeed;
        }
        
        /// <summary>Запустить анимацию удара (вектор направления)</summary>
        public void StartAttack(Vector2 direction, float duration = AnimationTimers.AttackDuration)
        {
            X -= direction.X * 2f;  // Немного отодвинуться при атаке
            Y += direction.Y * 2f;
        }
    }
}

        
        public void StartMagicCast(string ability, float duration = AnimationTimers.CastMagicDuration)
        {
            CurrentState = AnimationState.CastMagic;
            _castTimer = 0f;
            _moveTimer = 0f;
            // Запускаем анимацию каста магии (по способности)
            AttackAnim.SetAnimationState(ability, duration);
        }
        
        public void StartMove(Vector2 direction, float speed = AnimationTimers.MoveSpeed)
        {
            CurrentState = AnimationState.Move;
            _moveTimer = 0f;
            // Вектор направления (1,0) - вправо, (-1,0) - влево
            _direction = direction.normalized;
        }
        
        public void StartDodge(Vector2 direction, float duration = AnimationTimers.DodgeDuration)
        {
            CurrentState = AnimationState.Dodge;
            _dodgeTimer = 0f;
            // Вектор направления уклонения (от противника)
            _direction = direction.normalized;
        }
        
        public void StartStun(float duration = AnimationTimers.StunnedDuration)
        {
            CurrentState = AnimationState.Stunned;
            _stunnedTimer = 0f;
            // Оглушение - стоит на месте
        }
        
        /// <summary>Обновить анимацию (каждый кадр/секунду)</summary>
        public void Update(float deltaTime, float currentTime)
        {
            // Анимация атаки (таймер в секундах)
            _attackTimer += deltaTime;
            
            if (_attackTimer >= AnimationTimers.AttackDuration && CurrentState == AnimationState.Attack)
            {
                CurrentState = AnimationState.Idle;
                _attackTimer = 0f;
            }
            
            // Анимация магии (таймер в секундах)
            _castTimer += deltaTime;
            
            if (_castTimer >= AnimationTimers.CastMagicDuration && CurrentState == AnimationState.CastMagic)
            {
                CurrentState = AnimationState.Idle;
                _castTimer = 0f;
            }
            
            // Перемещение (вектор направления)
            if (CurrentState == AnimationState.Move && !_direction.Equals(Vector2.zero))
            {
                // Движение по вектору (кадр/сек * deltaTime)
                X += _direction.X * deltaTime * MoveSpeed;
                Y += _direction.Y * deltaTime * MoveSpeed;
                CurrentState = AnimationState.Idle;
            }
            
            // Уклонение (вектор направления)
            if (CurrentState == AnimationState.Dodge && !_direction.Equals(Vector2.zero))
            {
                // Уклонение от противника (противоположное направление)
                X += -_direction.X * deltaTime * 8f;
                Y += -_direction.Y * deltaTime * 8f;
                CurrentState = AnimationState.Idle;
            }
            
            // Оглушение (стоит на месте)
            if (CurrentState == AnimationState.Stunned)
            {
                _stunnedTimer += deltaTime;
                
                if (_stunnedTimer >= AnimationTimers.StunnedDuration)
                {
                    CurrentState = AnimationState.Idle;
                    _stunnedTimer = 0f;
                }
            }
        }
        
        public bool IsAttacking => CurrentState == AnimationState.Attack;
        public bool IsCastMagic => CurrentState == AnimationState.CastMagic;
        public bool IsMoving => CurrentState == AnimationState.Move;
    }
    
    /// <summary>Анимационные данные для персонажа</summary>
    public static class CharacterAnimation
    {
        private static readonly Dictionary<Entity, CharacterAnimation> _animations = new();
        
        // ── Создание анимации для сущности ──
        public static CharacterAnimation Create(Entity entity)
        {
            var anim = new CharacterAnimation();
            _animations[entity] = anim;
            return anim;
        }
        
        /// <summary>Запустить анимацию атаки (близко/дально)</summary>
        public static void Attack(Entity entity, AnimationDirection direction)
        {
            var anim = Create(entity);
            anim.StartAttack(direction, 0.8f);
        }
        
        // Запуск анимации атаки (магический снаряд)
        public static void Attack(Entity entity, string ability, float duration = AnimationTimers.CastMagicDuration)
        {
            var anim = Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        /// <summary>Запустить анимацию перемещения (вектор направления)</summary>
        public static void Move(Entity entity, Vector2 direction, float speed = AnimationTimers.MoveSpeed)
        {
            var anim = Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
        
        /// <summary>Запустить анимацию удара (близко)</summary>
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        /// <summary>Запустить анимацию удара (дально)</summary>
        public static void RangedAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "fireball", 1.5f); // Магический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
        
        /// <summary>Запустить анимацию удара (дально) с критиком</summary>
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
    }
    
    /// <summary>Анимация атаки (вектор направления)</summary>
    public class CharacterAttackAnim
    {
        public void SetAnimationState(AnimationDirection direction, float duration)
        {
            AttackAnim.SetAnimationState(direction, duration);
        }
        
        public void SetAnimationState(string ability, float duration)
        {
            AttackAnim.SetAnimationState(ability, duration);
        }
    }
    
    // ── Вспомогательные методы для персонажа ──
    public static class CharacterAttackAnim
    {
        // Запуск анимации атаки (магический снаряд)
        public static void Attack(Entity entity, string ability, float duration = AnimationTimers.CastMagicDuration)
        {
            var anim = Create(entity);
            anim.StartMagicCast(ability, duration);
        }
        
        // Запуск анимации атаки (критический снаряд)
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            Attack(entity, "crit_fireball", 1.5f); // Критический снаряд
        }
    }
    
    /// <summary>Анимация перемещения (вектор направления)</summary>
    public class CharacterMoveAnim
    {
        public void SetAnimationState(Vector2 direction, float speed = AnimationTimers.MoveSpeed)
        {
            MoveAnim.SetAnimationState(direction.normalized, speed);
        }
        
        // Запуск анимации перемещения (вектор направления)
        public static void Move(Entity entity, Vector2 direction, float speed = AnimationTimers.MoveSpeed)
        {
            var anim = Create(entity);
            anim.StartMove(direction.normalized, speed);
        }
    }
    
    /// <summary>Анимация удара (близко)</summary>
    public class CharacterMeleeAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            MeleeAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (близко)
        public static void MeleeAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartAttack(AnimationDirection.Forward, 0.8f);
        }
    }
    
    /// <summary>Анимация удара (дально)</summary>
    public class CharacterRangedAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            RangedAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально)
        public static void RangedAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
    
    /// <summary>Анимация удара (дально) с критиком</summary>
    public class CharacterCriticalAnim
    {
        public void SetAnimationState(Vector2 targetPos)
        {
            CriticAnim.SetAnimationState(targetPos);
        }
        
        // Запуск анимации удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            CharacterAnimation.Create(entity).StartMagicCast("crit_fireball", 1.5f);
        }
    }
}
