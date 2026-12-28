using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Builds the stadium surroundings (M.10a) at Awake from the stadium
    /// definition, like <see cref="PitchBoundary"/>. Goals and flags are
    /// shared; the rest comes as one set per tier, built when first shown.
    /// Visual only: no colliders, so the mowable area and the walkable margin
    /// are unchanged. The accepted contract picks the set (M.10d), at the
    /// promotion and on load alike; the debug panel [F7] can switch it.
    /// </summary>
    public sealed class StadiumEnvironment : MonoBehaviour
    {
        private static readonly int PlayHalfId = Shader.PropertyToID("_StadiumPlayHalf");

        [SerializeField] private StadiumDefinitionSO _stadium;
        [SerializeField] private StadiumEnvironmentSO _environment;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color LampColor = new Color(1f, 0.95f, 0.84f);

        private Material _lamp;
        private readonly Dictionary<(Material, int), Material> _treeMaterials = new Dictionary<(Material, int), Material>();
        private readonly Dictionary<int, GameObject> _tierRoots = new Dictionary<int, GameObject>();

        public int CurrentTier { get; private set; }

        private void Awake()
        {
            if (_stadium == null || _environment == null)
            {
                Debug.LogWarning("[StadiumEnvironment] Not wired; no surroundings built.");
                return;
            }
            Build("Shared", StadiumLayout.Shared(PitchHalf));
            SetTier(1);
        }

        private void OnEnable()
        {
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Subscribe(OnContractAccepted);
            }
        }

        private void OnDisable()
        {
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Unsubscribe(OnContractAccepted);
            }
        }

        private void OnContractAccepted(ContractInfo contract)
        {
            if (_stadium != null && _environment != null)
            {
                SetTier(contract.Tier);
            }
        }

        private Vector2 PitchHalf => new Vector2(_stadium.pitchLengthM * 0.5f, _stadium.pitchWidthM * 0.5f);

        /// <summary>Shows the tier's set (1 or 2) and hides the other.</summary>
        public void SetTier(int tier)
        {
            tier = Mathf.Clamp(tier, 1, 2);
            CurrentTier = tier;
            StadiumTierLayout layout = _environment.TierLayout(tier);
            if (!_tierRoots.ContainsKey(tier))
            {
                _tierRoots[tier] = Build("Tier" + tier, StadiumLayout.Tier(
                    PitchHalf, _stadium.boundaryMarginM, layout, _environment.sizes, _environment.seed));
            }
            foreach (KeyValuePair<int, GameObject> root in _tierRoots)
            {
                root.Value.SetActive(root.Key == tier);
            }
            // StadiumGround draws its zones from the same numbers.
            Vector2 play = _stadium.PlayAreaHalfExtentsM;
            Shader.SetGlobalVector(PlayHalfId, new Vector4(play.x, play.y, _stadium.boundaryMarginM, layout.fenceGapM));
        }

        /// <summary>Lamp glow (HDR multiplier; 0 = off). Shared by every pole.</summary>
        public void SetFloodlights(float emission)
        {
            if (LampMaterial() != null)
            {
                _lamp.SetColor(EmissionColorId, LampColor * emission);
            }
        }

        private Material LampMaterial()
        {
            if (_lamp == null && _environment != null && _environment.floodlightGlass != null)
            {
                _lamp = new Material(_environment.floodlightGlass);
                _lamp.EnableKeyword("_EMISSION");
                _lamp.SetColor(EmissionColorId, Color.black);
            }
            return _lamp;
        }

        private void UseLampMaterial(GameObject pole)
        {
            var renderer = pole.GetComponentInChildren<MeshRenderer>();
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == _environment.floodlightGlass)
                {
                    materials[i] = LampMaterial();
                }
            }
            renderer.sharedMaterials = materials;
        }

        /// <summary>Shared tinted copies (not property blocks), so trees stay SRP-batched.</summary>
        private void TintTree(GameObject tree, int variant)
        {
            if (_environment.treeTints == null || _environment.treeTints.Length == 0)
            {
                return;
            }
            // Neighbours differ: 2 is coprime to the five default tints.
            int tint = variant * 2 % _environment.treeTints.Length;
            foreach (MeshRenderer renderer in tree.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty(BaseColorId))
                    {
                        continue;
                    }
                    if (!_treeMaterials.TryGetValue((materials[i], tint), out Material tinted))
                    {
                        tinted = new Material(materials[i]);
                        tinted.SetColor(BaseColorId, materials[i].GetColor(BaseColorId) * _environment.treeTints[tint]);
                        _treeMaterials.Add((materials[i], tint), tinted);
                    }
                    materials[i] = tinted;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private void OnDestroy()
        {
            if (_lamp != null)
            {
                Destroy(_lamp);
            }
            foreach (Material material in _treeMaterials.Values)
            {
                Destroy(material);
            }
        }

        private GameObject Build(string rootName, List<StadiumProp> props)
        {
            var root = new GameObject("Environment_" + rootName);
            root.transform.SetParent(transform, false);
            foreach (StadiumProp prop in props)
            {
                GameObject prefab = _environment.Prefab(prop.Kind);
                if (prefab == null)
                {
                    continue;
                }
                GameObject instance = Instantiate(prefab, prop.Position, Quaternion.Euler(0f, prop.YawDeg, 0f), root.transform);
                instance.transform.localScale = prop.Scale;
                if (prop.Kind == StadiumPropKind.FloodlightPole)
                {
                    UseLampMaterial(instance);
                }
                if (prop.Kind == StadiumPropKind.Tree)
                {
                    TintTree(instance, prop.Variant);
                }
                if (prop.Kind == StadiumPropKind.AdBoard && _environment.adBoardMeshes != null
                    && _environment.adBoardMeshes.Length > 0)
                {
                    instance.GetComponentInChildren<MeshFilter>().sharedMesh =
                        _environment.adBoardMeshes[prop.Variant % _environment.adBoardMeshes.Length];
                }
            }
            return root;
        }
    }
}
