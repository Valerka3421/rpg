// ── GAME ANIMATION CONTROLLER (Unity) ──
// Интеграция анимаций в GameplayController

using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace Aethelgard.Systems
{
    /// <summary>Контроллер анимаций с обновлением таймеров</summary>
    public static class GameAnimationController
    {
        // Таймер анимации (в секундах)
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
            
            // Удар (близко) с анимацией
            AttackOutcome result = CombatSystem.Attack(Player, entity);
        }
        
        /// <summary>Запустить анимацию удара (дально)</summary>
        public void RangedAttack(Entity entity, Vector2 targetPos)
        {
            _animationState = AnimationState.CastMagic;
            _animationTimer = 0f;
            
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - Player.X, targetPos.Y - Player.Y);
            
            // Удар (дально) с магией
            CombatSystem.RangedAttack(Player, entity);
        }
        
        /// <summary>Запустить анимания удара (дально) с критиком</summary>
        public void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            _animationState = AnimationState.CastMagic;
            _animationTimer = 0f;
            
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - Player.X, targetPos.Y - Player.Y);
            
            // Удар (дально) с критиком
            CombatSystem.CriticalAttack(Player, entity);
        }
        
        // ── Вспомогательные методы ──
        
        /// <summary>Запустить анимацию атаки (вектор направления)</summary>
        public void StartAttack(Vector2 targetPos)
        {
            // Вычисляем направление к цели
            Vector2 direction = new Vector2(targetPos.X - Player.X, targetPos.Y - Player.Y);
            
            // Удар (близко/дально) с анимацией
            CombatSystem.Attack(Player, entity);
        }
    }
    
    /// <summary>Состояния анимации персонажа</summary>
    public enum AnimationState
    {
        Idle,          // Ждёт ввода
        Move,          // Перемещается по карте
        Attack,        // Атакует (близко/дально)
        CastMagic,     // Кастует магию
        Dodge,         // Уклонение
        Stunned,       // Оглушение (при статус-эффекте)
    }
    
    /// <summary>Анимация для игрового контроллера</summary>
    public static class GameAnimationController
    {
        // Таймер анимации (в секундах)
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
    }
}
