using System.Diagnostics;
using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// Save/load debug view (M.8a): last save (reason, main-thread capture
    /// ms, background write ms, file size + section sizes), last load
    /// (decode / apply / GPU restore ms, main or backup, version), slot path.
    /// [F8] save now · [F9] save, then reload the scene from the slot
    /// (Continue) · [F10] CRC32 of the pitch RTs (Pattern, Paint, grass R and
    /// G/B/A) for a before/after comparison — the same numbers are logged.
    /// [R] back to the spawn point (M.8.5a; the y &lt; −5 safety net itself is
    /// gameplay and stays in builds). Hidden with the other debug views by [F6].
    /// </summary>
    public sealed class SaveHud : MonoBehaviour
    {
        [SerializeField] private SaveController _save;
        [SerializeField] private PitchRenderBridge _bridge;
        [SerializeField] private PlayerSafetyNet _safetyNet;

        private string _crcLine = "[F10] RT CRC: —";

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || _save == null)
            {
                return;
            }
            if (keyboard.f8Key.wasPressedThisFrame)
            {
                _save.SaveNow(SaveReason.Debug);
            }
            if (keyboard.f9Key.wasPressedThisFrame)
            {
                _save.DebugSaveAndReload();
            }
            if (keyboard.rKey.wasPressedThisFrame && _safetyNet != null)
            {
                _safetyNet.Respawn();
            }
            if (keyboard.f10Key.wasPressedThisFrame)
            {
                _crcLine = ComputeRtCrcs();
                UnityEngine.Debug.Log("[SaveHud] " + _crcLine);
            }
        }

        /// <summary>CRC32 per RT layer (readback; debug only, never game logic).</summary>
        public string ComputeRtCrcs()
        {
            if (_bridge == null || _bridge.PatternRt == null)
            {
                return "RT CRC: bridge not ready";
            }
            var watch = Stopwatch.StartNew();
            PitchGpuSnapshot s = PitchGpuSnapshotIO.Capture(_bridge.PatternRt, _bridge.PaintRt, _bridge.GrassStateRt, true);
            GpuLayerData grass = s.Get(GpuLayer.GrassHeight);
            byte[] grassR = new byte[grass.Width * grass.Height * 2];
            byte[] grassGba = new byte[grass.Width * grass.Height * 6];
            for (int i = 0, n = grass.Width * grass.Height; i < n; i++)
            {
                grassR[i * 2] = grass.Raw[i * 8];
                grassR[i * 2 + 1] = grass.Raw[i * 8 + 1];
                System.Buffer.BlockCopy(grass.Raw, i * 8 + 2, grassGba, i * 6, 6);
            }
            watch.Stop();
            return $"RT CRC pattern {Crc32.Compute(s.Get(GpuLayer.Pattern).Raw):X8} · " +
                   $"paint {Crc32.Compute(s.Get(GpuLayer.Paint).Raw):X8} · grassR {Crc32.Compute(grassR):X8} · " +
                   $"grassGBA {Crc32.Compute(grassGba):X8} ({watch.Elapsed.TotalMilliseconds:F0} ms)";
        }

        private void OnGUI()
        {
            if (DebugHudVisibility.Hidden || _save == null)
            {
                return;
            }
            string saveLine;
            if (_save.IsWriting)
            {
                saveLine = "Kayıt: yazılıyor…";
            }
            else if (_save.HasOutcome)
            {
                SaveOutcome o = _save.LastOutcome;
                saveLine = o.Success
                    ? $"Son kayıt ({o.Reason}, Gün {o.Day}): {o.FileBytes / 1024f:F0} KB — grid {o.GridBytes / 1024f:F0} · gpu {o.GpuBytes / 1024f:F0} · " +
                      $"çizgi {o.StrokeBytes / 1024f:F1} KB · durum {o.StateBytes} B{(o.IncludedGrassDetail ? " · +çim detayı" : "")}"
                    : $"Son kayıt ({o.Reason}) BAŞARISIZ: {o.Error}";
            }
            else
            {
                saveLine = "Son kayıt: yok";
            }
            string timeLine = _save.HasOutcome && _save.LastOutcome.Success
                ? $"  ana iş parçacığı {_save.LastOutcome.CaptureMs:F1} ms · arka plan {_save.LastOutcome.WriteMs:F1} ms"
                : "";

            SaveGame loaded = _save.LoadedGame;
            string loadLine = loaded != null
                ? $"Yükleme: Gün {loaded.State.day}, v{loaded.SourceVersion}{(loaded.FromBackup ? $", YEDEKTEN (ana: {loaded.MainError})" : "")} — " +
                  $"çözme {loaded.DecodeMs:F1} · uygulama {_save.LastApplyMs:F1} · GPU {(_bridge != null ? _bridge.LastRestoreMs : 0):F1} ms"
                : "Yükleme: yeni oyun";

            var box = new Rect(Screen.width - 568f, Screen.height - 132f, 560f, 124f);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 8f, box.y + 4f, box.width - 16f, 20f),
                "Kayıt  [F8] kaydet  [F9] kaydet + yeniden yükle  [F10] RT CRC  ·  [R] spawn noktasına dön");
            GUI.Label(new Rect(box.x + 8f, box.y + 24f, box.width - 16f, 20f), saveLine + timeLine);
            GUI.Label(new Rect(box.x + 8f, box.y + 44f, box.width - 16f, 20f), loadLine);
            GUI.Label(new Rect(box.x + 8f, box.y + 64f, box.width - 16f, 20f), _crcLine);
            GUI.Label(new Rect(box.x + 8f, box.y + 84f, box.width - 16f, 36f), _save.SlotPath);
        }
    }
}
