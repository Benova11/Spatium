using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one home of the landing-site read-outs (UX §7.4, §12 "Site"): terrain elevation and slope over the lander's footprint,
    /// the Sun's elevation now and at any time (the body catalog's root is the Sun; its direction comes from the ephemeris), and,
    /// against a vehicle, range, bearing and the crossrange of its next pass. Pure queries; allocation-free.
    /// </summary>
    public interface ILandingSiteReadouts
    {
        /// <summary>The read-outs of the site (<paramref name="latitude"/>, <paramref name="longitude"/>, rad) on <paramref name="body"/> at <paramref name="time"/>, against <paramref name="vehicle"/> (none: the vehicle rows are NaN).</summary>
        SiteReadout At(BodyId body, double latitude, double longitude, VehicleId vehicle, double time);

        /// <summary>The read-outs of <paramref name="vehicle"/>'s target site now; false when its target is not a site.</summary>
        bool TryGetTarget(VehicleId vehicle, out SiteReadout readout);

        /// <summary>The Sun's elevation above the site's horizon at <paramref name="time"/>, rad (UX §7.4 "Sun 9° now, 21° in 1d").</summary>
        double SunElevation(BodyId body, double latitude, double longitude, double time);

        /// <summary>The Sun's azimuth over the site at <paramref name="time"/>, rad from north through east in [0, 2π) (the site's east-north-up frame).</summary>
        double SunAzimuth(BodyId body, double latitude, double longitude, double time);
    }
}
