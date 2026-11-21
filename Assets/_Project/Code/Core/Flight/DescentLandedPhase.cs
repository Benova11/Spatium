using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// LANDED: settled; the program has completed (CONTACT released it in the step it handed over). Should it still be stepped, it
    /// keeps the engine off and the attitude held up.
    /// </summary>
    public sealed class DescentLandedPhase : IDescentPhase
    {
        public ProgramPhase Phase => ProgramPhase.DescentLanded;

        public void Enter(in DescentStep step, ref DescentMemory memory)
        {
        }

        public bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command)
        {
            command = step.Input.Commanded(0, AttitudeMode.HoldDirection, step.Vehicle.Position);
            return false;
        }

        public ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now) => DescentContactPhase.Contact(in memory);
    }
}
