using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Mouse look: yaw rotates the player body (this transform), pitch rotates
    /// only the camera target so the CharacterController stays upright.
    /// Locks the cursor while enabled.
    /// </summary>
    [RequireComponent(typeof(PlayerInputProvider))]
    public sealed class MouseLook : MonoBehaviour
    {
        [SerializeField] private Transform _pitchTarget;
        [SerializeField] private float _sensitivity = 0.1f;
        [SerializeField] private float _pitchLimit = 85f;

        private PlayerInputProvider _input;
        private float _pitch;

        private void Awake()
        {
            _input = GetComponent<PlayerInputProvider>();
        }

        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>M.8 save: camera pitch in degrees (body yaw is the transform).</summary>
        public float PitchDeg => _pitch;

        /// <summary>M.8 load: restores the camera pitch.</summary>
        public void SetPitch(float pitchDeg)
        {
            _pitch = Mathf.Clamp(pitchDeg, -_pitchLimit, _pitchLimit);
            if (_pitchTarget != null)
            {
                _pitchTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        /// <summary>M.8b setting: multiplier on the base sensitivity (SettingsApplier).</summary>
        public float SensitivityMultiplier { get; set; } = 1f;

        /// <summary>M.10c setting: mouse up looks down.</summary>
        public bool InvertY { get; set; }

        private void Update()
        {
            Vector2 look = _input.Look.ReadValue<Vector2>() * (_sensitivity * SensitivityMultiplier);
            if (InvertY)
            {
                look.y = -look.y;
            }

            transform.Rotate(0f, look.x, 0f);

            _pitch = Mathf.Clamp(_pitch - look.y, -_pitchLimit, _pitchLimit);
            if (_pitchTarget != null)
            {
                _pitchTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }
    }
}
