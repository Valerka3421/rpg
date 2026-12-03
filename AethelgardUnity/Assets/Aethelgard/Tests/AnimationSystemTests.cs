using Aethelgard.Entities;
using Aethelgard.Systems;
using NUnit.Framework;

namespace Aethelgard.Tests
{
    /// <summary>
    /// Проверки чистой боевой анимации (AnimationSystem): выпад при атаке,
    /// вспышка и сжатие при уроне, затухание таймеров.
    /// </summary>
    public class AnimationSystemTests
    {
        private static Player MakePlayer()
        {
            var player = new Player("warrior");
            player.Facing = (1, 0);
            return player;
        }

        [Test]
        public void Attack_LungesForwardAndReturns()
        {
            var player = MakePlayer();
            AnimationSystem.OnAttack(player);

            // В самом начале выпада смещения нет (sin(0) = 0).
            Assert.AreEqual(0f, AnimationSystem.LungeOffset(player).Dx, 1e-4);

            // Середина: sin(π/2) = 1 → полный выпад по направлению взгляда.
            player.AttackAnim = AnimationSystem.AttackDuration / 2f;
            var mid = AnimationSystem.LungeOffset(player);
            Assert.AreEqual(AnimationSystem.MaxLunge, mid.Dx, 1e-3);
            Assert.AreEqual(0f, mid.Dy, 1e-3);

            // Таймер истёк — смещения нет.
            player.AttackAnim = 0f;
            Assert.AreEqual(0f, AnimationSystem.LungeOffset(player).Dx, 1e-4);
        }

        [Test]
        public void Attack_LungeFollowsFacing()
        {
            var player = MakePlayer();
            player.Facing = (0, -1);
            AnimationSystem.OnAttack(player);
            player.AttackAnim = AnimationSystem.AttackDuration / 2f;

            var offset = AnimationSystem.LungeOffset(player);
            Assert.AreEqual(0f, offset.Dx, 1e-3);
            Assert.AreEqual(-AnimationSystem.MaxLunge, offset.Dy, 1e-3);
        }

        [Test]
        public void Hurt_FlashAndSquashDecay()
        {
            var player = MakePlayer();
            AnimationSystem.OnHurt(player);

            Assert.AreEqual(1f, AnimationSystem.HurtFlash(player), 1e-4);
            Assert.AreEqual(1f + AnimationSystem.HurtSquash,
                AnimationSystem.HurtScale(player), 1e-4);

            // Половина длительности — половина вспышки.
            AnimationSystem.Update(player, AnimationSystem.HurtDuration / 2f);
            Assert.AreEqual(0.5f, AnimationSystem.HurtFlash(player), 1e-3);
            Assert.AreEqual(1f + AnimationSystem.HurtSquash / 2f,
                AnimationSystem.HurtScale(player), 1e-3);
        }

        [Test]
        public void Update_ClampsTimersAtZero()
        {
            var player = MakePlayer();
            AnimationSystem.OnAttack(player);
            AnimationSystem.Update(player, 10f);

            Assert.AreEqual(0f, player.AttackAnim, 1e-4);
            Assert.IsFalse(AnimationSystem.IsAttacking(player));
            Assert.AreEqual(1f, AnimationSystem.AttackProgress(player), 1e-4);
        }
    }
}
