using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Picks the model prefab for an equipped tool definition (M.5b). An
    /// upgrade asset may leave modelPrefab empty: it then keeps the base
    /// tool's model, so a liner/hose model arriving later is not lost when the
    /// Pro version is bought. Null = primitive placeholder.
    /// </summary>
    public static class ToolVisualResolver
    {
        public static GameObject Resolve(GameObject upgradePrefab, GameObject basePrefab)
        {
            return upgradePrefab != null ? upgradePrefab : basePrefab;
        }
    }
}
