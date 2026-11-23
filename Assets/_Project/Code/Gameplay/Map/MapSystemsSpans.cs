using System.Collections.Generic;
using Spatium.Core.Comms;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The reference <see cref="IMapSystemsSpans"/>, run while the map is open: Core's spans re-searched when the prediction changes (at most every
    /// <see cref="MapSettings.RailRefreshSeconds"/> of wall time, so a dragged node does not search every frame), when the vehicle changes, and on a
    /// closed orbit every half revolution of simulation time (the window is the coming 1.5 revolutions). Each patch is searched over at most the
    /// forecast's read-out horizon from now. Lists are kept and refilled (no per-frame allocation).
    /// </summary>
    public sealed class MapSystemsSpans : IFramePresenter, IMapSystemsSpans
    {
        const double ClosedWindow = 1.5, ClosedRefresh = 0.5;

        readonly IPlanningReadModel _planning;
        readonly IPathSystemsSpans _spans;
        readonly IMapProjection _projection;
        readonly ISolarSystem _system;
        readonly IOrbitMath _orbits;
        readonly SystemsForecastSettings _forecast;
        readonly MapSettings _settings;
        readonly List<SystemsSpan> _plan = new List<SystemsSpan>(16);
        readonly List<SystemsSpan> _unburnt = new List<SystemsSpan>(16);
        int _version = -1;
        VehicleId _vehicle;
        double _refreshAt = double.PositiveInfinity;
        float _sinceSearch = float.PositiveInfinity, _sinceSource = float.PositiveInfinity;

        public MapSystemsSpans(IPlanningReadModel planning, IPathSystemsSpans spans, IMapProjection projection, ISolarSystem system, IOrbitMath orbits,
            SystemsForecastSettings forecast, MapSettings settings)
        {
            _planning = planning;
            _spans = spans;
            _projection = projection;
            _system = system;
            _orbits = orbits;
            _forecast = forecast;
            _settings = settings;
        }

        public IReadOnlyList<SystemsSpan> Plan => _plan;

        public IReadOnlyList<SystemsSpan> Unburnt => _unburnt;

        public StateSource Source { get; private set; } = StateSource.Tracked;

        public void Present(float frameSeconds)
        {
            _sinceSearch += frameSeconds;
            _sinceSource += frameSeconds;
            if (!_projection.MapOpen)
            {
                return;
            }

            if (_sinceSource >= _settings.RailRefreshSeconds)
            {
                _sinceSource = 0f;
                Source = _spans.SourceNow(_planning.Vehicle);
            }

            bool changed = _planning.PredictionVersion != _version || _planning.Vehicle != _vehicle || _planning.Now >= _refreshAt;
            if (!changed || _sinceSearch < _settings.RailRefreshSeconds)
            {
                return;
            }

            _sinceSearch = 0f;
            _version = _planning.PredictionVersion;
            _vehicle = _planning.Vehicle;
            _refreshAt = double.PositiveInfinity;
            Search(_planning.Plan, _plan);
            Search(_planning.Nodes.Count > 0 ? _planning.Path : null, _unburnt);
        }

        public double NextVisit(in TrajectoryPatch patch, double sampledTime)
        {
            double revolution = ClosedRevolution(in patch);
            if (double.IsInfinity(revolution) || sampledTime >= _planning.Now)
            {
                return sampledTime;
            }

            return sampledTime + System.Math.Ceiling((_planning.Now - sampledTime) / revolution) * revolution;
        }

        public bool TryGetPlanSpan(SystemsSpanKind kind, double time, out SystemsSpan span)
        {
            for (int i = 0; i < _plan.Count; i++)
            {
                if (_plan[i].Kind == kind && time >= _plan[i].Start && time <= _plan[i].End)
                {
                    span = _plan[i];
                    return true;
                }
            }

            span = default;
            return false;
        }

        void Search(TrajectoryPrediction prediction, List<SystemsSpan> into)
        {
            into.Clear();
            if (prediction == null || !prediction.HasResult)
            {
                return;
            }

            double now = _planning.Now, horizon = now + _forecast.ReadoutHorizon;
            var patches = prediction.Patches;
            for (int i = 0; i < patches.Count; i++)
            {
                TrajectoryPatch patch = patches[i];
                double from = System.Math.Max(now, patch.StartTime);
                if (from >= horizon)
                {
                    break;
                }

                double revolution = ClosedRevolution(in patch), to = horizon;
                if (!double.IsInfinity(revolution))
                {
                    to = System.Math.Min(to, from + ClosedWindow * revolution);
                    _refreshAt = System.Math.Min(_refreshAt, now + ClosedRefresh * revolution);
                }

                _spans.Spans(_planning.Vehicle, in patch, from, to, into);
            }

            Sort(into);
        }

        /// <summary>A closed patch's revolution (the map draws one revolution from its start), +∞ for an open or a partial one.</summary>
        double ClosedRevolution(in TrajectoryPatch patch)
        {
            if (patch.End != TrajectoryPatchEnd.ClosedOrbit || !patch.Elements.IsElliptic || patch.Elements.SemiMajorAxis <= 0)
            {
                return double.PositiveInfinity;
            }

            double period = _orbits.Period(patch.Elements, _system.Bodies.Get(patch.Body).GravitationalParameter);
            return period > 0 ? period : double.PositiveInfinity;
        }

        /// <summary>Insertion sort by kind, then start (stable, allocation-free; a few spans).</summary>
        static void Sort(List<SystemsSpan> spans)
        {
            for (int i = 1; i < spans.Count; i++)
            {
                SystemsSpan key = spans[i];
                int j = i - 1;
                while (j >= 0 && (spans[j].Kind > key.Kind || (spans[j].Kind == key.Kind && spans[j].Start > key.Start)))
                {
                    spans[j + 1] = spans[j];
                    j--;
                }

                spans[j + 1] = key;
            }
        }
    }
}
