using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    public sealed class LookProfileTests
    {
        private static LookProfileSO Load() =>
            AssetDatabase.LoadAssetAtPath<LookProfileSO>("Assets/_Project/Data/Look_Stadium.asset");

        [Test]
        public void StadiumDay_KeysAreSortedAndCoverTheDay()
        {
            LookKey[] keys = Load().keys;
            Assert.AreEqual(0f, keys[0].time01);
            Assert.AreEqual(1f, keys[keys.Length - 1].time01);
            for (int i = 1; i < keys.Length; i++)
            {
                Assert.Greater(keys[i].time01, keys[i - 1].time01, "key " + i);
            }
        }

        [Test]
        public void StadiumDay_HasNoVisibleJump()
        {
            LookProfileSO profile = Load();
            const float step = 1f / 480f; // one second of a day
            LookKey previous = profile.Evaluate(0f);
            for (float t = step; t <= 1f; t += step)
            {
                LookKey key = profile.Evaluate(t);
                Assert.Less(Mathf.Abs(key.sunIntensity - previous.sunIntensity), 0.1f, "sun at " + t);
                Assert.Less(Mathf.Abs(key.exposureEv - previous.exposureEv), 0.05f, "exposure at " + t);
                Assert.Less(Mathf.Abs(key.sunAzimuthDeg - previous.sunAzimuthDeg), 2f, "azimuth at " + t);
                previous = key;
            }
        }

        [Test]
        public void StadiumDay_DuskDarkensTheSkyButKeepsThePitchReadable()
        {
            LookProfileSO profile = Load();
            LookKey noon = profile.Evaluate(0.5f);
            LookKey end = profile.Evaluate(1f);
            Assert.Less(end.sunIntensity, noon.sunIntensity * 0.35f);
            Assert.Less(end.skyTop.linear.grayscale * end.skyBrightness, noon.skyTop.linear.grayscale * noon.skyBrightness * 0.5f);
            // Lines, stripes and tools live off the fill light after sunset.
            float Fill(LookKey key) => key.ambientSky.linear.grayscale * Mathf.Pow(2f, key.exposureEv);
            Assert.Greater(Fill(end), Fill(noon) * 0.8f);
            Assert.AreEqual(0f, noon.floodlights);
            Assert.AreEqual(1f, end.floodlights);
        }
    }
}
