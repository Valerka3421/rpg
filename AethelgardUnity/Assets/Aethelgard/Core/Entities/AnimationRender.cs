// ── ANIMATION RENDER SYSTEM (Unity) ──
// Отрисовка спрайтов анимаций персонажей

using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace Aethelgard.Entities
{
    /// <summary>Система отрисовки спрайтов анимаций персонажей</summary>
    public static class AnimationRenderSystem
    {
        // Хранение активных спрайтов (по GameObject)
        private static readonly Dictionary<int, SpriteRenderer[]> _activeSprites = new();
        
        /// <summary>Создать спрайт для персонажа</summary>
        public static void CreateSprite(Player player, SpriteRenderer spriteRenderer)
        {
            // Создание активного спрайта (для перемещения/атаки)
            if (!player.gameObject.TryGetComponent(out var activeSprites))
                _activeSprites.Add(player.gameObject.GetHashCode(), new SpriteRenderer[1]);
            
            _activeSprites[player.gameObject.GetHashCode()][0] = spriteRenderer;
        }
        
        /// <summary>Отрисовать спрайт анимации (перемещение/атака)</summary>
        public static void RenderSprite(Player player, float currentTime)
        {
            // Получение активного спрайта (из Unity Editor)
            var activeSprites = GetActiveSprites(player.gameObject);
            
            if (activeSprites != null && activeSprites.Length > 0)
            {
                for (int i = 0; i < activeSprites.Length; i++)
                {
                    // Обновление спрайта (по таймеру анимации)
                    var animData = GetAnimation(player, currentTime);
                    
                    if (animData.CurrentState == AnimationState.Move)
                    {
                        // Перемещение по вектору направления
                        X += _direction.X * deltaTime * MoveSpeed;
                        Y += _direction.Y * deltaTime * MoveSpeed;
                    }
                }
            }
        }
        
        /// <summary>Запустить анимацию перемещения (вектор направления)</summary>
        public static void RenderMove(Player player, Vector2 direction, float speed = 10.0f)
        {
            var animData = GetAnimation(player, currentTime);
            animData.StartMove(direction.normalized, speed);
        }
        
        /// <summary>Запустить анимацию атаки (близко/дально)</summary>
        public static void RenderAttack(Player player, AnimationDirection direction, float duration = 0.8f)
        {
            var animData = GetAnimation(player, currentTime);
            animData.StartAttack(direction, duration);
        }
        
        /// <summary>Запустить анимацию удара (близко)</summary>
        public static void RenderMeleeAttack(Player player, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - player.X, targetPos.Y - player.Y);
            var animData = GetAnimation(player, currentTime);
            animData.StartAttack(AnimationDirection.Forward, 0.8f);
        }
        
        /// <summary>Запустить анимацию удара (дально)</summary>
        public static void RenderRangedAttack(Player player, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - player.X, targetPos.Y - player.Y);
            var animData = GetAnimation(player, currentTime);
            animData.StartMagicCast("fireball", 1.5f);
        }
        
        /// <summary>Запустить анимания удара (дально) с критиком</summary>
        public static void RenderCriticalAttack(Player player, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - player.X, targetPos.Y - player.Y);
            var animData = GetAnimation(player, currentTime);
            animData.StartMagicCast("crit_fireball", 1.5f);
        }
        
        // ── Вспомогательные методы ──
        
        /// <summary>Получить активный спрайт (из Unity Editor)</summary>
        public static SpriteRenderer[] GetActiveSprites(GameObject gameObject)
        {
            if (_activeAnimations.TryGetValue(gameObject.GetHashCode(), out var activeAnimations))
            {
                return activeAnimations[0];
            }
            
            return null;
        }
        
        // Запуск анимации атаки (близко/дально)
        public static void StartAttack(Entity entity, AnimationDirection direction, float duration = 0.8f)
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
        
        // Запуск анимания удара (дально) с критиком
        public static void CriticalAttack(Entity entity, Vector2 targetPos)
        {
            Vector2 direction = new Vector2(targetPos.X - entity.X, targetPos.Y - entity.Y);
            var anim = Create(entity);
            anim.StartMagicCast("crit_fireball", 1.5f);
        }
    }
}
