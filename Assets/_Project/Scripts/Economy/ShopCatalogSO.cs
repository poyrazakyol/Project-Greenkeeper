using System;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Shop offers (M.5b, GDD §4.3): one upgrade per tool. Each offer points
    /// at an upgrade tool definition asset (TDD §5.3: new equipment = new
    /// asset); price and unlock tier are read from that asset's existing
    /// progression fields, so the stats and the price live in one place.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Shop Catalog", fileName = "ShopCatalog_Default")]
    public sealed class ShopCatalogSO : ScriptableObject
    {
        [Serializable]
        public sealed class Offer
        {
            public string displayName;
            [TextArea] public string description;
            [Tooltip("ToolDefinitionSO, LinerToolDefinitionSO or HoseToolDefinitionSO upgrade asset.")]
            public ScriptableObject upgrade;
        }

        public Offer[] offers = Array.Empty<Offer>();

        public int Count => offers != null ? offers.Length : 0;

        public Offer Get(int index) => index >= 0 && index < Count ? offers[index] : null;

        public static int PriceOf(ScriptableObject upgrade)
        {
            switch (upgrade)
            {
                case ToolDefinitionSO mower: return Mathf.RoundToInt(mower.price);
                case LinerToolDefinitionSO liner: return Mathf.RoundToInt(liner.price);
                case HoseToolDefinitionSO hose: return Mathf.RoundToInt(hose.price);
                default: return 0;
            }
        }

        public static int UnlockTierOf(ScriptableObject upgrade)
        {
            switch (upgrade)
            {
                case ToolDefinitionSO mower: return mower.unlockTier;
                case LinerToolDefinitionSO liner: return liner.unlockTier;
                case HoseToolDefinitionSO hose: return hose.unlockTier;
                default: return int.MaxValue;
            }
        }
    }
}
