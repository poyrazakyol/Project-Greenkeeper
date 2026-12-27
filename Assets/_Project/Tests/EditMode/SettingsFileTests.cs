using System.IO;
using System.Text.RegularExpressions;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10c settings data: the file (missing, damaged, half-damaged, moved
    /// from PlayerPrefs), clamping per field and the graphics presets.
    /// </summary>
    public class SettingsFileTests
    {
        private const string TestPrefix = "gk.test.settings.";
        private string _folder;
        private string _path;
        private SettingsLimits _limits;

        [SetUp]
        public void SetUp()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SettingsDefinitionSO>(StadiumSceneBuilder.SettingsDefinitionPath);
            Assert.IsNotNull(definition, "Settings_Default missing — run Greenkeeper/Build Stadium Scene.");
            _limits = definition.ToLimits();
            _folder = Path.Combine(Path.GetTempPath(), "gk-settings-tests-" + TestContext.CurrentContext.Test.ID);
            _path = Path.Combine(_folder, SettingsStore.FileName);
            Directory.CreateDirectory(_folder);
            SettingsStore.DeleteLegacy(TestPrefix);
        }

        [TearDown]
        public void TearDown()
        {
            SettingsStore.DeleteLegacy(TestPrefix);
            Directory.Delete(_folder, true);
        }

        private GameSettings Load() => SettingsStore.Load(_limits, _path, TestPrefix);

        [Test]
        public void FirstStart_IsTheApprovedLook_WithVSync()
        {
            GameSettings s = Load();
            Assert.That(File.Exists(_path), Is.False, "reading writes nothing");
            Assert.That(s.Preset, Is.EqualTo(GraphicsPreset.High));
            Assert.That(s.VSync, Is.True);
            Assert.That(s.UiScale, Is.EqualTo(1f));
            Assert.That(s.Brightness, Is.EqualTo(50f));

            // High must be exactly what the game showed before the menu existed.
            VisualOptions before = VisualOptions.Default;
            Assert.That(s.Graphics.Shadows, Is.EqualTo(before.Shadows));
            Assert.That(s.Graphics.GrassDensity, Is.EqualTo(before.GrassDensity));
            Assert.That(s.Graphics.AmbientOcclusion, Is.EqualTo(before.AmbientOcclusion));
            Assert.That(s.Graphics.Bloom, Is.EqualTo(before.Bloom));
            Assert.That(s.Graphics.Vignette, Is.EqualTo(before.Vignette));
            Assert.That(s.Graphics.Wind / 100f, Is.EqualTo(before.Wind));
            Assert.That(s.Graphics.WorkEffects / 100f, Is.EqualTo(before.WorkEffects));
            var pipeline = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>("Assets/_Project/Settings/PC_RPAsset.asset");
            var asset = new SerializedObject(pipeline);
            Assert.That(s.Graphics.AntiAliasing, Is.EqualTo(asset.FindProperty("m_MSAA").intValue));
            Assert.That(s.Graphics.RenderScale, Is.EqualTo(asset.FindProperty("m_RenderScale").floatValue));
        }

        [Test]
        public void SavedSettings_ComeBackExactly()
        {
            GameSettings s = Everything();
            Assert.That(SettingsStore.Save(s, _limits, _path), Is.EqualTo(s), "all values are inside the limits");
            Assert.That(Load(), Is.EqualTo(s));
        }

        [TestCase("")]
        [TestCase("{ \"version\": 1, \"settings\": { \"VSync\": fal")]
        [TestCase("\0\0\0\0\0\0")]
        [TestCase("not json at all")]
        public void DamagedFile_ReadsAsDefaults(string content)
        {
            File.WriteAllText(_path, content);
            if (content.Length > 0)
            {
                LogAssert.Expect(LogType.Warning, new Regex("defaults are used"));
            }
            Assert.That(Load(), Is.EqualTo(_limits.Defaults));
        }

        [Test]
        public void OneDamagedField_KeepsTheOthers()
        {
            GameSettings s = Everything();
            SettingsStore.Save(s, _limits, _path);
            string json = File.ReadAllText(_path);
            json = Regex.Replace(json, "\"WindowMode\": \\d+", "\"WindowMode\": 99");
            json = Regex.Replace(json, "\"FieldOfViewDeg\": [\\d.]+", "\"FieldOfViewDeg\": 500.0");
            json = Regex.Replace(json, "\"AntiAliasing\": \\d+", "\"AntiAliasing\": 3");
            File.WriteAllText(_path, json);

            GameSettings expected = s;
            expected.WindowMode = _limits.Defaults.WindowMode;
            expected.FieldOfViewDeg = _limits.FovMax;
            expected.Graphics.AntiAliasing = _limits.High.AntiAliasing;
            Assert.That(Load(), Is.EqualTo(expected));
        }

        [Test]
        public void MissingFields_ReadAsTheirDefaults()
        {
            File.WriteAllText(_path, "{ \"settings\": { \"MasterVolume\": 35.0, \"Preset\": 3, \"Graphics\": { \"Bloom\": false } } }");
            GameSettings expected = _limits.Defaults;
            expected.MasterVolume = 35f;
            expected.Preset = GraphicsPreset.Custom;
            expected.Graphics.Bloom = false;
            Assert.That(Load(), Is.EqualTo(expected));
        }

        [Test]
        public void PlayerPrefsFromM8b_MoveIntoTheFileOnce()
        {
            PlayerPrefs.SetFloat(TestPrefix + "fov", 72f);
            PlayerPrefs.SetFloat(TestPrefix + "sensitivity", 1.7f);
            PlayerPrefs.SetFloat(TestPrefix + "volume", 35f);
            GameSettings expected = _limits.Defaults;
            expected.FieldOfViewDeg = 72f;
            expected.MouseSensitivity = 1.7f;
            expected.MasterVolume = 35f;
            Assert.That(Load(), Is.EqualTo(expected));
            Assert.That(File.Exists(_path), Is.True);
            Assert.That(PlayerPrefs.HasKey(TestPrefix + "fov"), Is.False);
            Assert.That(Load(), Is.EqualTo(expected), "second read comes from the file");
        }

        [Test]
        public void Clamp_KeepsValuesInRange_AndRepairsNaN()
        {
            GameSettings s = _limits.Defaults;
            s.FieldOfViewDeg = 120f;
            s.MouseSensitivity = -1f;
            s.MasterVolume = 250f;
            s.UiScale = 9f;
            s.FrameLimit = 7;
            s.ResolutionWidth = 100;
            s.ResolutionHeight = 100;
            GameSettings c = _limits.Clamp(s);
            Assert.That(c.FieldOfViewDeg, Is.EqualTo(_limits.FovMax));
            Assert.That(c.MouseSensitivity, Is.EqualTo(_limits.SensitivityMin));
            Assert.That(c.MasterVolume, Is.EqualTo(_limits.VolumeMax));
            Assert.That(c.UiScale, Is.EqualTo(_limits.UiScaleMax));
            Assert.That(c.FrameLimit, Is.EqualTo(0));
            Assert.That(c.ResolutionWidth, Is.EqualTo(0), "unusable size = native");

            s.FieldOfViewDeg = float.NaN;
            s.MouseSensitivity = float.PositiveInfinity;
            s.MasterVolume = float.NaN;
            c = _limits.Clamp(s);
            Assert.That(c.FieldOfViewDeg, Is.EqualTo(_limits.FovDefault));
            Assert.That(c.MouseSensitivity, Is.EqualTo(_limits.SensitivityDefault));
            Assert.That(c.MasterVolume, Is.EqualTo(_limits.VolumeDefault));
        }

        [Test]
        public void ChangingOneGraphicsValue_MakesThePresetCustom_AndBack()
        {
            GameSettings s = _limits.WithPreset(_limits.Defaults, GraphicsPreset.Medium);
            Assert.That(s.Graphics, Is.EqualTo(_limits.Medium));
            GraphicsValues g = s.Graphics;
            g.Bloom = !g.Bloom;
            s = _limits.WithGraphics(s, g);
            Assert.That(s.Preset, Is.EqualTo(GraphicsPreset.Custom));
            g.Bloom = !g.Bloom;
            Assert.That(_limits.WithGraphics(s, g).Preset, Is.EqualTo(GraphicsPreset.Medium));
            Assert.That(_limits.WithPreset(s, GraphicsPreset.Custom).Graphics, Is.EqualTo(s.Graphics), "Custom keeps the values");
        }

        [Test]
        public void NamedPreset_AlwaysCarriesItsOwnValues()
        {
            GameSettings s = _limits.WithPreset(_limits.Defaults, GraphicsPreset.Low);
            s.Graphics.GrassDensity = 0.93f; // hand-edited file
            Assert.That(_limits.Clamp(s).Graphics, Is.EqualTo(_limits.Low));
        }

        [Test]
        public void Presets_GoDownFromHigh()
        {
            GraphicsValues[] p = { _limits.Low, _limits.Medium, _limits.High };
            for (int i = 1; i < p.Length; i++)
            {
                Assert.That(p[i - 1].GrassDensity, Is.LessThan(p[i].GrassDensity));
                Assert.That(p[i - 1].Shadows, Is.LessThan(p[i].Shadows));
                Assert.That(p[i - 1].AntiAliasing, Is.LessThanOrEqualTo(p[i].AntiAliasing));
                Assert.That(p[i - 1].RenderScale, Is.LessThanOrEqualTo(p[i].RenderScale));
            }
            Assert.That(_limits.Low.GrassDensity, Is.GreaterThan(0f), "low still has blades");
        }

        /// <summary>Every field away from its default, inside the limits.</summary>
        private GameSettings Everything() => new GameSettings
        {
            ResolutionWidth = 1280, ResolutionHeight = 720, WindowMode = WindowModeOption.Windowed, VSync = false, FrameLimit = 144,
            Brightness = 65f, UiScale = 1.25f, Preset = GraphicsPreset.Custom,
            Graphics = new GraphicsValues
            {
                GrassDensity = 0.3f, Shadows = ShadowQualityLevel.Off, AntiAliasing = 1, RenderScale = 0.7f,
                AmbientOcclusion = false, Bloom = false, Vignette = false, Wind = 20f, WorkEffects = 30f
            },
            MasterVolume = 80f, MusicVolume = 10f, EffectsVolume = 20f, AmbienceVolume = 30f, InterfaceVolume = 40f, MuteInBackground = true,
            FieldOfViewDeg = 72f, MouseSensitivity = 1.7f, InvertY = true, CameraShake = 25f, ShowKeyHints = false, PitchViewToggle = true
        };
    }
}
