using Greenkeeper.Gameplay;
using NUnit.Framework;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.6 polish: the fork poke cycle is continuous, reaches full depth at
    /// the strike phase, winds up and recoils above the ground, and the strike
    /// (poke sound) fires exactly once per cycle.
    /// </summary>
    public class ForkPokeAnimationTests
    {
        private const float Depth = 0.12f;
        private const float Lift = 0.08f;
        private const float Recoil = 0.04f;

        private static float Y(float phase)
        {
            ForkPokeAnimation.Evaluate(phase, Depth, Lift, Recoil, out float y, out _);
            return y;
        }

        [Test]
        public void Cycle_StartsAndEndsAtRest()
        {
            ForkPokeAnimation.Evaluate(0f, Depth, Lift, Recoil, out float y0, out float t0);
            ForkPokeAnimation.Evaluate(0.99999f, Depth, Lift, Recoil, out float y1, out float t1);
            Assert.That(y0, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(t0, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(y1, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(t1, Is.EqualTo(0f).Within(1e-2f));
        }

        [Test]
        public void Cycle_IsContinuous()
        {
            float previous = Y(0f);
            for (int i = 1; i <= 1000; i++)
            {
                float y = Y(i / 1000f);
                Assert.That(System.Math.Abs(y - previous), Is.LessThan(0.01f), $"Jump at phase {i / 1000f:F3}");
                previous = y;
            }
        }

        [Test]
        public void Strike_IsFullDepth_AndTravelIsLong()
        {
            Assert.That(Y(ForkPokeAnimation.StrikePhase), Is.EqualTo(-Depth).Within(1e-4f));
            float min = float.MaxValue, max = float.MinValue;
            bool recoiled = false;
            for (int i = 0; i <= 1000; i++)
            {
                float p = i / 1000f;
                float y = Y(p);
                min = System.Math.Min(min, y);
                max = System.Math.Max(max, y);
                if (p > ForkPokeAnimation.StrikePhase && y > Recoil * 0.9f)
                {
                    recoiled = true;
                }
            }
            Assert.That(max - min, Is.GreaterThanOrEqualTo(Depth + Lift - 1e-3f), "Visible up-down travel.");
            Assert.IsTrue(recoiled, "Pull-out must overshoot above the ground (recoil).");
        }

        [Test]
        public void Strike_FiresOncePerCycle()
        {
            const float period = 0.45f;
            const float dt = 1f / 60f;
            int strikes = 0;
            float t = 0f;
            for (int i = 0; i < 600; i++) // 10 s
            {
                float next = t + dt;
                if (ForkPokeAnimation.CrossedStrike(t, next, period))
                {
                    strikes++;
                }
                t = next;
            }
            Assert.That(strikes, Is.InRange(21, 23), "10 s / 0.45 s ≈ 22 strikes.");
            Assert.IsFalse(ForkPokeAnimation.CrossedStrike(0f, 0.1f, period), "No strike during the wind-up.");
            Assert.IsTrue(ForkPokeAnimation.CrossedStrike(0.1f, 0.2f, period), "First strike at 0.4 × period.");
        }
    }
}
