using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// Who on the ground can see an asset (the constellation screen's coverage): pure geometry over a spherical body — a ground point sees
    /// an asset when it stands at least a minimum elevation above the point's horizon. No terrain, no refraction, no link budget.
    /// </summary>
    public interface IAssetCoverage
    {
        /// <summary>
        /// The elevation of <paramref name="record"/> above the horizon of <paramref name="point"/> (on the record's body) at
        /// <paramref name="time"/>, rad: π/2 overhead, 0 on the horizon, negative below it.
        /// </summary>
        double ElevationOf(OrbitalAssetRecord record, GeodeticCoordinate point, double time);

        /// <summary>
        /// The fraction (0 … 1) of <paramref name="points"/> on <paramref name="body"/> with at least one of <paramref name="records"/> at or
        /// above <paramref name="minimumElevation"/> (rad) at <paramref name="time"/>. Records about another body are ignored; no points
        /// gives 0. No allocation: <paramref name="scratch"/> is the caller's, at least as long as <paramref name="records"/>, and is
        /// overwritten; the points' positions are kept in a buffer of the service's own, which grows only when a call brings more points
        /// than any before it (so one instance serves one caller at a time).
        /// </summary>
        double CoveredFraction(BodyId body, IReadOnlyList<OrbitalAssetRecord> records, IReadOnlyList<GeodeticCoordinate> points,
            double minimumElevation, double time, StateVector[] scratch);
    }
}
