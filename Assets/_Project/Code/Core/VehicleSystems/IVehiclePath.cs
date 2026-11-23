using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// A trajectory sampler r(t) over one advance (M6 brief §1 step 4: the shadow and occultation searches take a sampler, not Kepler
    /// elements, so an n-body model needs no consumer branching): the vehicle's centre of mass in <see cref="Body"/>'s BCI frame.
    /// </summary>
    public interface IVehiclePath
    {
        BodyId Body { get; }

        /// <summary>Position at <paramref name="time"/>, m, BCI of <see cref="Body"/>.</summary>
        Vector3d PositionAt(double time);

        /// <summary>A sample step that resolves the path's geometry (≈ 1/<paramref name="samplesPerRevolution"/> of a revolution), s.</summary>
        double SampleStep(int samplesPerRevolution);
    }
}
