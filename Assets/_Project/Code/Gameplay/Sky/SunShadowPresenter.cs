using Spatium.Core.Bodies;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// How far the Sun's shadows reach and where their cascades split (split out of <see cref="SkyPresenter"/>, Sprint 5 T10): the range
    /// grows with altitude (<see cref="SkySettings"/>), the first two cascades hold the vehicle — or, while a viewpoint asks for it
    /// (<see cref="IShadowFocus"/>: the cockpit), the cabin round the eye.
    /// </summary>
    public sealed class SunShadowPresenter : IFramePresenter
    {
        readonly ISkyRenderer _sky;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly SkySettings _settings;
        readonly IShadowFocus _focus;

        public SunShadowPresenter(ISkyRenderer sky, IFloatingOrigin origin, ISolarSystem solarSystem, SkySettings settings, IShadowFocus focus)
        {
            _sky = sky;
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _settings = settings;
            _focus = focus;
        }

        public void Present(float frameSeconds)
        {
            double altitude = _origin.Position.Magnitude - _bodies.Get(_origin.Body).Radius;
            double range = System.Math.Min(_settings.MaxShadowRange, System.Math.Max(0.0, altitude) * _settings.ShadowRangePerAltitude);
            bool close = _focus.Active;
            _sky.SetShadowRange((float)range, (float)(close ? _focus.FirstCascade : _settings.FirstShadowCascade),
                (float)(close ? _focus.SecondCascade : _settings.SecondShadowCascade));
        }
    }
}
