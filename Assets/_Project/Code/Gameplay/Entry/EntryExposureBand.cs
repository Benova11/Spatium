using Spatium.Gameplay.Sky;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// The camera operator's say while the entry plasma glows: it stops down so the brightest shock layer drawn sits at the settings'
    /// pre-tonemap value (EV100 = log2(L / (1.2·target)), HDRP's fixed exposure) — bright and blooming, not a clipped blob — and never
    /// opens up further (no upper bound). On the night side the glow then lights the capsule and its trail; on the day side the sunlit
    /// world darkens a little round it, as a camera's would.
    /// </summary>
    public sealed class EntryExposureBand : IExposureBand
    {
        readonly IEntryGlow _glow;
        readonly EntryEffectsSettings _settings;

        public EntryExposureBand(IEntryGlow glow, EntryEffectsSettings settings)
        {
            _glow = glow;
            _settings = settings;
        }

        public bool Active => _glow.BrightestShock > 0f;

        public double Min => System.Math.Log(System.Math.Max(1e-3, _glow.BrightestShock) / (1.2 * _settings.ExposureTarget), 2.0);

        public double Max => double.PositiveInfinity;
    }
}
