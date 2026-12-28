using System.IO;
using System.Linq;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8b: settings limits (file and presets: SettingsFileTests), the pause-menu open rule, the
    /// menu UXML contracts (element names the screens bind, the About text)
    /// and the Boot → MainMenu → Stadium build order.
    /// </summary>
    public class MenuAndSettingsTests
    {
        private static SettingsLimits Limits()
        {
            var def = AssetDatabase.LoadAssetAtPath<SettingsDefinitionSO>(StadiumSceneBuilder.SettingsDefinitionPath);
            Assert.IsNotNull(def, "Settings_Default missing — run Greenkeeper/Build Stadium Scene.");
            return def.ToLimits();
        }

        // ---------------- settings ----------------

        [Test]
        public void SettingsAsset_HasTheAgreedRangesAndDefaults()
        {
            SettingsLimits l = Limits();
            Assert.That(l.FovMin, Is.EqualTo(50f));
            Assert.That(l.FovMax, Is.EqualTo(80f));
            Assert.That(l.FovDefault, Is.EqualTo(60f));
            Assert.That(l.FovDefault, Is.EqualTo(StadiumSceneBuilder.FirstPersonFieldOfView),
                "Default FOV must match the lens the scene builder sets.");
            Assert.That(l.SensitivityDefault, Is.EqualTo(1f));
            Assert.That(l.SensitivityMin, Is.GreaterThan(0f));
            Assert.That(l.SensitivityMax, Is.GreaterThan(l.SensitivityDefault));
            Assert.That(l.VolumeMin, Is.EqualTo(0f));
            Assert.That(l.VolumeMax, Is.EqualTo(100f));
            Assert.That(l.VolumeDefault, Is.EqualTo(100f));
        }

        [Test]
        public void SettingsLabels_UseTurkishFormatting()
        {
            Assert.That(SettingsCatalog.FormatFov(60f), Is.EqualTo("60°"));
            Assert.That(SettingsCatalog.FormatSensitivity(1.5f), Is.EqualTo("1,5×"));
            Assert.That(SettingsCatalog.FormatVolume(80f), Is.EqualTo("80"));
        }

        // ---------------- pause rule ----------------

        [Test]
        public void PauseMenu_OpensOnlyOverRunningTime_WithoutOtherModal()
        {
            Assert.That(PauseMenuRules.CanOpen(false, false, false, false), Is.True);
            Assert.That(PauseMenuRules.CanOpen(true, false, false, false), Is.False, "already open");
            Assert.That(PauseMenuRules.CanOpen(false, true, false, false), Is.False, "report card / shop / contract open");
            Assert.That(PauseMenuRules.CanOpen(false, false, true, false), Is.False, "time paused (morning summary)");
            Assert.That(PauseMenuRules.CanOpen(false, false, false, true), Is.False, "save in flight");
        }

        // ---------------- UXML contracts ----------------

        private static VisualElement Clone(string path)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.CloneTree();
        }

        private static void AssertHas<T>(VisualElement root, params string[] names) where T : VisualElement
        {
            foreach (string name in names)
            {
                Assert.IsNotNull(root.Q<T>(name), $"{typeof(T).Name} '{name}' missing");
            }
        }

        [Test]
        public void Hud_HasDayIndicator_DuskBanner_AndCutLine()
        {
            // M.8.5a names kept. M.9-UI (hud.png layout): the day block and the
            // money block are separate corners (top left / bottom right), both
            // directly under hud-root; the cut box carries the basket readout.
            VisualElement root = Clone(StadiumSceneBuilder.HudUxmlPath);
            AssertHas<Label>(root, "day-line", "dusk-banner", "cut-line", "balance", "contract",
                "match-line", "day-phase", "club-mark", "basket-text", "tool-tab", "tool-note");
            AssertHas<VisualElement>(root, "day-box", "day-bar", "day-bar-fill", "cut-box", "hud-box", "basket-fill", "tool-panel", "respawn");
            Assert.That(root.Query<Label>().ToList().FindAll(l => l.text.Contains("İDEAL") || l.text.Contains("HEDEF")).Count,
                Is.EqualTo(1), "the target is written once (the other hit is the view legend)");
            AssertHas<Label>(Clone(StadiumSceneBuilder.PauseMenuUxmlPath), "respawn-hint");
            VisualElement hudRoot = root.Q<VisualElement>("hud-root");
            VisualElement dayBox = root.Q<VisualElement>("day-box");
            VisualElement moneyBox = root.Q<VisualElement>("hud-box");
            Assert.That(dayBox.parent, Is.SameAs(hudRoot), "day box directly under hud-root");
            Assert.That(moneyBox.parent, Is.SameAs(hudRoot), "money box directly under hud-root");
            Assert.That(dayBox.ClassListContains("hud-day-box"), Is.True, "day box: top-left corner class");
            Assert.That(moneyBox.ClassListContains("hud-money-box"), Is.True, "money box: bottom-right corner class");
        }

        [Test]
        public void M85a_ChannelsExist()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Greenkeeper.Core.Events.DayStatusEventChannelSO>(StadiumSceneBuilder.DayStatusChannelPath),
                "OnDayStatus channel missing — run the scene builder.");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Greenkeeper.Core.Events.MowerCutEventChannelSO>(StadiumSceneBuilder.MowerCutChannelPath),
                "OnMowerCutChanged channel missing — run the scene builder.");
        }

        [Test]
        public void SeasonCard_HasItsElements()
        {
            // M.8.5b: title + club/league, large season grade with its score, match list, two exits.
            VisualElement root = Clone(StadiumSceneBuilder.SeasonCompleteUxmlPath);
            AssertHas<Label>(root, "title", "subtitle", "season-grade", "season-score", "season-stats",
                "season-income", "partial-note", "hint", "message");
            AssertHas<VisualElement>(root, "season-root", "matches", "hero");
            AssertHas<Button>(root, "continue", "main-menu");
            Assert.That(root.Q<Label>("title").text, Is.EqualTo(SeasonCardText.Title));
        }

        [Test]
        public void M85b_ChannelsExist()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Greenkeeper.Core.Events.SeasonCompletedEventChannelSO>(StadiumSceneBuilder.SeasonCompletedChannelPath),
                "OnSeasonCompleted channel missing — run the scene builder.");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Greenkeeper.Core.Events.BoolEventChannelSO>(StadiumSceneBuilder.SeasonScreenClosedChannelPath),
                "OnSeasonScreenClosed channel missing — run the scene builder.");
        }

        [Test]
        public void MainMenu_HasItsButtons_SettingsDialog_AndAbout()
        {
            VisualElement root = Clone(StadiumSceneBuilder.MainMenuUxmlPath);
            AssertHas<Button>(root, "continue", "new-game", "settings", "about", "quit", "about-back");
            AssertHas<Label>(root, "game-title", "continue-detail", "slot-message");
            AssertHas<VisualElement>(root, "about-root", "settings-panel", "confirm-dialog");
            AssertHas<Button>(root, "confirm-primary", "confirm-secondary", "confirm-cancel");

            string about = string.Join("\n", root.Q<VisualElement>("about-root").Query<Label>().ToList().Select(l => l.text));
            StringAssert.Contains("Poyraz Akyol", about);
            Assert.That(root.Q<Label>("about-school").text, Is.EqualTo("Hacettepe Üniversitesi"));
            StringAssert.Contains("Unity 6", about);
            StringAssert.Contains("Tripo", about);
            StringAssert.Contains("Claude Code", about);
            StringAssert.Contains("Freesound (CC0)", about);
            StringAssert.Contains("f3bbbo", about);
            StringAssert.Contains("\"Digging in wet course sand (1)\"", about);
            StringAssert.Contains("Greenkeeper", about);
        }

        [Test]
        public void PauseMenu_HasItsButtons_AndSharedPanels()
        {
            VisualElement root = Clone(StadiumSceneBuilder.PauseMenuUxmlPath);
            AssertHas<VisualElement>(root, "pause-root", "pause-main", "settings-panel", "confirm-dialog");
            AssertHas<Button>(root, "resume", "settings", "save-menu", "quit", "settings-back", "settings-defaults");
            AssertHas<Label>(root, "pause-message");
            Assert.That(root.Q<Button>("save-menu").text, Is.EqualTo("Kaydet ve Ana Menü"));
        }

        /// <summary>
        /// M.10d bug: a click on the scroll bar gave it the focus and the key
        /// router asked the list every frame to scroll to its own bar.
        /// </summary>
        [TestCase(StadiumSceneBuilder.ShopUxmlPath, "offers")]
        [TestCase(StadiumSceneBuilder.SettingsPanelUxmlPath, "settings-list")]
        [TestCase(StadiumSceneBuilder.SeasonCompleteUxmlPath, "matches-scroll")]
        public void Lists_ScrollBarNeverTakesTheFocus(string uxml, string listName)
        {
            VisualElement root = Clone(uxml);
            var entry = new PanelEntry("test") { Root = root };
            PanelKeyRouter.PrepareLists(entry);
            var list = root.Q<ScrollView>(listName);
            var row = new Button();
            list.Add(row);
            int parts = 0;
            list.verticalScroller.Query<VisualElement>().ForEach(part =>
            {
                parts++;
                Assert.That(part.focusable, Is.False, part.name);
                Assert.That(PanelKeyRouter.ListOf(part), Is.Null, part.name);
            });
            Assert.That(parts, Is.GreaterThan(3), "bar, slider, tracker, handle");
            Assert.That(PanelKeyRouter.ListOf(row), Is.SameAs(list));
            Button outside = root.Query<Button>().Where(b => !list.Contains(b)).First();
            Assert.That(PanelKeyRouter.ListOf(outside), Is.Null, "a button outside the list");
            Assert.That(list.mouseWheelScrollSize, Is.GreaterThan(30f));
            Assert.That(entry.Page, Is.Not.Null, "PgUp / PgDn scroll it");
        }

        [Test]
        public void SettingsPanel_HasListExplanationAndConfirmation()
        {
            VisualElement root = Clone(StadiumSceneBuilder.SettingsPanelUxmlPath);
            AssertHas<ScrollView>(root, "settings-list");
            AssertHas<Label>(root, "settings-tab-title", "settings-info-title", "settings-info-text", "settings-cost-word");
            AssertHas<VisualElement>(root, "settings-tabs", "settings-cost", "settings-confirm");
            AssertHas<Button>(root, "settings-defaults", "settings-back", "confirm-primary", "confirm-cancel");
        }

        // ---------------- scenes ----------------

        [Test]
        public void BuildSettings_AreBoot_MainMenu_Stadium()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Assert.That(scenes, Is.EqualTo(StadiumSceneBuilder.BuildScenePaths));
            foreach (string path in scenes)
            {
                Assert.That(File.Exists(path), Is.True, path);
            }
            Assert.That(Path.GetFileNameWithoutExtension(StadiumSceneBuilder.MainMenuScenePath), Is.EqualTo(GameSession.MainMenuScene));
            Assert.That(Path.GetFileNameWithoutExtension(StadiumSceneBuilder.StadiumScenePath), Is.EqualTo(GameSession.StadiumScene));
        }

        [Test]
        public void GameSession_CarriesTheLastSaveOutcome()
        {
            var outcome = new SaveOutcome { Success = true, Reason = SaveReason.Debug, Day = 7, FileBytes = 1234 };
            GameSession.RecordOutcome(outcome);
            Assert.That(GameSession.HasLastOutcome, Is.True);
            Assert.That(GameSession.LastOutcome.Day, Is.EqualTo(7));
            Assert.That(GameSession.LastOutcome.FileBytes, Is.EqualTo(1234));
        }
    }
}
