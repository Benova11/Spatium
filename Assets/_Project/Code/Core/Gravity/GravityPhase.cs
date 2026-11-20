using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Gravity
{
    /// <summary>
    /// Samples the gravity model at each vehicle's centre of mass at the step's start into
    /// <see cref="ForceAccumulator.GravityAcceleration"/> (integration's first RK4 stage, telemetry, later the structure
    /// loads). Integration re-evaluates the model at its sub-stages.
    /// </summary>
    public sealed class GravityPhase : ISimulationPhase
    {
        readonly IGravityModel _gravity;

        public GravityPhase(IGravityModel gravity)
        {
            _gravity = gravity;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation != Situation.Destroyed)
                {
                    vehicle.Forces.GravityAcceleration = _gravity.AccelerationAt(vehicle.ReferenceBody, vehicle.Position, context.Time);
                }
            }
        }
    }
}
