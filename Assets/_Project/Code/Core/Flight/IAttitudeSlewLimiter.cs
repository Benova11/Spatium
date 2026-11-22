using Spatium.Core.Math;
using Spatium.Core.Simulation;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Shapes a commanded nose direction so it turns at a bounded rate and angular acceleration (<see cref="SlewProfile"/>) —
    /// the one place every attitude command is limited, whichever program or mode issued it.
    /// </summary>
    public interface IAttitudeSlewLimiter
    {
        /// <summary>
        /// The command one step on from <paramref name="previous"/>, toward <paramref name="target"/> (unit, inertial). A command
        /// not continued from the step before starts at <paramref name="nose"/> turning with the nose's rate
        /// (<paramref name="angularVelocity"/>, inertial), so a take-over never jumps.
        /// </summary>
        SlewCommand Step(in SlewCommand previous, Vector3d nose, Vector3d angularVelocity, Vector3d target, in SlewProfile profile, in StepContext context);
    }
}
