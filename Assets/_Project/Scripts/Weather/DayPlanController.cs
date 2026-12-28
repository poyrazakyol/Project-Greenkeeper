using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Host of the day plans (GDD §3.2.4 / §3.2.8, M.10d): owns the career
    /// seed, today's plan and the promise for tomorrow, turns today's weather
    /// into the moisture change of the pitch and announces the day on
    /// OnDayConditions. The day-end pipeline calls <see cref="RunEvening"/>
    /// before the night and <see cref="BeginDay"/> after the rollover; a load
    /// calls <see cref="Restore"/> before this Start.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class DayPlanController : MonoBehaviour
    {
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private PitchController _pitch;
        [SerializeField] private WeatherProfileSO _weather;
        [SerializeField] private DayEventProfileSO _events;
        [Tooltip("The youth training wears the pitch with the match model at low strength.")]
        [SerializeField] private MatchDamageProfileSO _matchDamage;
        [Header("Shade and low spots")]
        [SerializeField] private StadiumEnvironmentSO _environment;
        [SerializeField] private LookProfileSO _look;
        [SerializeField] private DayEventProps _props;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [SerializeField] private DayConditionsEventChannelSO _conditionsChannel;

        private ContractInfo _contract;
        private bool _started;
        private int _shadeTier;

        /// <summary>Tier whose trees and stands cast the shade (verification drivers).</summary>
        public int ShadeTier => _shadeTier;

        public uint CareerSeed { get; private set; }
        public DayPlan Today { get; private set; }
        public DayPlan Tomorrow { get; private set; }
        public DayConditions Conditions { get; private set; }
        public IReadOnlyList<Vector2> MoleHeaps => _props.Heaps;

        private Vector2 PitchHalf => new Vector2(_pitch.Stadium.pitchLengthM, _pitch.Stadium.pitchWidthM) * 0.5f;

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
            _contract = contract;
            if (_shadeTier != 0)
            {
                BuildClimate(); // promotion; before Start the contract is only noted
            }
        }

        /// <summary>Shade of the surroundings that stand there now; the low spots stay where they are.</summary>
        private void BuildClimate()
        {
            int tier = Mathf.Clamp(_contract.Tier, 1, 2);
            if (tier == _shadeTier)
            {
                return;
            }
            _shadeTier = tier;
            List<StadiumProp> props = StadiumLayout.Tier(PitchHalf, _pitch.Stadium.boundaryMarginM, _environment.TierLayout(tier),
                _environment.sizes, _environment.seed);
            float[] low = PitchClimateMap.BuildLowSpots(_pitch.Grid, PitchHalf, _weather, (uint)_pitch.Stadium.initialStateSeed);
            _pitch.SetMoistureClasses(PitchClimateMap.BuildClasses(_pitch.Grid,
                PitchClimateMap.CastersOf(props, _environment.sizes), _look, low));
        }

        private void Start()
        {
            BuildClimate();
            if (!_started)
            {
                Restore((uint)System.Guid.NewGuid().GetHashCode(), default, default, null);
            }
        }

        /// <summary>
        /// New career (no plans) or load. Plans that are missing or belong to
        /// another day are drawn here: a save from before the weather gets a
        /// calm rest of its day and a real forecast.
        /// </summary>
        public void Restore(uint careerSeed, DayPlan today, DayPlan tomorrow, IReadOnlyList<Vector2> heaps)
        {
            _started = true;
            CareerSeed = careerSeed == 0u ? 1u : careerSeed;
            int day = _timeSystem.CurrentDay;
            Today = today.Day == day ? today : CalmDay(day);
            Tomorrow = tomorrow.Day == day + 1 ? tomorrow : Draw(day + 1, Today, default);
            _props.ClearHeaps();
            if (heaps != null)
            {
                _props.AddHeaps(heaps);
            }
            Announce();
        }

        /// <summary>Evening of the running day, before the night: the youth training wears its zone.</summary>
        public void RunEvening(bool matchDay)
        {
            // The match already uses the pitch that evening.
            if (Today.Event != DayEventKind.YouthTraining || matchDay)
            {
                return;
            }
            StadiumDefinitionSO stadium = _pitch.Stadium;
            bool[] mask = PitchInspection.BuildPitchMask(_pitch.Grid, stadium.pitchLengthM, stadium.pitchWidthM);
            DayEvents.Train(_pitch.Grid, mask, DayEvents.TrainingZone(Today.Seed, PitchHalf, _events, out _),
                _matchDamage.ToParams(stadium), _events, Today.Seed);
        }

        /// <summary>New morning: the promise becomes today, the next day is drawn.</summary>
        public void BeginDay()
        {
            DayPlan yesterday = Today;
            Today = Tomorrow;
            Tomorrow = Draw(Today.Day + 1, Today, yesterday);
            _pitch.BeginMoistureDay();
            RaiseHeapsOfToday();
            Announce();
        }

        private DayPlan Draw(int day, in DayPlan previous, in DayPlan beforeThat) =>
            DayPlanGenerator.Generate(CareerSeed, day, _contract, previous, beforeThat, _weather, _events);

        private DayPlan CalmDay(int day)
        {
            // Day 1 of a career goes through the draw (calm by rule, clear or cloudy).
            return day <= _weather.calmDays
                ? Draw(day, default, default)
                : new DayPlan { Day = day, Weather = WeatherKind.Clear, Seed = math.hash(new uint2(CareerSeed, (uint)day)) | 1u };
        }

        private void RaiseHeapsOfToday()
        {
            if (Today.Event != DayEventKind.Moles)
            {
                return;
            }
            List<Vector2> heaps = DayEvents.MoleHeaps(Today.Seed, PitchHalf, _events);
            DayEvents.RaiseHeaps(_pitch.Grid, heaps, _events);
            _props.AddHeaps(heaps);
        }

        private void Announce()
        {
            WeatherSettings weather = _weather.Get(Today.Weather);
            _pitch.SetDayMoisture(weather.ToMoisture());
            Conditions = new DayConditions
            {
                Today = Today,
                Tomorrow = Tomorrow,
                TrainingPlaceToday = PlaceOf(Today),
                TrainingPlaceTomorrow = PlaceOf(Tomorrow),
                ClippingsMultiplier = weather.clippingsMultiplier,
                GradeOffset = Today.Event == DayEventKind.Derby ? _events.derbyGradeOffset : 0f,
                PayMultiplier = DayEvents.PayMultiplier(Today, _events),
                DerbyPayMultiplier = _events.derbyPayMultiplier
            };
            if (_conditionsChannel != null)
            {
                _conditionsChannel.Raise(Conditions);
            }
        }

        private int PlaceOf(in DayPlan plan)
        {
            if (plan.Event != DayEventKind.YouthTraining)
            {
                return -1;
            }
            DayEvents.TrainingZone(plan.Seed, PitchHalf, _events, out int place);
            return place;
        }

        /// <summary>Debug [F7]: another weather for the rest of today.</summary>
        public void DebugSetWeather(WeatherKind weather)
        {
            DayPlan plan = Today;
            plan.Weather = weather;
            Today = plan;
            Announce();
        }

        /// <summary>Debug [F7]: another event today. Heaps come up at once and go when the event changes.</summary>
        public void DebugSetEvent(DayEventKind kind)
        {
            if (Today.Event == DayEventKind.Moles)
            {
                DayEvents.LevelHeaps(_pitch.Grid, _props.Heaps, _events);
                _props.ClearHeaps();
            }
            DayPlan plan = Today;
            plan.Event = kind;
            Today = plan;
            RaiseHeapsOfToday();
            Announce();
        }
    }
}
