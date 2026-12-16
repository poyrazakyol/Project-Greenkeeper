using UnityEngine;

namespace Greenkeeper.Core
{
    /// <summary>
    /// Ranges and defaults of the player settings (M.8b; data in an SO, rule
    /// 4). FOV 50–80, default 60 = the first-person lens the scene builder
    /// sets (IDEAS.md M.9 item moved into M.8b).
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Settings Definition", fileName = "Settings_New")]
    public sealed class SettingsDefinitionSO : ScriptableObject
    {
        [Header("Field of view (degrees, vertical)")]
        public float fovMin = 50f;
        public float fovMax = 80f;
        public float fovDefault = 60f;

        [Header("Mouse sensitivity (multiplier on MouseLook's base)")]
        public float sensitivityMin = 0.2f;
        public float sensitivityMax = 3f;
        public float sensitivityDefault = 1f;

        [Header("Master volume (0–100)")]
        public float volumeMin = 0f;
        public float volumeMax = 100f;
        public float volumeDefault = 100f;

        public SettingsLimits ToLimits() => new SettingsLimits
        {
            FovMin = fovMin, FovMax = fovMax, FovDefault = fovDefault,
            SensitivityMin = sensitivityMin, SensitivityMax = sensitivityMax, SensitivityDefault = sensitivityDefault,
            VolumeMin = volumeMin, VolumeMax = volumeMax, VolumeDefault = volumeDefault
        };
    }
}
