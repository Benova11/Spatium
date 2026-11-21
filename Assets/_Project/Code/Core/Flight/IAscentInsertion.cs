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
        /// One step (<paramref name="context"/>): starts the burn on the first step with thrust, then runs the corrector
        /// (re-converging after each ignition), holds the last solution through staging gaps and below the freeze time, and
        /// once frozen places the cut-off inside the step so that the step's share and the engines' spool-down give the v_go along
        /// the thrust (<see cref="Propulsion.ICutOffForecast"/> at <paramref name="throttle"/>) — or cuts at once if v_go points
        /// behind the thrust (overshoot). <paramref name="thrustAcceleration"/> is the thrust acceleration now (0 in a gap). It gives
        /// up (<see cref="InsertionStep.Verdict"/>) when unconverged <see cref="GuidanceTuning.ConvergenceTimeout"/> after the
        /// hand-over or an ignition, or when the stages' capacity is short of the converged |v_go|.
        /// </summary>
        InsertionStep Step(IVehicleReader vehicle, AscentParameters parameters, in PoweredGuidanceMemory memory, in Simulation.StepContext context,
            double throttle, double thrustAcceleration);

        /// <summary>
        /// The target plane from the launch site now (<paramref name="time"/>): the unit normal of the plane through the body's
        /// centre and the vehicle's position heading along the inertial launch azimuth (<see cref="LaunchAzimuth"/>; due east gives
        /// inclination = latitude). The ascent takes it at lift-off and carries it in <see cref="PoweredGuidanceMemory.PlaneNormal"/>;
        /// the burn then flies to that plane instead of freezing r × v at the hand-over.
        /// </summary>
        Math.Vector3d LaunchPlane(IVehicleReader vehicle, AscentParameters parameters, double time);
    }
}
