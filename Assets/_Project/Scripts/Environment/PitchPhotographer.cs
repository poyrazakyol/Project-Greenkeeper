using Greenkeeper.Core;
using Greenkeeper.Pitch;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Takes the bird's-eye pictures for the season card (M.10d): the whole
    /// pitch from straight above, always in the same clear noon light, so two
    /// pictures differ by the turf and not by the weather. One camera render
    /// and readback at a match day's end; picture only.
    /// </summary>
    public sealed class PitchPhotographer : MonoBehaviour
    {
        private static readonly int ViewId = Shader.PropertyToID("_GkView");
        private static readonly int RingId = Shader.PropertyToID("_GkHoseRing");
        private static readonly int ContactId = Shader.PropertyToID("_GkContactShape");
        private static readonly int GuideId = Shader.PropertyToID("_LineGuideStrength");

        [SerializeField] private StadiumDefinitionSO _stadium;
        [SerializeField] private LookController _look;
        [SerializeField, Min(64)] private int _widthPx = 960;
        [SerializeField, Range(10, 100)] private int _quality = 82;
        [Tooltip("Turf shown around the lines.")]
        [SerializeField, Min(0f)] private float _marginM = 3f;
        [SerializeField, Min(10f)] private float _heightM = 60f;
        [Tooltip("Everything above this height is left out: the player's machine, the blades around it, the goals.")]
        [SerializeField, Min(0.001f)] private float _cutAboveM = 0.005f;

        public double LastMs { get; private set; }

        /// <summary>JPG of the pitch as it is now; null if it cannot be rendered.</summary>
        public byte[] Shoot()
        {
            if (_stadium == null || _look == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return null;
            }
            double start = Time.realtimeSinceStartupAsDouble;
            var half = new Vector2(_stadium.pitchLengthM * 0.5f + _marginM, _stadium.pitchWidthM * 0.5f + _marginM);
            int height = Mathf.RoundToInt(_widthPx * half.y / half.x);
            var target = RenderTexture.GetTemporary(_widthPx, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var go = new GameObject("PitchPhotoCamera");
            go.transform.SetPositionAndRotation(new Vector3(0f, _heightM, 0f), Quaternion.Euler(90f, 0f, 0f));
            var shot = go.AddComponent<Camera>();
            shot.enabled = false;
            shot.orthographic = true;
            shot.orthographicSize = half.y;
            shot.aspect = half.x / half.y;
            shot.nearClipPlane = _heightM - _cutAboveM;
            shot.farClipPlane = _heightM + 5f;
            shot.targetTexture = target;
            shot.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // Tool colours, the hose ring, the tool's shadow and the line guide do not belong in the picture.
            Vector4 view = Shader.GetGlobalVector(ViewId);
            Vector4 ring = Shader.GetGlobalVector(RingId);
            Vector4 contact = Shader.GetGlobalVector(ContactId);
            Shader.SetGlobalVector(ContactId, Vector4.zero);
            float guide = Shader.GetGlobalFloat(GuideId);
            Shader.SetGlobalFloat(GuideId, 0f);
            Shader.SetGlobalVector(ViewId, Vector4.zero);
            Shader.SetGlobalVector(RingId, Vector4.zero);
            _look.InNoonLight(shot.Render);
            Shader.SetGlobalFloat(GuideId, guide);
            Shader.SetGlobalVector(ContactId, contact);
            Shader.SetGlobalVector(ViewId, view);
            Shader.SetGlobalVector(RingId, ring);

            RenderTexture active = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(_widthPx, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, _widthPx, height), 0, 0);
            RenderTexture.active = active;
            byte[] jpg = pixels.EncodeToJPG(_quality);
            Destroy(pixels);
            shot.targetTexture = null;
            Destroy(go);
            RenderTexture.ReleaseTemporary(target);
            LastMs = (Time.realtimeSinceStartupAsDouble - start) * 1000.0;
            return jpg;
        }
    }
}
