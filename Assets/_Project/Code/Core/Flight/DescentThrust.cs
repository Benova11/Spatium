using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentThrust"/>: the stage figures from <see cref="IStageStack"/>, the running engines' from
    /// telemetry, the engines' minimum throttle from the module query. One thread (a scratch buffer for the stages).
    /// </summary>
    public sealed class DescentThrust : IDescentThrust
    {
        /// <summary>
        /// A numerical guard, not a tunable: DESCENT never commands a throttle under this while it flies, even for engines with no
        /// minimum — a commanded 0 reads as "engine off" (and a relight), not as "the least thrust".
        /// </summary>
        public const double ThrottleFloor = 1e-3;

        /// <summary>Stages read per question (a lander has a few; the first that can fire is all DESCENT uses).</summary>
        const int StageBuffer = 8;

        readonly IStageStack _stages;
        readonly ProgramVehicleServices _vehicles;
        readonly StageSummary[] _stage = new StageSummary[StageBuffer];

        public DescentThrust(IStageStack stages, ProgramVehicleServices vehicles)
        {
            _stages = stages;
            _vehicles = vehicles;
        }

        public bool TryGetStage(VehicleId vehicle, out StageSummary stage)
        {
            int count = _stages.Compute(vehicle, _stage);
            for (int i = 0; i < count; i++)
            {
                if (_stage[i].CanFire && _stage[i].Thrust > 0)
                {
                    stage = _stage[i];
                    return true;
                }
            }

            stage = default;
            return false;
        }

        public bool TryBurnStage(IVehicleReader vehicle, double throttle, out BurnStage stage)
        {
            if (!TryGetStage(vehicle.Id, out StageSummary summary) || !(summary.ExhaustVelocity > 0))
            {
                stage = default;
                return false;
            }

            stage = new BurnStage(throttle * summary.Thrust, summary.ExhaustVelocity, vehicle.Mass, summary.MassAtIgnition - summary.MassAtBurnout, 0.0);
            return stage.CanBurn;
        }

        public double MaxThrust(IVehicleReader vehicle)
        {
            _vehicles.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry);
            return telemetry.MaxThrust > 0 ? telemetry.MaxThrust : TryGetStage(vehicle.Id, out StageSummary stage) ? stage.Thrust : 1.0;
        }

        public double Throttle(IVehicleReader vehicle, double thrust, double maxThrust) =>
            MathD.Clamp(thrust / maxThrust, MinimumThrottle(vehicle), 1.0);

        public double MinimumThrottle(IVehicleReader vehicle) =>
            System.Math.Max(_vehicles.Modules.MinimumThrottle(vehicle.Parts), ThrottleFloor);
    }
}
