using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Terrain;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="IEncounterAnalysis"/>. Formulas: periapsis r_p = a(1 − e); v∞ = √(2ε), ε = v²/2 − μ/r
    /// (vis-viva); inclination = ∠(ĥ, body pole); to the orbit plane = ∠(ĥ, ĥ_body about its parent). The return: it reaches the
    /// atmosphere when its perigee lies below the atmosphere's top; its entry flight-path angle γ_EI at the origin's entry
    /// interface comes from the conic's energy and angular momentum (<see cref="EntryCorridor.FlightPathAngle"/>), and only a γ_EI
    /// inside the body's corridor (<see cref="AtmosphereDefinition.Entry"/>; Earth −7.4° … −5.2°, NASA TN D-6725) is a free return.
    /// </summary>
    public sealed class EncounterAnalysis : IEncounterAnalysis
    {
        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly IOrbitMath _orbitMath;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IEntryCorridorRule _corridor;

        public EncounterAnalysis(IBodyCatalog catalog, IEphemeris ephemeris, IOrbitMath orbitMath, IBodyFrames frames, ITerrainModel terrain, IEntryCorridorRule corridor)
        {
            _catalog = catalog;
            _ephemeris = ephemeris;
            _orbitMath = orbitMath;
            _frames = frames;
            _terrain = terrain;
            _corridor = corridor;
        }

        public void Analyse(TrajectoryPrediction prediction, PlanTarget target, EncounterReadout into) =>
            Analyse(prediction, 0, prediction.Patches.Count, target, into);

        public void Analyse(TrajectoryPrediction prediction, int firstPatch, int endPatch, PlanTarget target, EncounterReadout into)
        {
            into.Clear();
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;
            int first = System.Math.Max(0, firstPatch);
            int end = System.Math.Min(endPatch, patches.Count);
            BodyId wanted = target.Kind == TargetKind.Body ? target.Body : BodyId.None;

            for (int i = first; i < end; i++)
            {
                TrajectoryPatch patch = patches[i];
                if (patch.Kind == TrajectoryPatchKind.Encounter && (wanted.IsNone || patch.NextBody == wanted))
                {
                    FillRegion(prediction, i, into);
                    return;
                }
            }

            if (wanted.IsNone)
            {
                return;
            }

            // No entry: the closest approach event on those patches.
            IReadOnlyList<TrajectoryEvent> events = prediction.Events;
            int best = -1;
            for (int i = 0; i < events.Count; i++)
            {
                TrajectoryEvent e = events[i];
                if (e.Kind == TrajectoryEventKind.ClosestApproach && e.Body == wanted && e.PatchIndex >= first && e.PatchIndex < end &&
                    (best < 0 || e.Distance < events[best].Distance))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                return;
            }

            TrajectoryEvent approach = events[best];
            Vector3d body = _ephemeris.StateRelativeToParent(wanted, approach.Time).Position;
            into.Kind = EncounterKind.ClosestApproach;
            into.Body = wanted;
            into.Time = approach.Time;
            into.ClosestTime = approach.Time;
            into.ClosestDistance = approach.Distance;
            into.BodyPositionInParentFrame = body;
            into.VehiclePositionInParentFrame = body + approach.State.Position;
            into.PatchIndex = approach.PatchIndex;
        }

        public void ResultOf(TrajectoryPrediction prediction, int nodeIndex, PlanTarget target, NodeResult into)
        {
            into.Clear();
            into.NodeIndex = nodeIndex;
            int index = prediction.PatchAfterNode(nodeIndex);
            if (index < 0)
            {
                return;
            }

            TrajectoryPatch patch = prediction.Patches[index];
            CelestialBodyDefinition body = _catalog.Get(patch.Body);
            OrbitalElements elements = patch.Elements;
            into.Reached = true;
            into.Body = patch.Body;
            into.IsClosed = elements.IsElliptic;
            into.PeriapsisAltitude = _orbitMath.PeriapsisRadius(elements) - body.Radius;
            into.ApoapsisAltitude = elements.IsElliptic ? _orbitMath.ApoapsisRadius(elements) - body.Radius : double.PositiveInfinity;
            into.Inclination = InclinationTo(patch.StartState, body.RotationAxis);
            into.VInfinity = elements.IsElliptic ? double.NaN : System.Math.Sqrt(-body.GravitationalParameter / elements.SemiMajorAxis);

            int next = prediction.PatchAfterNode(nodeIndex + 1);
            Analyse(prediction, index, next >= 0 ? next : prediction.Patches.Count, target, into.Encounter);
        }

        /// <summary>The encounter whose entry ends patch <paramref name="outer"/>: read the arrival patch, then any return.</summary>
        void FillRegion(TrajectoryPrediction prediction, int outer, EncounterReadout into)
        {
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;
            TrajectoryPatch entering = patches[outer];
            BodyId bodyId = entering.NextBody;
            into.Kind = EncounterKind.SphereOfInfluence;
            into.Body = bodyId;
            into.SoiEntryTime = entering.EndTime;
            into.Time = entering.EndTime;
            into.BodyPositionInParentFrame = _ephemeris.StateRelativeToParent(bodyId, entering.EndTime).Position;
            if (outer + 1 >= patches.Count)
            {
                into.PatchIndex = outer;
                return;
            }

            int inner = outer + 1;
            TrajectoryPatch arrival = patches[inner];
            CelestialBodyDefinition body = _catalog.Get(bodyId);
            double mu = body.GravitationalParameter;
            StateVector start = arrival.StartState;
            into.PatchIndex = inner;

            double rp = _orbitMath.PeriapsisRadius(arrival.Elements);
            into.PeriapsisAltitude = rp - body.Radius;
            into.ClosestDistance = rp;
            into.PeriapsisSpeed = System.Math.Sqrt(mu * (2.0 / rp - 1.0 / arrival.Elements.SemiMajorAxis));
            double toPeriapsis = _orbitMath.TimeToPeriapsis(start, mu);
            if (!double.IsInfinity(toPeriapsis))
            {
                double when = arrival.StartTime + toPeriapsis;
                StateVector periapsis = _orbitMath.Propagate(start, mu, toPeriapsis);
                GeodeticCoordinate below = _frames.ToGeodetic(bodyId, periapsis.Position, when);
                into.PeriapsisTime = when;
                into.ClosestTime = when;
                into.PeriapsisTerrainAltitude = rp - (body.Radius + _terrain.HeightAt(bodyId, below));
                into.VehiclePositionInParentFrame = periapsis.Position + _ephemeris.StateRelativeToParent(bodyId, when).Position;
            }

            into.Inclination = InclinationTo(start, body.RotationAxis);
            into.IsRetrograde = into.Inclination > 0.5 * System.Math.PI;
            if (!body.IsRoot)
            {
                StateVector own = _ephemeris.StateRelativeToParent(bodyId, arrival.StartTime);
                into.InclinationToOrbitPlane = InclinationTo(start, Vector3d.Cross(own.Position, own.Velocity).Normalized);
            }

            double energy = 0.5 * start.Velocity.SqrMagnitude - mu / start.Position.Magnitude;
            into.VInfinity = energy > 0 ? System.Math.Sqrt(2.0 * energy) : double.NaN;

            if (arrival.End == TrajectoryPatchEnd.Impact)
            {
                into.Kind = EncounterKind.Impact;
                into.ImpactTime = arrival.EndTime;
                into.Time = arrival.EndTime;
                return;
            }

            if (arrival.End != TrajectoryPatchEnd.ReferenceChange || arrival.NextBody != entering.Body)
            {
                return;
            }

            into.SoiExitTime = arrival.EndTime;
            if (inner + 1 < patches.Count)
            {
                FillReturn(patches[inner + 1], into);
            }
        }

        /// <summary>The return to the origin body: its conic's next periapsis, whether it reaches the atmosphere, γ_EI and the corridor fit.</summary>
        void FillReturn(TrajectoryPatch back, EncounterReadout into)
        {
            CelestialBodyDefinition origin = _catalog.Get(back.Body);
            double mu = origin.GravitationalParameter;
            into.HasReturn = true;
            into.ReturnBody = back.Body;
            if (double.IsInfinity(_orbitMath.TimeToPeriapsis(back.StartState, mu)))
            {
                return;
            }

            double altitude = _orbitMath.PeriapsisRadius(back.Elements) - origin.Radius;
            into.ReturnPeriapsisAltitude = altitude;
            AtmosphereDefinition air = origin.Atmosphere;
            into.ReturnsToAtmosphere = air.HasAtmosphere && altitude < air.Height;
            EntryCorridor corridor = air.Entry;
            if (!into.ReturnsToAtmosphere || !corridor.Exists)
            {
                return;
            }

            StateVector start = back.StartState;
            double energy = 0.5 * start.Velocity.SqrMagnitude - mu / start.Position.Magnitude;
            double momentum = Vector3d.Cross(start.Position, start.Velocity).Magnitude;
            double radius = origin.Radius + corridor.InterfaceAltitude;
            double gamma = EntryCorridor.FlightPathAngle(mu, energy, momentum, radius);
            into.ReturnEntryFlightPathAngle = gamma;
            into.ReturnEntryCorridor = _corridor.Fit(corridor, mu, radius, gamma, System.Math.Sqrt(System.Math.Max(0, 2.0 * (energy + mu / radius))));
        }

        /// <summary>∠(ĥ, <paramref name="pole"/>) for the conic through <paramref name="state"/>, rad in [0, π].</summary>
        static double InclinationTo(StateVector state, Vector3d pole)
        {
            Vector3d h = Vector3d.Cross(state.Position, state.Velocity);
            double magnitude = h.Magnitude;
            return magnitude > 0 ? System.Math.Acos(MathD.Clamp(Vector3d.Dot(h, pole) / magnitude, -1, 1)) : double.NaN;
        }
    }
}
