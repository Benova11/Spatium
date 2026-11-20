using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// Ground v0: every body is a sphere at a constant height above its reference radius (0 for a body not listed),
    /// except within <c>padRadius</c> metres (great-circle) of a launch site, where the ground is the pad at the site's
    /// own altitude (<see cref="SurfaceKind.Pad"/>). Sites are searched in list order (deterministic).
    /// </summary>
    public sealed class SphericalTerrain : ITerrainModel
    {
        readonly IBodyCatalog _catalog;
        readonly Dictionary<BodyId, double> _heights = new Dictionary<BodyId, double>();
        readonly ILaunchSite[] _pads;
        readonly double _padRadius;

        public SphericalTerrain(IBodyCatalog catalog, IReadOnlyList<BodySurfaceHeight> heights, IReadOnlyList<ILaunchSite> pads, double padRadius)
        {
            if (!(padRadius >= 0)) throw new ArgumentOutOfRangeException(nameof(padRadius));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            for (int i = 0; heights != null && i < heights.Count; i++)
            {
                _heights[heights[i].Body] = heights[i].Height;
            }

            _pads = new ILaunchSite[pads?.Count ?? 0];
            for (int i = 0; i < _pads.Length; i++)
            {
                _pads[i] = pads[i];
            }

            _padRadius = padRadius;
        }

        public double HeightAt(BodyId body, GeodeticCoordinate where) =>
            TryFindPad(body, where, out ILaunchSite pad) ? pad.Location.Altitude : BaseHeight(body);

        public SurfaceKind KindAt(BodyId body, GeodeticCoordinate where) =>
            TryFindPad(body, where, out _) ? SurfaceKind.Pad : SurfaceKind.Land;

        public double MaxHeight(BodyId body)
        {
            double max = BaseHeight(body);
            for (int i = 0; i < _pads.Length; i++)
            {
                if (_pads[i].Body == body && _pads[i].Location.Altitude > max)
                {
                    max = _pads[i].Location.Altitude;
                }
            }

            return max;
        }

        /// <summary>The base height, or a pad's altitude if a pad within the pad radius of the band is higher (pads are points: a pad counts when its latitude ± its radius's angle meets the band).</summary>
        public double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude)
        {
            double max = BaseHeight(body);
            for (int i = 0; i < _pads.Length; i++)
            {
                ILaunchSite pad = _pads[i];
                if (pad.Body != body || !(pad.Location.Altitude > max))
                {
                    continue;
                }

                double reach = _padRadius / _catalog.Get(body).Radius;
                if (pad.Location.Latitude + reach >= minLatitude && pad.Location.Latitude - reach <= maxLatitude)
                {
                    max = pad.Location.Altitude;
                }
            }

            return max;
        }

        double BaseHeight(BodyId body) => _heights.TryGetValue(body, out double height) ? height : 0.0;

        bool TryFindPad(BodyId body, GeodeticCoordinate where, out ILaunchSite pad)
        {
            for (int i = 0; i < _pads.Length; i++)
            {
                if (_pads[i].Body == body && CentralAngle(_pads[i].Location, where) * _catalog.Get(body).Radius <= _padRadius)
                {
                    pad = _pads[i];
                    return true;
                }
            }

            pad = null;
            return false;
        }

        /// <summary>Great-circle angle between two places (haversine; well conditioned for short distances).</summary>
        static double CentralAngle(GeodeticCoordinate a, GeodeticCoordinate b)
        {
            double sinLat = System.Math.Sin(0.5 * (b.Latitude - a.Latitude));
            double sinLon = System.Math.Sin(0.5 * MathD.WrapPi(b.Longitude - a.Longitude));
            double h = sinLat * sinLat + System.Math.Cos(a.Latitude) * System.Math.Cos(b.Latitude) * sinLon * sinLon;
            return 2.0 * System.Math.Asin(System.Math.Min(1.0, System.Math.Sqrt(h)));
        }
    }
}
