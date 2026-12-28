using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// What the small events put on the pitch (M.10d): soil heaps over the
    /// cells the moles raised and cones around today's training zone. A heap
    /// sinks with the damage under it and is gone once the fork is done; one
    /// left alone stays overnight. No colliders: a heap costs its damage only.
    /// </summary>
    public sealed class DayEventProps : MonoBehaviour
    {
        private const float CheckSeconds = 0.1f;

        [SerializeField] private PitchController _pitch;
        [SerializeField] private DayEventProfileSO _events;
        [SerializeField] private DayConditionsEventChannelSO _conditionsChannel;
        [SerializeField] private GameObject _heapPrefab;
        [SerializeField] private GameObject _conePrefab;

        private readonly List<Vector2> _heaps = new List<Vector2>();
        private readonly List<Transform> _heapViews = new List<Transform>();
        private readonly List<GameObject> _cones = new List<GameObject>();
        private readonly List<Vector2Int> _buffer = new List<Vector2Int>(32);
        private float _nextCheck;

        /// <summary>Heaps still standing (save, debug view).</summary>
        public IReadOnlyList<Vector2> Heaps => _heaps;

        private void OnEnable()
        {
            if (_conditionsChannel != null)
            {
                _conditionsChannel.Subscribe(OnConditions);
            }
        }

        private void OnDisable()
        {
            if (_conditionsChannel != null)
            {
                _conditionsChannel.Unsubscribe(OnConditions);
            }
        }

        public void AddHeaps(IReadOnlyList<Vector2> heaps)
        {
            foreach (Vector2 heap in heaps)
            {
                _heaps.Add(heap);
                Transform view = Instantiate(_heapPrefab, new Vector3(heap.x, 0f, heap.y),
                    Quaternion.Euler(0f, heap.x * 57f + heap.y * 131f, 0f), transform).transform;
                _heapViews.Add(view);
            }
            Refresh();
        }

        public void ClearHeaps()
        {
            for (int i = _heaps.Count - 1; i >= 0; i--)
            {
                Remove(i);
            }
        }

        private void Update()
        {
            if (_heaps.Count > 0 && Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + CheckSeconds;
                Refresh();
            }
        }

        private void Refresh()
        {
            for (int i = _heaps.Count - 1; i >= 0; i--)
            {
                float left = DayEvents.HeapLeft01(_pitch.Grid, _heaps[i], _events, _buffer);
                if (left <= 0f)
                {
                    Remove(i);
                    continue;
                }
                float width = Mathf.Lerp(0.6f, 1f, left);
                _heapViews[i].localScale = new Vector3(width, left, width);
            }
        }

        private void Remove(int i)
        {
            Destroy(_heapViews[i].gameObject);
            _heapViews.RemoveAt(i);
            _heaps.RemoveAt(i);
        }

        private void OnConditions(DayConditions c)
        {
            foreach (GameObject cone in _cones)
            {
                Destroy(cone);
            }
            _cones.Clear();
            if (c.Today.Event != DayEventKind.YouthTraining)
            {
                return;
            }
            StadiumDefinitionSO stadium = _pitch.Stadium;
            Rect zone = DayEvents.TrainingZone(c.Today.Seed,
                new Vector2(stadium.pitchLengthM, stadium.pitchWidthM) * 0.5f, _events, out _);
            for (int x = 0; x < 3; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    var at = new Vector3(Mathf.Lerp(zone.xMin, zone.xMax, x * 0.5f), 0f, y == 0 ? zone.yMin : zone.yMax);
                    _cones.Add(Instantiate(_conePrefab, at, Quaternion.identity, transform));
                }
            }
        }
    }
}
