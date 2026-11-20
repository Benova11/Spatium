using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// Forecasts a vehicle's engine cut-off by the rules Propulsion applies (the spool rule <see cref="EnginePerformance.Spooled"/>,
    /// the cut step <see cref="EnginePerformance.CutStepMeanThrottle"/>, thrust and flow, the step's mean mass integration divides
    /// by) and places the cut inside the coming step so that the Δv still to come — the step's share and the whole spool-down —
    /// is the amount wanted (brief §B). A guidance program asks it every step of a burn. Pure query; allocation-free; the tanks
    /// are assumed to last through the tail.
    /// </summary>
    public interface ICutOffForecast
    {
        /// <summary>
        /// Where to cut <paramref name="vehicle"/>'s engines, commanded at <paramref name="throttle"/> over the step of
        /// <paramref name="dt"/> from <paramref name="time"/>, so that <paramref name="wanted"/> m/s along the thrust are still to
        /// come; "not in this step" for an unknown vehicle.
        /// </summary>
        CutOffPlan Plan(VehicleId vehicle, double throttle, double time, double dt, double wanted);
    }
}
