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
    /// (Tier 1 ↔ Tier 2); [U] stamps a test damage disc at the pitch centre —
    /// nothing writes Damage before M.5, so the damage item is otherwise
    /// untestable in play (visible in the F1 overlay's damage layer).
    /// </summary>
    public sealed class InspectionHud : MonoBehaviour
    {
        [SerializeField] private InspectionController _inspection;
        [SerializeField] private ToolController _toolController;
        [SerializeField] private PitchController _pitch;
        [SerializeField] private float _testDamageRadiusM = 4f;
        [SerializeField, Range(0, 100)] private int _testDamageValue = 60;

        private string _preview = "[I] önizleme  [O] lig  [U] test hasarı";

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
                $"Boy {s.GrassHeight:0}: bant %{s.Height.Band01 * 100f:0}  tekdüzelik %{s.Height.Uniformity01 * 100f:0}  ort {s.Height.MeanMm:0.0} mm  σ {s.Height.StdDevMm:0.0}\n" +
                $"Çizgi {s.Lines:0}: kapsama %{s.Line.Coverage * 100f:0}  sapma {s.Line.AvgDeviationCm:0.0} cm  tazelik {s.Line.MeanFreshPaint:0}\n" +
                $"Nem {s.Moisture:0}: aralıkta %{s.MoistureInRange01 * 100f:0}   Hasar {s.Damage:0}: hasarlı %{s.DamagedRatio * 100f:0.0}";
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

        private void OnGUI()
        {
            if (_inspection == null)
            {
                return;
            }
            LeagueStandardSO league = _inspection.ActiveLeague;
            string header = league != null
                ? $"Denetim: {league.leagueName} (Kademe {league.tier})   [I] önizle  [O] lig  [U] test hasarı"
                : "Denetim: lig standardı yok";
            if (_inspection.HasReport)
            {
                InspectionReport r = _inspection.LastReport;
                header += $"\nSon karne: Gün {r.Day} → {InspectionGradeText.ToLabel(r.Grade)} ({r.TotalScore:0.0})";
            }

            var box = new Rect(Screen.width - 568f, 40f, 560f, 132f);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, box.width - 16f, 40f), header);
            GUI.Label(new Rect(box.x + 8f, box.y + 46f, box.width - 16f, 84f), _preview);
        }
    }
}
