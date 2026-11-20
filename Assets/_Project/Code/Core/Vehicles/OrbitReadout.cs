using Spatium.Core.Bodies;

namespace Spatium.Core.Vehicles
{
    /// <summary>Everything orbit- and surface-relative a HUD or a guidance program reads about one vehicle at one instant.</summary>
    public readonly struct OrbitReadout
    {
        public OrbitReadout(
            BodyId referenceBody,
            OrbitShape orbit,
            LocalFlightReadout local,
            VehicleFrameDirections orbitalDirections,
            VehicleFrameDirections surfaceDirections)
        {
            ReferenceBody = referenceBody;
            Orbit = orbit;
            Local = local;
            OrbitalDirections = orbitalDirections;
            SurfaceDirections = surfaceDirections;
        }

        public BodyId ReferenceBody { get; }
        public OrbitShape Orbit { get; }
        public LocalFlightReadout Local { get; }

        /// <summary>From the inertial (orbital) velocity.</summary>
        public VehicleFrameDirections OrbitalDirections { get; }

        /// <summary>From the velocity relative to the rotating surface.</summary>
        public VehicleFrameDirections SurfaceDirections { get; }
    }
}
