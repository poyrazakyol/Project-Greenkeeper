using System.Collections.Generic;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Every asset a save may name (M.8): the stadium, all contracts and all
    /// tool definitions, upgrades included. A save stores asset names; this
    /// registry turns them back into references. Unknown names fail the load
    /// with a clear error instead of silently falling back.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Save Registry", fileName = "SaveRegistry_Default")]
    public sealed class SaveRegistrySO : ScriptableObject
    {
        public StadiumDefinitionSO stadium;
        public ContractSO[] contracts;
        public ToolDefinitionSO[] mowers;
        public LinerToolDefinitionSO[] liners;
        public HoseToolDefinitionSO[] hoses;
        public RepairToolDefinitionSO[] repairTools;
        public SprinklerDefinitionSO[] sprinklers;

        public static string IdOf(Object asset) => asset != null ? asset.name : "";

        public ContractSO FindContract(string id) => Find(contracts, id);
        public ToolDefinitionSO FindMower(string id) => Find(mowers, id);
        public LinerToolDefinitionSO FindLiner(string id) => Find(liners, id);
        public HoseToolDefinitionSO FindHose(string id) => Find(hoses, id);
        public RepairToolDefinitionSO FindRepair(string id) => Find(repairTools, id);
        public SprinklerDefinitionSO FindSprinkler(string id) => Find(sprinklers, id);

        /// <summary>
        /// Main-thread snapshot of what this build can load — the codec
        /// validates saves against it on a worker thread (Unity objects and
        /// their names are main-thread only).
        /// </summary>
        public SaveCompatibility BuildCompatibility()
        {
            var ids = new HashSet<string>();
            AddIds(ids, contracts);
            AddIds(ids, mowers);
            AddIds(ids, liners);
            AddIds(ids, hoses);
            AddIds(ids, repairTools);
            AddIds(ids, sprinklers);
            return new SaveCompatibility
            {
                StadiumId = IdOf(stadium),
                GridWidth = stadium != null ? stadium.gridWidth : 0,
                GridHeight = stadium != null ? stadium.gridHeight : 0,
                CellSize = stadium != null ? stadium.cellSizeM : 0f,
                KnownAssetIds = ids
            };
        }

        private static void AddIds<T>(HashSet<string> ids, T[] assets) where T : Object
        {
            if (assets == null)
            {
                return;
            }
            foreach (T asset in assets)
            {
                if (asset != null)
                {
                    ids.Add(asset.name);
                }
            }
        }

        private static T Find<T>(T[] assets, string id) where T : Object
        {
            if (assets == null || string.IsNullOrEmpty(id))
            {
                return null;
            }
            foreach (T asset in assets)
            {
                if (asset != null && asset.name == id)
                {
                    return asset;
                }
            }
            return null;
        }
    }

    /// <summary>Plain-data view of a SaveRegistrySO, safe to use off the main thread.</summary>
    public sealed class SaveCompatibility
    {
        public string StadiumId;
        public int GridWidth;
        public int GridHeight;
        public float CellSize;
        public HashSet<string> KnownAssetIds;
    }
}
