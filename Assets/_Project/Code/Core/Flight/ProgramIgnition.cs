using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Acts on an engaged program's need to light engines ahead of their turn (the surface lift-off's ignite-then-release, M5 brief §A
    /// finding 2) through the staging service; run by <see cref="GuidancePhase"/> after the program's step, before Control fires the
    /// release the program asks for through the ordinary stage request.
    /// </summary>
    public interface IProgramIgnition
    {
        void Apply(UniverseState universe, VehicleState vehicle);
    }

    /// <summary>
    /// The reference <see cref="IProgramIgnition"/>: while ASCENT from a surface wants its departing engines lit
    /// (<see cref="SurfaceAscentMemory.WantsIgnition"/>) and their activation is still ahead, <see cref="IStagingService.IgniteAhead"/>.
    /// The staging prompt rules (another task) do the same for the pilot's lift-off; lighting an engine already lit is a no-op, so the two
    /// agree.
    /// </summary>
    public sealed class ProgramIgnition : IProgramIgnition
    {
        readonly IStagingService _staging;

        public ProgramIgnition(IStagingService staging)
        {
            _staging = staging;
        }

        public void Apply(UniverseState universe, VehicleState vehicle)
        {
            FlightProgramState program = vehicle.Program;
            SurfaceAscentMemory ascent = program.SurfaceAscent;
            if (program.Active == FlightProgramId.SurfaceAscent && ascent.WantsIgnition && ascent.IgnitionActivation >= vehicle.CurrentStage)
            {
                _staging.IgniteAhead(universe, vehicle, ascent.IgnitionActivation);
            }
        }
    }
}
