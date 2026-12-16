using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Procedural placeholder audio buffers (F0.7): deterministic, in range,
    /// and loop-seam continuous (the loops play for minutes while mowing —
    /// a clicking seam would ruin the ASMR goal).
    /// </summary>
    public class ProceduralAudioClipsTests
    {
        private const int SampleRate = ProceduralAudioClips.SampleRate;

        private static void AssertValidBuffer(float[] samples)
        {
            Assert.That(samples.Length, Is.GreaterThan(0));
            foreach (float sample in samples)
            {
                Assert.That(float.IsNaN(sample), Is.False, "Buffer contains NaN.");
                Assert.That(sample, Is.InRange(-1f, 1f));
            }
        }

        private static void AssertSeamContinuity(float[] samples, float maxStep)
        {
            // On wrap the last sample is followed by the first: the step must
            // be no larger than typical adjacent-sample steps in the buffer.
            float seamStep = Mathf.Abs(samples[0] - samples[samples.Length - 1]);
            Assert.That(seamStep, Is.LessThanOrEqualTo(maxStep),
                $"Loop seam steps by {seamStep:F4} — audible click.");
        }

        [Test]
        public void EngineLoop_IsDeterministic_InRange_AndSeamless()
        {
            float[] a = ProceduralAudioClips.GenerateEngineLoopSamples(55f, 2f);
            float[] b = ProceduralAudioClips.GenerateEngineLoopSamples(55f, 2f);

            AssertValidBuffer(a);
            Assert.That(a, Is.EqualTo(b), "Generation must be deterministic.");
            // 55 Hz fundamental at 44.1 kHz: adjacent-sample step is tiny.
            AssertSeamContinuity(a, 0.05f);
        }

        [Test]
        public void SwishLoop_IsDeterministic_InRange_AndSeamless()
        {
            float[] a = ProceduralAudioClips.GenerateSwishLoopSamples(1.5f);
            float[] b = ProceduralAudioClips.GenerateSwishLoopSamples(1.5f);

            AssertValidBuffer(a);
            Assert.That(a, Is.EqualTo(b));
            // Band-limited noise: adjacent steps stay moderate; the seam must too.
            AssertSeamContinuity(a, 0.35f);
        }

        [Test]
        public void Beep_HasEnvelope_NoClickAtStartOrEnd()
        {
            float[] samples = ProceduralAudioClips.GenerateBeepSamples(880f, 0.35f);
            AssertValidBuffer(samples);
            Assert.That(Mathf.Abs(samples[0]), Is.LessThan(0.01f), "Attack must start at silence.");
            Assert.That(Mathf.Abs(samples[samples.Length - 1]), Is.LessThan(0.02f), "Decay must end near silence.");
        }

        [Test]
        public void Sting_IsInRange_AndEndsNearSilence()
        {
            float[] samples = ProceduralAudioClips.GenerateStingSamples();
            AssertValidBuffer(samples);
            Assert.That(Mathf.Abs(samples[samples.Length - 1]), Is.LessThan(0.02f));
        }

        private static float Peak(float[] samples)
        {
            float peak = 0f;
            foreach (float s in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            return peak;
        }

        /// <summary>Rough dominant frequency: sign changes per second / 2.</summary>
        private static float ZeroCrossingHz(float[] samples)
        {
            int crossings = 0;
            for (int i = 1; i < samples.Length; i++)
            {
                if ((samples[i - 1] < 0f) != (samples[i] < 0f))
                {
                    crossings++;
                }
            }
            return crossings * 0.5f / (samples.Length / (float)SampleRate);
        }

        /// <summary>Energy share below ~300 Hz (one-pole low-pass) — the "door knock" body.</summary>
        private static float LowBandEnergyShare(float[] samples)
        {
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 300f / SampleRate);
            float lp = 0f, low = 0f, total = 0f;
            foreach (float s in samples)
            {
                lp += alpha * (s - lp);
                low += lp * lp;
                total += s * s;
            }
            return total > 0f ? low / total : 0f;
        }

        [Test]
        public void SoilRustle_IsDeterministic_HissyShortAndEndsSilent()
        {
            float[] a = ProceduralAudioClips.GenerateSoilCrunchSamples();
            float[] b = ProceduralAudioClips.GenerateSoilCrunchSamples();
            float[] other = ProceduralAudioClips.GenerateSoilCrunchSamples(seed: 7u);

            AssertValidBuffer(a);
            Assert.That(a, Is.EqualTo(b), "Generation must be deterministic.");
            Assert.That(a, Is.Not.EqualTo(other), "A different seed gives a different rustle.");
            Assert.That(a.Length, Is.EqualTo(Mathf.RoundToInt(0.12f * SampleRate)));
            Assert.That(Mathf.Abs(a[0]), Is.LessThan(0.01f), "Attack must start at silence.");
            Assert.That(Mathf.Abs(a[a.Length - 1]), Is.LessThan(0.01f), "Must end at silence (no click).");
            Assert.That(Peak(a), Is.InRange(0.05f, 0.5f), "Audible but soft.");

            float zcr = ZeroCrossingHz(a);
            Assert.That(zcr, Is.InRange(1000f, 6000f), $"Rustle must be a ~1–4 kHz hiss (noise zcr runs above the band centre; got {zcr:F0} Hz).");
            float low = LowBandEnergyShare(a);
            Assert.That(low, Is.LessThan(0.05f), $"No low-frequency body (share {low:P1}).");
        }

        [Test]
        public void RepairChime_IsBrighterThanTheDoneTick_AndEndsSilent()
        {
            float[] chime = ProceduralAudioClips.GenerateChimeSamples();
            float[] tick = ProceduralAudioClips.GenerateBeepSamples(330f, 0.18f);

            AssertValidBuffer(chime);
            Assert.That(chime, Is.EqualTo(ProceduralAudioClips.GenerateChimeSamples()));
            Assert.That(chime.Length / (float)SampleRate, Is.InRange(0.3f, 0.8f), "Short completion sound.");
            Assert.That(Mathf.Abs(chime[chime.Length - 1]), Is.LessThan(0.01f), "Must end at silence.");
            Assert.That(Peak(chime), Is.GreaterThan(0.1f));
            Assert.That(ZeroCrossingHz(chime), Is.GreaterThan(ZeroCrossingHz(tick) * 2f),
                "The completion chime must sound clearly brighter than the per-spot tick.");
        }
    }
}
