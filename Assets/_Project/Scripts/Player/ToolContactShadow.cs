using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Soft contact shadow under a pushed tool (M.10a): sits on the tool
    /// prefab's root and tells the grass and ground shaders where the tool
    /// touches down. Independent of the sun, unlike the shadow map. Only one
    /// tool is equipped at a time, so one box is enough. Visual only.
    /// </summary>
    public sealed class ToolContactShadow : MonoBehaviour
    {
        private static readonly int BoxId = Shader.PropertyToID("_GkContactBox");
        private static readonly int ShapeId = Shader.PropertyToID("_GkContactShape");

        [Tooltip("Centre of the footprint in front of the prefab root (m).")]
        [SerializeField] private float _forwardOffsetM = 0.54f;
        [Tooltip("Half width / half length of the full-strength area (m); slightly larger than the tool, or the wheels hide it from the driver.")]
        [SerializeField] private Vector2 _halfSizeM = new Vector2(0.42f, 0.64f);
        [SerializeField, Min(0.01f)] private float _softnessM = 0.32f;
        [SerializeField, Range(0f, 1f)] private float _strength = 0.8f;

        private void LateUpdate()
        {
            Transform t = transform;
            Vector3 forward = t.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 centre = t.position + forward * _forwardOffsetM;
            Shader.SetGlobalVector(BoxId, new Vector4(centre.x, centre.z, forward.x, forward.z));
            Shader.SetGlobalVector(ShapeId, new Vector4(_halfSizeM.x, _halfSizeM.y, _softnessM, _strength));
        }

        private void OnDisable() => Shader.SetGlobalVector(ShapeId, Vector4.zero);
    }
}
