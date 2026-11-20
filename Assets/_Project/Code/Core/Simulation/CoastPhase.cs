using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Advances every on-rails (<see cref="Situation.Coasting"/>) vehicle analytically over the fixed step while other
    /// vehicles are integrated — the same coast the rails jumps use, so a vehicle's path does not depend on what else
    /// is in the universe. Runs after Integration (which leaves coasting vehicles alone).
    /// </summary>
    public sealed class CoastPhase : ISimulationPhase
    {
        readonly IReferenceFrameHandoff _frames;

        public CoastPhase(IReferenceFrameHandoff frames)
        {
            _frames = frames;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation != Situation.Coasting)
                {
                    continue;
                }

                vehicle.PreviousReferencePosition = vehicle.ReferencePosition;
                vehicle.PreviousAttitude = vehicle.Attitude;
                vehicle.ProperAcceleration = Vector3d.Zero;
                _frames.Coast(vehicle, context.Time, context.DeltaTime);
            }
        }
    }
}
