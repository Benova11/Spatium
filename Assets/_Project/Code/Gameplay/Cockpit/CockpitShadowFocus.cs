using Spatium.Gameplay.Sky;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>While the interior is on screen the Sun's nearest shadow cascades hold the cabin (<see cref="CockpitSettings"/>).</summary>
    public sealed class CockpitShadowFocus : IShadowFocus
    {
        readonly ICockpitInterior _interior;
        readonly CockpitSettings _settings;

        public CockpitShadowFocus(ICockpitInterior interior, CockpitSettings settings)
        {
            _interior = interior;
            _settings = settings;
        }

        public bool Active => _interior.Shown;

        public double FirstCascade => _settings.ShadowFirstCascade;

        public double SecondCascade => _settings.ShadowSecondCascade;
    }
}
