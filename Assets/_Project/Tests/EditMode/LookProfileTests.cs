using Greenkeeper.Core;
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

        /// <summary>M.10d: rain is grey and dim, hot is bright; the pitch stays readable at any hour.</summary>
        [Test]
        public void Weather_ChangesTheSky_ButNeverHidesThePitch()
        {
            LookProfileSO profile = Load();
            float Light(LookKey k) => (k.ambientSky.linear.grayscale + k.sunIntensity * 0.25f) * Mathf.Pow(2f, k.exposureEv);
            float Colour(Color c) => Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b);
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                LookKey clear = profile.Evaluate(t);
                LookKey same = profile.Weather(WeatherKind.Clear).Over(clear, profile.overcastGrey);
                Assert.That(same.skyTop, Is.EqualTo(clear.skyTop), "a clear day is the authored day");
                Assert.That(same.sunIntensity, Is.EqualTo(clear.sunIntensity));
                LookKey rain = profile.Weather(WeatherKind.Rain).Over(clear, profile.overcastGrey);
                LookKey hot = profile.Weather(WeatherKind.Hot).Over(clear, profile.overcastGrey);
                Assert.That(rain.skyBrightness, Is.LessThan(clear.skyBrightness * 0.8f), "rain sky at " + t);
                Assert.That(Colour(rain.skyTop), Is.LessThan(0.12f), "grey sky at " + t);
                Assert.That(rain.ambientSky.linear.grayscale, Is.GreaterThan(clear.ambientSky.linear.grayscale * 0.65f), "rain fill at " + t);
                Assert.That(Light(hot), Is.GreaterThan(Light(clear)), "hot light at " + t);
            }
        }

        [Test]
        public void Rain_FallsInTheWindowOfTheMoisture_AndTheTurfDriesAfter()
        {
            LookProfileSO profile = Load();
            var weather = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>(Greenkeeper.EditorTools.ProgressionAssetsBuilder.WeatherPath);
            WeatherSettings rain = weather.rain;
            Assert.That(LookProfileSO.RainAt(rain.rainStart01 + 0.03f, rain), Is.EqualTo(1f));
            Assert.That(LookProfileSO.RainAt(rain.rainEnd01 + 0.001f, rain), Is.EqualTo(0f));
            Assert.That(LookProfileSO.RainAt(0.3f, weather.clear), Is.EqualTo(0f));
            Assert.That(profile.FilmAt(rain.rainEnd01, rain), Is.EqualTo(1f).Within(0.01f));
            Assert.That(profile.FilmAt(rain.rainEnd01 + profile.dryingTime01, rain), Is.EqualTo(0f).Within(0.01f));
            Assert.That(profile.FilmAt(0.5f, weather.hot), Is.EqualTo(0f));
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
