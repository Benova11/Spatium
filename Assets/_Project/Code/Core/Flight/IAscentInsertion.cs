using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The closed-loop part of the ascent program (flight-dynamics brief §A): powered explicit guidance to the circular
    /// target orbit over the vehicle's stages up to its payload marker, from the hand-over to the cut-off. Pure: its memory
    /// travels with the vehicle's input.
    /// </summary>
    public interface IAscentInsertion
    {
        /// <summary>
        /// One step at <paramref name="time"/>: starts the burn on the first step with thrust, then runs the corrector
        /// (re-converging after each ignition), holds the last solution through staging gaps and below the freeze time, and
        /// cuts off once |v_go| is down to what the engines still add while they spool down
        /// (<paramref name="shutdownDeltaV"/>) or v_go points behind the thrust (overshoot).
        /// <paramref name="thrustAcceleration"/> is the thrust acceleration now (0 in a staging gap).
        /// </summary>
        InsertionStep Step(IVehicleReader vehicle, AscentParameters parameters, in PoweredGuidanceMemory memory, double time,
            double thrustAcceleration, double shutdownDeltaV);
    }
}
