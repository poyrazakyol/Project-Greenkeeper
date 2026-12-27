using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// Inspection debug view (M.4): [I] live preview of the inspection on the
    /// current grid (no day end, nothing published) with the per-item
    /// breakdown and evaluation time; [O] cycles the league standard
    /// (Tier 1 ↔ Tier 2); [U] stamps a test damage disc at the pitch centre
    /// (visible in the F1 overlay's damage layer).
    /// M.5a: contract + schedule line, last match report and generation time;
    /// [M] plays a match on today's seed right now and refreshes the visual
    /// (calibration and screenshots — the real match runs in the day-end
    /// pipeline).
    /// </summary>
    public sealed class InspectionHud : MonoBehaviour
    {
        [SerializeField] private InspectionController _inspection;
        [SerializeField] private ToolController _toolController;
        [SerializeField] private PitchController _pitch;
        [SerializeField] private float _testDamageRadiusM = 4f;
        [SerializeField, Range(0, 100)] private int _testDamageValue = 60;

        [Header("M.5a match")]
        [SerializeField] private MatchController _match;
        [Tooltip("M.10b: cost of the player HUD's whole-pitch scan.")]
        [SerializeField] private ToolReadoutPublisher _readout;
        [SerializeField] private PitchRenderBridge _bridge;
        [SerializeField] private TimeSystem _timeSystem;

        private string _preview = "[I] önizleme  [O] lig  [U] test hasarı  [M] maç hasarı";

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || _inspection == null)
            {
                return;
            }
            if (keyboard.iKey.wasPressedThisFrame)
            {
                RunPreview();
            }
            if (keyboard.oKey.wasPressedThisFrame)
            {
                _inspection.CycleLeague();
                RunPreview();
            }
            if (keyboard.uKey.wasPressedThisFrame)
            {
                StampTestDamage();
                RunPreview();
            }
            if (keyboard.mKey.wasPressedThisFrame)
            {
                PlayDebugMatch();
                RunPreview();
            }
        }

        private void RunPreview()
        {
            if (_toolController == null || _toolController.Liner == null)
            {
                return;
            }
            InspectionScores s = _inspection.Evaluate(_toolController.Liner.Strokes);
            _preview =
                $"Toplam {s.Total:0.0} → {InspectionGradeText.ToLabel(s.Grade)}   ({_inspection.LastEvaluationMs:F1} ms)\n" +
                $"Boy {s.GrassHeight:0}: bant pay %{s.Height.Band01 * 100f:0}→{s.Height.BandCredit01 * 100f:0}  pencere pay %{s.Height.IdealShare01 * 100f:0}→{s.Height.IdealCredit01 * 100f:0}  ort {s.Height.MeanMm:0.0} mm  σ {s.Height.StdDevMm:0.0}\n" +
                $"Çizgi {s.Lines:0}: kapsama %{s.Line.Coverage * 100f:0}  sapma {s.Line.AvgDeviationCm:0.0} cm  tazelik {s.Line.MeanFreshPaint:0}\n" +
                $"Nem {s.Moisture:0}: pay %{s.MoistureInRange01 * 100f:0}→{s.MoistureCredit01 * 100f:0}   Hasar {s.Damage:0}: hasarlı %{s.DamagedRatio * 100f:0.0}";
        }

        private void PlayDebugMatch()
        {
            if (_match == null || _timeSystem == null || _pitch == null || _pitch.Grid == null)
            {
                return;
            }
            _match.PlayMatch(_timeSystem.CurrentDay);
            if (_bridge != null)
            {
                _bridge.SeedFromGrid(_pitch.Grid); // same bulk refresh as the day end
            }
        }

        private void StampTestDamage()
        {
            if (_pitch == null || _pitch.Grid == null)
            {
                return;
            }
            PitchGrid grid = _pitch.Grid;
            var cells = grid.Cells;
            float r2 = _testDamageRadiusM * _testDamageRadiusM;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Vector3 c = grid.CellToWorldCenter(x, y);
                    if (c.x * c.x + c.z * c.z > r2)
                    {
                        continue;
                    }
                    int i = grid.IndexOf(x, y);
                    CellState cell = cells[i];
                    cell.Damage = (byte)Mathf.Max(cell.Damage, _testDamageValue);
                    cells[i] = cell;
                }
            }
        }

        private string MatchLine()
        {
            if (_match == null)
            {
                return "Maç: denetleyici yok";
            }
            if (!_match.HasContract)
            {
                return "Sözleşme yok";
            }
            ContractInfo c = _match.Contract;
            int today = _timeSystem != null ? _timeSystem.CurrentDay : c.StartDay;
            int until = _match.DaysUntilNextMatch(today);
            string next = until == 0 ? "BUGÜN" : $"Gün {_match.NextMatchDay(today)} ({until} gün)";
            string line = $"Sözleşme: {c.ClubName} · K{c.Tier} · her {c.MatchIntervalDays} günde · sonraki maç {next}";
            if (_match.HasPlayedMatch)
            {
                MatchDamageReport m = _match.LastReport;
                line += $"\nSon maç Gün {m.Day}: {m.DivotCount} divot · kel %{m.BaldRatio * 100f:0.0} · " +
                        $"ort +{m.AddedDamageAvg:0.0} · ıslak ×{m.WetBoostAvg:0.00} · uzun ×{m.LongGrassBoostAvg:0.00} · " +
                        $"{_match.LastGenerationMs:F1} ms";
            }
            return line;
        }

        private void OnGUI()
        {
            if (DebugHudVisibility.Hidden)
            {
                return;
            }
            if (_inspection == null)
            {
                return;
            }
            LeagueStandardSO league = _inspection.ActiveLeague;
            string header = league != null
                ? $"Denetim: {league.leagueName} (Kademe {league.tier})   [I] önizle  [O] lig  [U] test hasarı  [M] maç" +
                  (_readout != null ? $"   HUD taraması {_readout.LastScanMs:F2} ms" : "")
                : "Denetim: lig standardı yok";
            if (_inspection.HasReport)
            {
                InspectionReport r = _inspection.LastReport;
                header += $"\nSon karne: Gün {r.Day} → {InspectionGradeText.ToLabel(r.Grade)} ({r.TotalScore:0.0})" +
                          (r.IsMatchDay ? " · maç öncesi" : "");
            }

            var box = new Rect(Screen.width - 568f, 40f, 560f, 176f);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, box.width - 16f, 40f), header);
            GUI.Label(new Rect(box.x + 8f, box.y + 46f, box.width - 16f, 84f), _preview);
            GUI.Label(new Rect(box.x + 8f, box.y + 132f, box.width - 16f, 42f), MatchLine());
        }
    }
}
