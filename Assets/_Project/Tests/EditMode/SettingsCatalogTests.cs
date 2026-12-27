using System.Collections.Generic;
using System.Linq;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Tests
{
    /// <summary>M.10c: every line of the settings screen works, explains itself and is reset by its tab.</summary>
    public class SettingsCatalogTests
    {
        private List<SettingsTab> _tabs;
        private SettingsContext _context;
        private InputActionAsset _actions;

        [SetUp]
        public void SetUp()
        {
            _actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Settings/Greenkeeper.inputactions");
            _tabs = SettingsCatalog.Build(_actions);
            var native = new ScreenSize(2560, 1440, 165);
            _context = new SettingsContext(AssetDatabase.LoadAssetAtPath<SettingsDefinitionSO>(StadiumSceneBuilder.SettingsDefinitionPath))
            {
                Monitor = new MonitorModes("test", native, DisplaySettings.Usable(new[]
                    { new ScreenSize(1280, 720, 60), new ScreenSize(1920, 1080, 165) }, native), new Vector2Int(2560, 1400))
            };
        }

        private IEnumerable<SettingRow> Rows => _tabs.SelectMany(t => t.Rows);

        private SettingRow Row(string id) => Rows.Single(r => r.Id == id);

        [Test]
        public void Tabs_AreTheFiveAgreedOnes()
        {
            Assert.That(_tabs.Select(t => t.Label), Is.EqualTo(new[] { "GÖRÜNTÜ", "GRAFİK", "SES", "OYNANIŞ", "KONTROLLER" }));
            Assert.That(Rows.Select(r => r.Id), Is.Unique);
        }

        [Test]
        public void EveryRow_HasANameAndAnExplanation()
        {
            foreach (SettingRow row in Rows)
            {
                Assert.That(row.Label, Is.Not.Empty.And.EqualTo(TrText.Upper(row.Label)), row.Id);
                Assert.That(row.Description, Does.EndWith("."), row.Id);
                Assert.That(row.Description.Length, Is.LessThanOrEqualTo(170), row.Id + " must fit the text area");
            }
        }

        [Test]
        public void EveryStep_IsStoredAndReadBack()
        {
            GameSettings start = _context.Limits.Defaults;
            start.VSync = false;
            foreach (SettingRow row in Rows)
            {
                int count = row.Count(_context, start);
                Assert.That(count, Is.GreaterThan(0), row.Id);
                for (int i = 0; i < count; i++)
                {
                    GameSettings changed = _context.Limits.Clamp(row.With(_context, start, i));
                    Assert.That(row.Index(_context, changed), Is.EqualTo(i), $"{row.Id} step {i}");
                    Assert.That(row.Text(_context, changed, i), Is.Not.Empty, $"{row.Id} step {i}");
                }
            }
        }

        [Test]
        public void Reset_PutsOnlyItsOwnTabBack_AndTogetherEverything()
        {
            GameSettings all = _context.Limits.Defaults;
            foreach (SettingRow row in Rows)
            {
                // Any step but the current one.
                int step = row.Index(_context, all) == 0 ? row.Count(_context, all) - 1 : 0;
                all = _context.Limits.Clamp(row.With(_context, all, step));
            }
            GameSettings back = all;
            foreach (SettingsTab tab in _tabs.Where(t => t.Reset != null))
            {
                GameSettings one = tab.Reset(_context, all);
                foreach (SettingsTab other in _tabs.Where(t => t != tab && t.Reset != null))
                {
                    foreach (SettingRow row in other.Rows)
                    {
                        Assert.That(row.Index(_context, one), Is.EqualTo(row.Index(_context, all)), $"{tab.Id} touched {row.Id}");
                    }
                }
                back = tab.Reset(_context, back);
            }
            Assert.That(back, Is.EqualTo(_context.Limits.Defaults));
        }

        [Test]
        public void OnlyWindowChanges_AskForConfirmation()
        {
            Assert.That(Rows.Where(r => r.NeedsConfirmation).Select(r => r.Id), Is.EquivalentTo(new[] { "resolution", "window-mode" }));
        }

        [Test]
        public void NativeSize_IsStoredAsTheMonitorsOwn()
        {
            SettingRow row = Row("resolution");
            GameSettings s = row.With(_context, _context.Limits.Defaults, 2);
            Assert.That((s.ResolutionWidth, s.ResolutionHeight), Is.EqualTo((0, 0)));
            Assert.That(row.Text(_context, s, row.Index(_context, s)), Is.EqualTo("2560 × 1440"));
        }

        [Test]
        public void OwnMix_ComesBackAfterTryingAPreset()
        {
            GameSettings s = Row("bloom").With(_context, _context.Limits.Defaults, 0);
            Assert.That(s.Preset, Is.EqualTo(GraphicsPreset.Custom));
            GraphicsValues own = s.Graphics;
            s = Row("preset").With(_context, s, (int)GraphicsPreset.Low);
            Assert.That(s.Graphics, Is.EqualTo(_context.Limits.Low));
            s = Row("preset").With(_context, s, (int)GraphicsPreset.Custom);
            Assert.That(s.Graphics, Is.EqualTo(own));
        }

        [Test]
        public void ControlsList_NamesEveryPlayerAction()
        {
            Assert.That(SettingsCatalog.PlayerActions.Select(a => a.Action),
                Is.EquivalentTo(_actions.FindActionMap("Player").actions.Select(a => a.name)));
            Assert.That(Row("key-Respawn").Text(_context, default, 0), Is.EqualTo("R"));
            Assert.That(Row("key-Move").Text(_context, default, 0), Is.EqualTo("W A S D"));
        }

        [Test]
        public void PageKeys_ReachTheTopPanel()
        {
            var stack = new PanelStack();
            int page = 0;
            stack.Push(new PanelEntry("settings") { Page = d => page += d }, 1);
            stack.Handle(PanelKey.PageDown, 2);
            stack.Handle(PanelKey.PageDown, 3);
            stack.Handle(PanelKey.PageUp, 4);
            Assert.That(page, Is.EqualTo(1));
        }
    }
}
