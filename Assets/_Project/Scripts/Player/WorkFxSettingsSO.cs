using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Look of the work effects (M.10b): clippings, water, wet paint and the
    /// labouring engine. Amounts are at full strength; VisualOptions.WorkEffects
    /// and WorkSounds scale them (settings menu, M.10c). Visual and sound only.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Work FX Settings", fileName = "WorkFx_Default")]
    public sealed class WorkFxSettingsSO : ScriptableObject
    {
        [Header("Clippings (scaled by the grass that really enters the basket)")]
        [Tooltip("Basket inflow (litres/s) that counts as full load; about a base mower in 57 mm grass.")]
        [Min(0.01f)] public float fullLoadLitresPerSecond = 0.9f;
        [Min(0f)] public float clippingsPerSecond = 130f;
        public Color clippingLight = new Color(0.72f, 0.86f, 0.40f);
        public Color clippingDark = new Color(0.27f, 0.45f, 0.13f);
        [Tooltip("Sideways / upward throw speed (m/s).")]
        public Vector2 clippingThrow = new Vector2(1.7f, 1.5f);
        [Tooltip("Share of the walking speed the pieces keep, so they are seen beside the deck instead of behind the player.")]
        [Range(0f, 1f)] public float clippingCarry = 0.9f;
        [Tooltip("Side outlet from the cut anchor (m): right, up, forward (the model stands ahead of the anchor).")]
        public Vector3 clippingOutlet = new Vector3(0.34f, 0.14f, 0.55f);
        [Tooltip("Load below which nothing flies (mown grass).")]
        [Range(0f, 0.5f)] public float clippingMinRate = 0.04f;

        [Header("Water (scaled by the pressure step)")]
        [Min(0f)] public float dropsPerSecond = 240f;
        public Color dropColor = new Color(0.86f, 0.94f, 1f, 0.75f);
        [Tooltip("Flight time of a drop from the nozzle to the ground (s).")]
        [Range(0.1f, 1.5f)] public float dropFlightSeconds = 0.45f;
        [Tooltip("Share of the watered disc the drops land in.")]
        [Range(0f, 1f)] public float dropSpread = 0.75f;
        [Min(0f)] public float mistPerSecond = 9f;
        public Color mistColor = new Color(0.90f, 0.95f, 1f, 0.085f);

        [Header("Wet paint")]
        [Min(0.1f)] public float wetPaintSeconds = 20f;
        [Range(0f, 1f)] public float wetPaintStrength = 1f;
        [Tooltip("Metres the cart must roll before paint counts as fresh again.")]
        [Min(0f)] public float wetPaintMinMoveM = 0.01f;

        [Header("Engine under load")]
        [Tooltip("Pitch lost at full cutting load.")]
        [Range(0f, 0.6f)] public float strainPitchDrop = 0.26f;
        [Range(0f, 0.5f)] public float strainVolumeGain = 0.12f;
    }
}
