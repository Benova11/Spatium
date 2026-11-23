using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The camera operator's say while the active vehicle's plumes burn bright (Sprint 6 T2): it stops down so the plume core lands at
    /// <see cref="LaunchLookSettings.PlumeExposureTarget"/> times the tonemapper's white (EV100 = log2(L / (1.2·target)), HDRP's fixed
    /// exposure) and never opens up further — at night the plume's own light then lights the vehicle, the tower and the cloud; in
    /// daylight the sunlit exposure is already darker than that, and nothing changes.
    /// </summary>
    public sealed class PlumeExposureBand : IExposureBand
    {
        readonly IPlumeGlow _glow;
        readonly LaunchLookSettings _settings;

        public PlumeExposureBand(IPlumeGlow glow, LaunchLookSettings settings)
        {
            _glow = glow;
            _settings = settings;
        }

        public bool Active => _glow.CoreLuminance > 1.0;

        public double Min => System.Math.Log(System.Math.Max(1.0, _glow.CoreLuminance) / (1.2 * _settings.PlumeExposureTarget), 2.0);

        public double Max => double.PositiveInfinity;
    }
}
