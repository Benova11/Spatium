using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The one service that changes a vehicle's reference body (spec §3–4): it asks <c>IGravityModel</c> where the body's
    /// region ends and re-expresses the state there (position and velocity continuous), publishing
    /// <see cref="ReferenceBodyChanged"/>. Used per step for off-rails vehicles and inside every analytic coast.
    /// </summary>
    public interface IReferenceFrameHandoff
    {
        /// <summary>Re-expresses an integrated vehicle whose state at <paramref name="time"/> has left its reference body's region.</summary>
        void Update(VehicleState vehicle, double time);

        /// <summary>
        /// Advances an on-rails vehicle analytically from <paramref name="time"/> by <paramref name="dt"/>, crossing any
        /// reference changes on the way, and turns it (see <see cref="IRailsHandoff"/> for the attitude rule). Records the
        /// step-start pose as the previous one for render interpolation.
        /// </summary>
        void Coast(VehicleState vehicle, double time, double dt);
    }
}
