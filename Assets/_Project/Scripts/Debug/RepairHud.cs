using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// Divot fork debug view (M.6, HoseHud pattern): while the fork is
    /// equipped, shows the aimed cell's damage / health / height straight from
    /// the CPU grid, the cells finished today and the visual sync cost, plus a
    /// small crosshair. F1's damage layer shows the field spatially. A
    /// player-facing tool HUD arrives at M.9 (same as mower and hose).
    /// </summary>
    public sealed class RepairHud : MonoBehaviour
    {
        [SerializeField] private ToolController _toolController;
        [SerializeField] private PitchRenderBridge _bridge;
        [SerializeField] private RepairProgressTracker _tracker;

        private void OnGUI()
        {
            if (DebugHudVisibility.Hidden)
            {
                return;
            }
            if (_toolController == null || !_toolController.RepairActive || _toolController.Repair == null)
            {
                return;
            }
            RepairTool fork = _toolController.Repair;

            // Crosshair: the aim ray is the camera centre.
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            GUI.Label(new Rect(center.x - 6f, center.y - 11f, 20f, 22f), "+");

            var box = new Rect((Screen.width - 560f) * 0.5f, Screen.height - 86f, 560f, 78f);
            GUI.Box(box, GUIContent.none);
            string aim = !fork.HasAim
                ? $"nişan yok (yere bak, ≤{fork.RepairDefinition.maxRangeM:0.#} m)"
                : fork.AimCellValid
                    ? $"nişan: hasar {fork.AimCellDamage} · sağlık {fork.AimCellHealth} · boy {fork.AimCellHeightMm:0} mm"
                    : "nişan saha dışında";
            GUI.Label(new Rect(box.x + 8f, box.y + 6f, box.width - 16f, 20f),
                $"Onarım  {(fork.IsRepairing ? "[onarılıyor]" : "[sol tık basılı tut]")}");
            GUI.Label(new Rect(box.x + 8f, box.y + 28f, box.width - 16f, 20f), aim);
            string syncMs = _bridge != null ? $"   sync {_bridge.LastDamageSyncMs:0.00} ms" : "";
            GUI.Label(new Rect(box.x + 8f, box.y + 50f, box.width - 16f, 20f),
                $"Tamamlanan hücre {fork.CellsCompleted}{syncMs}{ScanText()}");
        }

        private string ScanText()
        {
            if (_tracker == null)
            {
                return "";
            }
            var p = _tracker.Last;
            return $"   kel {p.BaldCells} hücre / {p.BaldSpots} nokta · tarama {_tracker.LastScanMs:F2} ms";
        }
    }
}
