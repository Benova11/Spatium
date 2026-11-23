using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Comms;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The reference <see cref="IPathSystemsSpans"/>: the patch's conic coasted by the gravity model (no consumer branching on the model), sunlight
    /// from <see cref="ISunlight"/> and the link from <see cref="ILinkModel"/> — the same sources and search as the read-outs and the rules — walked
    /// change to change with <see cref="TransitionSearch"/> at min(1/72 of a revolution, the forecast's largest step; the comms step for LOS).
    /// At most <see cref="SystemsForecastSettings.MaxSegments"/> changes per walk. Allocation-free but for the caller's list.
    /// </summary>
    public sealed class PathSystemsSpans : IPathSystemsSpans
    {
        readonly UniverseState _universe;
        readonly ISunlight _sunlight;
        readonly ILinkModel _links;
        readonly IVehiclePaths _paths;
        readonly CommsSettings _comms;
        readonly SystemsForecastSettings _search;
        readonly PatchPath _path;

        public PathSystemsSpans(UniverseState universe, IGravityModel gravity, ISunlight sunlight, ILinkModel links, IVehiclePaths paths, CommsSettings comms,
            SystemsForecastSettings search)
        {
            _universe = universe;
            _sunlight = sunlight;
            _links = links;
            _paths = paths;
            _comms = comms;
            _search = search;
            _path = new PatchPath(gravity);
        }

        public void Spans(VehicleId id, in TrajectoryPatch patch, double from, double to, List<SystemsSpan> into)
        {
            // A closed orbit's patch stands for every revolution of its conic: the walk may run past its one drawn revolution.
            double a = System.Math.Max(from, patch.StartTime), b = patch.End == TrajectoryPatchEnd.ClosedOrbit ? to : System.Math.Min(to, patch.EndTime);
            if (!(b > a) || !_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return;
            }

            _path.Set(patch);
            double step = System.Math.Min(_search.MaxSampleStep, _path.SampleStep(_search.SamplesPerRevolution));
            var lit = new Dark(_sunlight, _path);
            Walk(ref lit, SystemsSpanKind.Shadow, a, b, step, into);
            var loss = new Lost(_links, vehicle, _path);
            Walk(ref loss, SystemsSpanKind.SignalLoss, a, b, System.Math.Min(step, _comms.SampleStep), into);
        }

        public StateSource SourceNow(VehicleId id)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return StateSource.Onboard;
            }

            double now = _universe.Time;
            IVehiclePath path = _paths.For(vehicle, now);
            return _links.Evaluate(vehicle, path.Body, path.PositionAt(now), now).Tier != LinkTier.None ? StateSource.Tracked : StateSource.Onboard;
        }

        /// <summary>Walks the signal's changes over [a, b]; every stretch where it reads 1 becomes a span (its body taken at the stretch's middle).</summary>
        void Walk<T>(ref T signal, SystemsSpanKind kind, double a, double b, double step, List<SystemsSpan> into) where T : struct, IBodySignal
        {
            int state = signal.StateAt(a);
            double t = a, open = state == 1 ? a : double.NaN;
            for (int segment = 0; segment < _search.MaxSegments; segment++)
            {
                bool changed = TransitionSearch.First(ref signal, state, t, b, step, _search.Tolerance, out double at);
                double end = changed ? at : b;
                if (state == 1)
                {
                    into.Add(new SystemsSpan(kind, open, end, signal.BodyAt(0.5 * (open + end)), open == a, !changed));
                }

                if (!changed)
                {
                    return;
                }

                state = 1 - state;
                open = at;
                t = at;
            }

            // The change budget ran out inside a span: it is open from its last change on, cut where the window ends (not an exit).
            if (state == 1)
            {
                into.Add(new SystemsSpan(kind, open, b, signal.BodyAt(open), open == a, true));
            }
        }

        interface IBodySignal : ITimeSignal
        {
            BodyId BodyAt(double time);
        }

        /// <summary>1 in shadow.</summary>
        struct Dark : IBodySignal
        {
            readonly ISunlight _sunlight;
            readonly PatchPath _path;

            public Dark(ISunlight sunlight, PatchPath path)
            {
                _sunlight = sunlight;
                _path = path;
            }

            public int StateAt(double time) => _sunlight.At(_path.Body, _path.PositionAt(time), time).Sunlit ? 0 : 1;

            public BodyId BodyAt(double time) => _sunlight.At(_path.Body, _path.PositionAt(time), time).ShadowBody;
        }

        /// <summary>1 with no link.</summary>
        struct Lost : IBodySignal
        {
            readonly ILinkModel _links;
            readonly VehicleState _vehicle;
            readonly PatchPath _path;

            public Lost(ILinkModel links, VehicleState vehicle, PatchPath path)
            {
                _links = links;
                _vehicle = vehicle;
                _path = path;
            }

            public int StateAt(double time) => _links.Evaluate(_vehicle, _path.Body, _path.PositionAt(time), time).Tier == LinkTier.None ? 1 : 0;

            public BodyId BodyAt(double time) => _links.Evaluate(_vehicle, _path.Body, _path.PositionAt(time), time).Occulter;
        }

        /// <summary>A patch's conic as a path (the patch's start state coasted by the gravity model).</summary>
        sealed class PatchPath : IVehiclePath
        {
            readonly IGravityModel _gravity;
            StateVector _state;
            double _time;

            public PatchPath(IGravityModel gravity)
            {
                _gravity = gravity;
            }

            public BodyId Body { get; private set; }

            public void Set(in TrajectoryPatch patch)
            {
                Body = patch.Body;
                _state = patch.StartState;
                _time = patch.StartTime;
            }

            public Vector3d PositionAt(double time) => time == _time ? _state.Position : _gravity.Coast(Body, _state, _time, time - _time).Position;

            public double SampleStep(int samplesPerRevolution)
            {
                double speed = _state.Velocity.Magnitude;
                return speed > 0 ? 2 * System.Math.PI * _state.Position.Magnitude / speed / samplesPerRevolution : double.PositiveInfinity;
            }
        }
    }
}
