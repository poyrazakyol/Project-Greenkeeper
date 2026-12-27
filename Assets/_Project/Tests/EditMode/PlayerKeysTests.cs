using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10b: player keys and debug keys are separate. Player keys live in the
    /// input asset, debug keys only in the debug assembly, which a release
    /// build neither compiles nor carries in its scenes.
    /// </summary>
    public class PlayerKeysTests
    {
        private const string InputAssetPath = "Assets/_Project/Settings/Greenkeeper.inputactions";
        private const string ScriptsDir = "Assets/_Project/Scripts";

        private static List<string> KeyboardPaths(string mapName)
        {
            string json = File.ReadAllText(InputAssetPath);
            int start = json.IndexOf($"\"name\": \"{mapName}\"", System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), mapName);
            int next = mapName == "Player" ? json.IndexOf("\"name\": \"UI\"", start, System.StringComparison.Ordinal) : json.Length;
            return Regex.Matches(json.Substring(start, next - start), "<Keyboard>/([A-Za-z0-9]+)")
                .Cast<Match>().Select(m => m.Groups[1].Value.ToLowerInvariant()).ToList();
        }

        [Test]
        public void PlayerMap_HasNoDuplicateKeys_AndHoldKeysExist()
        {
            List<string> keys = KeyboardPaths("Player");
            Assert.That(keys, Is.Unique);
            Assert.That(keys, Is.SupersetOf(new[] { "k", "r", "t", "tab", "e", "q" }));
        }

        [Test]
        public void UiMap_NavigatesWithArrows_AndBothEnterKeysSubmit()
        {
            Assert.That(KeyboardPaths("UI"), Is.SupersetOf(new[]
                { "uparrow", "downarrow", "leftarrow", "rightarrow", "enter", "numpadenter", "escape" }));
        }

        [Test]
        public void DebugKeys_DoNotOverlapPlayerKeys()
        {
            var debugKeys = new HashSet<string>();
            foreach (string file in Directory.GetFiles(ScriptsDir + "/Debug", "*.cs"))
            {
                foreach (Match m in Regex.Matches(File.ReadAllText(file), "keyboard\\.([a-z0-9]+)Key\\b", RegexOptions.IgnoreCase))
                {
                    debugKeys.Add(m.Groups[1].Value.ToLowerInvariant());
                }
            }
            Assert.That(debugKeys, Is.Not.Empty);
            CollectionAssert.IsEmpty(debugKeys.Intersect(KeyboardPaths("Player")));
        }

        [Test]
        public void DebugAssembly_IsLeftOutOfReleaseBuilds()
        {
            string asmdef = File.ReadAllText(ScriptsDir + "/Debug/Greenkeeper.Debug.asmdef");
            StringAssert.Contains("\"UNITY_EDITOR || DEVELOPMENT_BUILD\"", asmdef);
        }

        [Test]
        public void ReleaseBuild_StripsEveryDebugObjectFromTheStadium()
        {
            // A preview scene keeps the open scene and its unsaved changes untouched.
            Scene scene = EditorSceneManager.OpenPreviewScene(StadiumSceneBuilder.StadiumScenePath);
            try
            {
                int before = scene.rootCount;
                int removed = DebugObjectStripper.Strip(scene);
                Assert.That(removed, Is.GreaterThanOrEqualTo(10));
                Assert.That(scene.rootCount, Is.EqualTo(before - removed));
                Assert.That(scene.GetRootGameObjects().Where(g => g.name.StartsWith("Debug_")), Is.Empty);
                Assert.That(scene.GetRootGameObjects().Select(g => g.name), Has.Member("UI_Hud"));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(false, "K · GÜNÜ BİTİR (BASILI TUT)")]
        [TestCase(true, "K · DENETİM VE MAÇ (BASILI TUT)")]
        public void EndDayHint_SaysWhatTheKeyDoesToday(bool matchDay, string expected)
        {
            Assert.That(Greenkeeper.UI.DayIndicatorText.EndDayHint(matchDay, "K"), Is.EqualTo(expected));
        }

        [Test]
        public void HoldTimer_NeedsAFreshPress_FiresOnce_AndResets()
        {
            var hold = new HoldTimer();
            Assert.That(hold.Tick(false, true, false, 5f, 1f), Is.False, "held from before: not armed");
            Assert.That(hold.Tick(true, true, false, 0.5f, 1f), Is.False);
            Assert.That(hold.Progress01, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(hold.Tick(false, false, false, 0.1f, 1f), Is.False, "released early");
            Assert.That(hold.Progress01, Is.EqualTo(0f));

            hold.Tick(true, true, false, 0.6f, 1f);
            Assert.That(hold.Tick(false, true, false, 0.6f, 1f), Is.True);
            Assert.That(hold.Tick(false, true, false, 5f, 1f), Is.False, "still down: no second fire");

            hold.Tick(true, true, false, 0.6f, 1f);
            hold.Tick(false, true, true, 0.1f, 1f);
            Assert.That(hold.Progress01, Is.EqualTo(0f), "a panel resets the hold");
            Assert.That(hold.Tick(false, true, false, 5f, 1f), Is.False);
        }
    }
}
