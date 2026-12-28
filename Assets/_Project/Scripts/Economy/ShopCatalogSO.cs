using System;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Shop offers (GDD §4.3): nine steps since M.10d. Each offer points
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
            [Tooltip("Tool or sprinkler definition asset this offer brings.")]
            public ScriptableObject upgrade;
            [Tooltip("Index of the offer that must be owned first; -1 = none.")]
            public int requiresOffer = -1;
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
                case RepairToolDefinitionSO fork: return Mathf.RoundToInt(fork.price);
                case SprinklerDefinitionSO sprinkler: return Mathf.RoundToInt(sprinkler.price);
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
                case RepairToolDefinitionSO fork: return fork.unlockTier;
                case SprinklerDefinitionSO sprinkler: return sprinkler.unlockTier;
                default: return int.MaxValue;
            }
        }
    }
}
