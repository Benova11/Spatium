using Spatium.Core.Math;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The pad's floodlights (Sprint 6 T2): on as the Sun sets at the site — off above <see cref="LaunchLookSettings.FloodlightsOnElevation"/>,
    /// full below <see cref="LaunchLookSettings.FloodlightsFullElevation"/> — on the site's lights and, as one soft source at the pad, on
    /// the smoke and steam (<see cref="IEffectLighting.SetSiteLight"/>). After the site is posed in the frame.
    /// </summary>
    public sealed class PadLightsPresenter : IFramePresenter, IPadFloodlights
    {
        readonly ILaunchSiteFrame _site;
        readonly IFloatingOrigin _origin;
        readonly IFocusSunlight _sun;
        readonly LaunchSiteView _view;
        readonly LaunchLookSettings _settings;
        readonly IEffectLighting _effects;

        public PadLightsPresenter(ILaunchSiteFrame site, IFloatingOrigin origin, IFocusSunlight sun, LaunchSiteView view, LaunchLookSettings settings,
            IEffectLighting effects)
        {
            _site = site;
            _origin = origin;
            _sun = sun;
            _view = view;
            _settings = settings;
            _effects = effects;
        }

        public float Level { get; private set; }

        public double FocusDistance { get; private set; } = double.PositiveInfinity;

        public void Present(float frameSeconds)
        {
            SurfaceSiteFrame frame = _site.FrameAt(_origin.Time);
            Vector3d offset = _origin.OffsetTo(_site.Body, frame.Position);
            FocusDistance = offset.Magnitude;
            double elevation = System.Math.Asin(MathD.Clamp(Vector3d.Dot(_sun.ToSun, frame.Up), -1.0, 1.0)) * MathD.RadiansToDegrees;
            double span = _settings.FloodlightsOnElevation - _settings.FloodlightsFullElevation;
            Level = (float)MathD.Clamp01((_settings.FloodlightsOnElevation - elevation) / System.Math.Max(span, 1e-3));
            _view.SetFloodlights(Level);
            _effects.SetSiteLight(SceneSpace.ToScene(offset), Level * _settings.FloodlightIlluminance);
        }
    }
}
