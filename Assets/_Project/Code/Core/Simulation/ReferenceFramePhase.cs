using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// After integration: an off-rails (<see cref="Situation.Flying"/>) vehicle whose end-of-step state has left its
    /// reference body's region (sphere of influence, for patched conics — this phase does not know) is re-expressed in the
    /// new body's frame at the step's end through <see cref="IReferenceFrameHandoff"/>. Coasting vehicles change frames
    /// inside their coast instead.
    /// </summary>
    public sealed class ReferenceFramePhase : ISimulationPhase
    {
        readonly IReferenceFrameHandoff _frames;

        public ReferenceFramePhase(IReferenceFrameHandoff frames)
        {
            _frames = frames;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            double end = context.Time + context.DeltaTime;
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation == Situation.Flying)
                {
                    _frames.Update(vehicle, end);
                }
            }
        }
    }
}
