using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// Applies staged height fields (<see cref="IHeightFieldRegistry"/>) deterministically and safely: first in the step order, so
    /// the ground changes only on a step boundary, and only for a body no vehicle is near — every vehicle whose reference body it
    /// is (destroyed ones aside) must be more than <see cref="Clearance"/> above both the ground it stands on now and the staged
    /// ground below it (r − R − max(h_now, h_staged) at its latitude/longitude). Otherwise the field waits for a later step: a
    /// landed or low-flying vehicle never has its ground moved under it. Each waiting body is judged on its own (no order dependence).
    /// </summary>
    public sealed class HeightFieldCommitPhase : ISimulationPhase
    {
        /// <summary>The producer default for <see cref="Clearance"/>: 5 km (U) — well above a lander's stroke, below a 15 km periselene.</summary>
        public const double DefaultClearance = 5000.0;

        readonly IHeightFieldRegistry _registry;
        readonly ITerrainModel _terrain;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;

        public HeightFieldCommitPhase(IHeightFieldRegistry registry, ITerrainModel terrain, IBodyFrames frames, IBodyCatalog bodies, double clearance)
        {
            _registry = registry;
            _terrain = terrain;
            _frames = frames;
            _bodies = bodies;
            Clearance = clearance;
        }

        /// <summary>Height above the ground (now and staged) every vehicle on the body must keep for its field to be applied, m.</summary>
        public double Clearance { get; }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = _registry.StagedCount - 1; i >= 0; i--)
            {
                BodyId body = _registry.StagedBody(i, out BodyHeightField field);
                if (IsClear(universe, body, field, context.Time))
                {
                    _registry.CommitStaged(body);
                }
            }
        }

        bool IsClear(UniverseState universe, BodyId body, BodyHeightField field, double time)
        {
            double radius = _bodies.Get(body).Radius;
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.ReferenceBody != body || vehicle.Situation == Situation.Destroyed)
                {
                    continue;
                }

                GeodeticCoordinate below = _frames.ToGeodetic(body, vehicle.Position, time);
                double now = _terrain.HeightAt(body, below);
                double staged = field.Sample(below.Latitude, below.Longitude).Height;
                if (vehicle.Position.Magnitude - radius - System.Math.Max(now, staged) < Clearance)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
