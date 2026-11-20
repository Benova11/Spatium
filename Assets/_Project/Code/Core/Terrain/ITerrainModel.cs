using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The analytic ground of every body (spec §2, ADR-0020; M4 brief §E): a pure, deterministic, allocation-free function of
    /// body and body-fixed coordinates. The contact phase, the rails floor, the read-outs and the rendered terrain all read the
    /// same function. Heights are above the body's reference radius (the Moon's is the IAU/LOLA datum, 1,737.4 km).
    /// </summary>
    public interface ITerrainModel
    {
        /// <summary>Ground height above the body's reference radius at <paramref name="where"/> (its altitude is ignored), m. C¹ in latitude and longitude.</summary>
        double HeightAt(BodyId body, GeodeticCoordinate where);

        /// <summary>
        /// The outward unit normal of the ground at <paramref name="where"/>, <b>body-fixed axes</b> (rotate with
        /// <see cref="IBodyFrames.BodyFixedToInertial"/>). From the analytic gradient of <see cref="HeightAt"/>, so it is continuous.
        /// </summary>
        Vector3d NormalAt(BodyId body, GeodeticCoordinate where);

        /// <summary>The kind of surface at <paramref name="where"/>.</summary>
        SurfaceKind KindAt(BodyId body, GeodeticCoordinate where);

        /// <summary>The highest ground anywhere on the body, m above the reference radius (an upper bound; never below the true maximum).</summary>
        double MaxHeight(BodyId body);

        /// <summary>
        /// The highest ground between latitudes <paramref name="minLatitude"/> and <paramref name="maxLatitude"/> (rad, all
        /// longitudes), m above the reference radius; never below the true maximum there (a conservative bound is allowed,
        /// e.g. a per-degree table). The brief §E <c>ITerrainModel</c> v1 member, added by Sprint 4 T2 for the rails floor and
        /// the impact search (Blocker 2); `sprint4/t3-terrain-contact` implements it for the real terrain.
        /// </summary>
        double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude);
    }
}
