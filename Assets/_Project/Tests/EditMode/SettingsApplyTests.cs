using System.Linq;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

namespace Greenkeeper.Tests
{
    /// <summary>M.10c: what the settings turn into — window sizes, look, sound groups, key names.</summary>
    public class SettingsApplyTests
    {
        private const string InputAssetPath = "Assets/_Project/Settings/Greenkeeper.inputactions";
        private static readonly ScreenSize Laptop = new ScreenSize(2560, 1440, 165);

        private static MonitorModes Monitor(int workHeight = 1380) => new MonitorModes("test", Laptop, DisplaySettings.Usable(new[]
        {
            new ScreenSize(1920, 1080, 60), new ScreenSize(640, 480, 60), new ScreenSize(1920, 1080, 165), new ScreenSize(1280, 720, 60),
            new ScreenSize(3840, 2160, 60), new ScreenSize(1920, 1080, 120), new ScreenSize(1080, 1920, 60), new ScreenSize(2560, 1440, 60)
        }, Laptop), new Vector2Int(2560, workHeight));

        [Test]
        public void SizeList_HasEachSizeOnce_AtItsBestRate()
        {
            Assert.That(Monitor().Sizes, Is.EqualTo(new[]
                { new ScreenSize(1280, 720, 60), new ScreenSize(1920, 1080, 165), new ScreenSize(2560, 1440, 165) }));
        }

        [Test]
        public void Resolve_TakesTheStoredSize_ElseTheMonitorsOwn()
        {
            var s = new GameSettings { WindowMode = WindowModeOption.Borderless, ResolutionWidth = 1920, ResolutionHeight = 1080 };
            Assert.That(DisplaySettings.Resolve(s, Monitor()).Width, Is.EqualTo(1920));
            s.ResolutionWidth = 3840; // chosen on the external 4K monitor
            s.ResolutionHeight = 2160;
            Assert.That(DisplaySettings.Resolve(s, Monitor()), Is.EqualTo(Laptop));
            s.ResolutionWidth = s.ResolutionHeight = 0;
            Assert.That(DisplaySettings.Resolve(s, Monitor()), Is.EqualTo(Laptop));
        }

        [Test]
        public void Window_LeavesRoomForItsFrame()
        {
            var s = new GameSettings { WindowMode = WindowModeOption.Windowed };
            Assert.That(DisplaySettings.Resolve(s, Monitor()).Width, Is.EqualTo(1920), "native would hide the title bar");
            Assert.That(DisplaySettings.Choices(WindowModeOption.Windowed, Monitor(700)).Single().Width, Is.EqualTo(1280), "never empty");
        }

        [Test]
        public void ThisMachinesMonitor_IsReadable()
        {
            MonitorModes m = DisplaySettings.CurrentMonitor();
            Assert.That(m.Native.Width, Is.GreaterThan(0));
            Assert.That(m.Sizes, Is.Not.Empty);
            Assert.That(m.Sizes.Select(x => (x.Width, x.Height)), Is.Unique);
        }

        [Test]
        public void DefaultSettings_GiveTheApprovedLook()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SettingsDefinitionSO>(StadiumSceneBuilder.SettingsDefinitionPath);
            Assert.That(VisualOptions.From(definition.ToLimits().Defaults, definition.brightnessRangeEv), Is.EqualTo(VisualOptions.Default));
        }

        [Test]
        public void Volume_IsALoudnessFactor()
        {
            Assert.That(AudioSettingsApplier.ToDecibels(100f), Is.EqualTo(0f));
            Assert.That(AudioSettingsApplier.ToDecibels(50f), Is.EqualTo(-6.02f).Within(0.01f));
            Assert.That(AudioSettingsApplier.ToDecibels(0f), Is.EqualTo(-80f));
        }

        [Test]
        public void Mixer_HasEveryGroup_WithItsVolumeExposed()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerBuilder.MixerPath);
            Assert.That(mixer, Is.Not.Null, "run Greenkeeper/Build Stadium Scene");
            Assert.That(mixer.FindMatchingGroups("").Select(g => g.name),
                Is.EquivalentTo(new[] { "Master", "Music", "Effects", "Ambience", "Interface" }));
            foreach (string parameter in new[] { AudioSettingsApplier.Master, AudioSettingsApplier.Music, AudioSettingsApplier.Effects,
                AudioSettingsApplier.Ambience, AudioSettingsApplier.Interface })
            {
                Assert.That(mixer.GetFloat(parameter, out float db), Is.True, parameter);
                Assert.That(db, Is.EqualTo(0f).Within(0.01f), parameter);
            }
        }

        [Test]
        public void PitchView_HoldsOrToggles()
        {
            // shown, toggle, blocked, toolChanged, pressedNow, held
            Assert.That(PitchViewController.Next(false, false, false, false, true, true), Is.True);
            Assert.That(PitchViewController.Next(true, false, false, false, false, false), Is.False, "hold: letting go closes");
            Assert.That(PitchViewController.Next(true, true, false, false, false, false), Is.True, "toggle: letting go keeps it");
            Assert.That(PitchViewController.Next(true, true, false, false, true, true), Is.False, "toggle: second press closes");
            Assert.That(PitchViewController.Next(true, true, true, false, false, false), Is.False, "a panel closes it");
            Assert.That(PitchViewController.Next(true, true, false, true, false, false), Is.False, "a new tool closes it");
            Assert.That(PitchViewController.Next(false, false, false, true, false, true), Is.False, "held on: needs a fresh press");
        }

        [Test]
        public void KeyNames_ComeFromTheBindings()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            Assert.That(KeyNames.Of(actions, "Move"), Is.EqualTo("W A S D"));
            Assert.That(KeyNames.Of(actions, "HeightAdjust"), Is.EqualTo("TEKER"));
            Assert.That(KeyNames.Of(actions, "UseTool"), Is.EqualTo("SOL TIK"));
            Assert.That(KeyNames.Of(actions, "Tablet"), Is.EqualTo("TAB"));
            Assert.That(KeyNames.Of(actions, "TimeScale"), Is.EqualTo("T"));
            foreach (InputAction action in actions.FindActionMap("Player"))
            {
                Assert.That(KeyNames.Of(action), Is.Not.Empty, action.name);
            }
        }

        [Test]
        public void HintsWithoutKeys_KeepTheInformation()
        {
            Assert.That(DayIndicatorText.Speed(4f, "T"), Is.EqualTo("T · HIZ 4×"));
            Assert.That(DayIndicatorText.Speed(4f, ""), Is.EqualTo("HIZ 4×"));
            Assert.That(ToolReadoutText.Tab(HeldTool.Hose, "3"), Is.EqualTo("HORTUM · 3"));
            Assert.That(ToolReadoutText.Tab(HeldTool.Hose, ""), Is.EqualTo("HORTUM"));
        }
    }
}
