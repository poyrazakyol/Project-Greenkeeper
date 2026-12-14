using UnityEngine;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Mower Pro albedo recolour (M.5b): rotates the body's green to red.
    /// Only saturated pixels in the green hue band move; orange accents,
    /// grey metal and charcoal rubber (low saturation) are untouched.
    /// Deterministic per pixel — the builder runs it once on the base albedo.
    /// </summary>
    public static class MowerProRecolor
    {
        /// <summary>Green hue band (HSV hue, 0–1): yellow-green to teal.</summary>
        public const float HueMin = 0.20f;
        public const float HueMax = 0.55f;
        /// <summary>Below this saturation a pixel counts as grey/charcoal and is kept.</summary>
        public const float MinSaturation = 0.25f;
        /// <summary>Target hue: red, a touch towards crimson so it stays apart from the orange accents.</summary>
        public const float TargetHue = 0.99f;
        /// <summary>Brightness lift: the forest green is dark; the same value as red reads maroon.</summary>
        public const float ValueGain = 1.2f;

        public static bool IsBodyGreen(Color32 pixel)
        {
            Color.RGBToHSV(pixel, out float h, out float s, out float v);
            return h >= HueMin && h <= HueMax && s >= MinSaturation && v > 0.05f;
        }

        public static Color32 GreenToRed(Color32 pixel)
        {
            Color.RGBToHSV(pixel, out float h, out float s, out float v);
            if (h < HueMin || h > HueMax || s < MinSaturation || v <= 0.05f)
            {
                return pixel;
            }
            Color red = Color.HSVToRGB(TargetHue, Mathf.Clamp01(s * 1.05f), Mathf.Clamp01(v * ValueGain));
            Color32 result = red;
            result.a = pixel.a;
            return result;
        }
    }
}
