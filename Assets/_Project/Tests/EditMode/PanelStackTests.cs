using System.Collections.Generic;
using System.IO;
using System.Linq;
using Greenkeeper.EditorTools;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace Greenkeeper.Tests
{
    /// <summary>M.10b menu keys: one press, one action, on the top panel only.</summary>
    public class PanelStackTests
    {
        private readonly List<string> _log = new List<string>();
        private PanelStack _stack;

        [SetUp]
        public void SetUp()
        {
            _log.Clear();
            _stack = new PanelStack();
        }

        private PanelEntry Panel(string name)
        {
            PanelEntry entry = null;
            entry = new PanelEntry(name)
            {
                Primary = () => _log.Add(name + ":enter"),
                Cancel = () =>
                {
                    _log.Add(name + ":esc");
                    _stack.Remove(entry);
                },
            };
            return entry;
        }

        [Test]
        public void NoPanel_LeavesTheKeyToTheGame()
        {
            foreach (PanelKey key in System.Enum.GetValues(typeof(PanelKey)))
            {
                Assert.That(_stack.Handle(key, 1), Is.False, key.ToString());
            }
        }

        [Test]
        public void Escape_ClosesOnlyTheTopPanel()
        {
            _stack.Push(Panel("pause"), 1);
            _stack.Push(Panel("settings"), 2);
            Assert.That(_stack.Handle(PanelKey.Escape, 3), Is.True);
            Assert.That(_log, Is.EqualTo(new[] { "settings:esc" }));
            Assert.That(_stack.Top.Name, Is.EqualTo("pause"));
            _stack.Handle(PanelKey.Escape, 4);
            Assert.That(_stack.Count, Is.EqualTo(0));
            Assert.That(_stack.Handle(PanelKey.Escape, 5), Is.False, "now the pause menu may open");
        }

        [Test]
        public void PressThatOpenedAPanel_DoesNotActOnIt()
        {
            _stack.Push(Panel("shop"), 7);
            Assert.That(_stack.Handle(PanelKey.Escape, 7), Is.True, "consumed, so the pause menu stays shut");
            Assert.That(_stack.Handle(PanelKey.Enter, 7), Is.True);
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void PanelWithoutCancel_StaysOpen_AndSwallowsEscape()
        {
            _stack.Push(new PanelEntry("contract") { Primary = () => _log.Add("sign") }, 1);
            Assert.That(_stack.Handle(PanelKey.Escape, 2), Is.True);
            Assert.That(_stack.Handle(PanelKey.Shop, 3), Is.True, "no shop over the offer");
            Assert.That(_stack.Top.Name, Is.EqualTo("contract"));
            Assert.That(_log, Is.Empty);
            _stack.Handle(PanelKey.Enter, 4);
            Assert.That(_log, Is.EqualTo(new[] { "sign" }));
        }

        [TestCase(true, PanelKey.Escape, false)]
        [TestCase(true, PanelKey.Enter, false)]
        [TestCase(false, PanelKey.Enter, false)]
        [TestCase(false, PanelKey.Escape, true)] // shop: Esc closes at once
        public void EntranceRunning_FirstPressFinishesIt_SecondActs(bool escapeFinishes, PanelKey key, bool actsAtOnce)
        {
            bool animating = true;
            PanelEntry entry = Panel("card");
            entry.EscapeFinishesAnimation = escapeFinishes;
            entry.IsAnimating = () => animating;
            entry.FinishAnimation = () =>
            {
                animating = false;
                _log.Add("finish");
            };
            _stack.Push(entry, 1);
            _stack.Handle(key, 2);
            string act = key == PanelKey.Enter ? "card:enter" : "card:esc";
            Assert.That(_log, Is.EqualTo(new[] { actsAtOnce ? act : "finish" }));
            if (!actsAtOnce)
            {
                _stack.Handle(key, 3);
                Assert.That(_log.Last(), Is.EqualTo(act));
            }
        }

        [Test]
        public void KeyboardIsReadOnlyByTheRouterAndTheDebugAssembly()
        {
            foreach (string file in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (path.Contains("/Debug/") || path.Contains("/Editor/") || path.EndsWith("/PanelKeyRouter.cs"))
                {
                    continue;
                }
                StringAssert.DoesNotContain("Keyboard.current", File.ReadAllText(file), path);
            }
        }

        [Test]
        public void EveryPanelNamesItsClosingKey()
        {
            void Shows(string uxml, string element, string key)
            {
                VisualElement root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxml).CloneTree();
                var text = root.Q<TextElement>(element);
                Assert.IsNotNull(text, $"{uxml}: {element}");
                StringAssert.Contains(key, text.text, uxml);
            }
            Shows(StadiumSceneBuilder.ShopUxmlPath, "close-keys", "ESC / B");
            Shows(StadiumSceneBuilder.ReportCardUxmlPath, "close-keys", "ESC");
            Shows(StadiumSceneBuilder.SeasonCompleteUxmlPath, "close-keys", "ESC");
            Shows(StadiumSceneBuilder.ContractPanelUxmlPath, "close-hint", "Enter");
            Shows(StadiumSceneBuilder.ConfirmDialogUxmlPath, "confirm-cancel", "ESC");
            Shows(StadiumSceneBuilder.SettingsPanelUxmlPath, "settings-back", "ESC");
            Shows(StadiumSceneBuilder.MainMenuUxmlPath, "about-back", "ESC");
            Shows(StadiumSceneBuilder.MorningSummaryUxmlPath, "summary-footer", "Esc");
        }
    }
}
