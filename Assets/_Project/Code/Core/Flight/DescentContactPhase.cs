using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// CONTACT (brief §D): the engine is off since the first pad stroke; the program waits for the contact model's settling, then
    /// completes with the touchdown report's outcome (Landed, LandedHard, TippedOver; otherwise VehicleLost), the Δv used from PDI
    /// and the distance from the site in its report, and hands over to LANDED.
    /// </summary>
    public sealed class DescentContactPhase : IDescentPhase
    {
        /// <summary>
        /// A numerical guard: a touchdown report counts for this contact when it is no older than this before the first pad stroke,
        /// s — the contact model reports the touchdown from the first contact, which may be a step or so before the stroke passed.
        /// </summary>
        const double TouchdownReportSlack = 1.0;

        readonly DescentEnvironment _world;
        readonly IDescentSiteGeometry _geometry;

        public DescentContactPhase(DescentEnvironment world, IDescentSiteGeometry geometry)
        {
            _world = world;
            _geometry = geometry;
        }

        public ProgramPhase Phase => ProgramPhase.DescentContact;

        /// <summary>The first contact's time and sink rate.</summary>
        public void Enter(in DescentStep step, ref DescentMemory memory)
        {
            memory.ContactTime = step.Now;
            memory.SinkAtContact = -Vector3d.Dot(_geometry.SurfaceVelocity(step.Vehicle, out Vector3d up), up);
        }

        public bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            command = step.Input.Commanded(0, AttitudeMode.HoldDirection, vehicle.Position);
            if (vehicle.Situation != Situation.Landed || !_world.Touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report)
                || report.Time < memory.ContactTime - TouchdownReportSlack)
            {
                return false;
            }

            ProgramOutcome outcome = report.Outcome == TouchdownOutcome.Landed ? ProgramOutcome.Landed
                : report.Outcome == TouchdownOutcome.HardLanding ? ProgramOutcome.LandedHard
                : report.Outcome == TouchdownOutcome.Tipped ? ProgramOutcome.TippedOver
                : ProgramOutcome.VehicleLost;
            step.Program.Release(outcome, new ProgramReport(FlightProgramId.Descent, 0, memory.DeltaVUsed, _geometry.SiteDistance(vehicle, in memory, step.Now),
                Vector3d.Zero));
            return true;
        }

        public ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now) => Contact(in memory);

        /// <summary>CONTACT's and LANDED's status: the sink rate at the first contact.</summary>
        public static ProgramStatus Contact(in DescentMemory memory) =>
            ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Active, memory.Phase, ProgramStatusKind.Contact, memory.SinkAtContact, double.NaN,
                double.NaN, -1);
    }
}
