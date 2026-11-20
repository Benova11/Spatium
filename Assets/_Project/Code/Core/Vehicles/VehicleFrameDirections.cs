using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The manoeuvre basis (prograde, normal, radial-out; <c>ManoeuvreBasis</c>) expressed as unit vectors in the
    /// <b>vehicle frame</b> — what the attitude indicator draws.
    /// </summary>
    public readonly struct VehicleFrameDirections
    {
        public VehicleFrameDirections(Vector3d prograde, Vector3d normal, Vector3d radial)
        {
            Prograde = prograde;
            Normal = normal;
            Radial = radial;
        }

        public Vector3d Prograde { get; }
        public Vector3d Normal { get; }
        public Vector3d Radial { get; }
    }
}
