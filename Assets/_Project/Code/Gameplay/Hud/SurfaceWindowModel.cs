using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The SURFACE block's LIFT-OFF row (UX return-and-entry §5.2): Core's lunar ascent window (<see cref="ISurfaceLaunchWindow"/>, lift-off
    /// now and every hour for 48 h) for the site the vehicle stands on — flat (one line: the plane to the Moon's orbit) when the TEI Δv spreads
    /// less than the HUD's threshold over the window, else the best lift-off and its TEI against now. Re-sampled every few seconds while
    /// landed on a body with a parent (the sampling is not per frame).
    /// </summary>
    public interface ISurfaceWindowModel
    {
        bool Shown { get; }

        /// <summary>The TEI Δv varies less than the threshold over the window: any lift-off time will do.</summary>
        bool Flat { get; }

        SurfaceLaunchWindowReadout Window { get; }

        /// <summary>Seconds to the best lift-off.</summary>
        double TimeToBest { get; }
    }

    /// <inheritdoc cref="ISurfaceWindowModel"/>
    public sealed class SurfaceWindowModel : ISurfaceWindowModel, IFramePresenter
    {
        const int Samples = 48;
        const double Step = 3600.0;
        const float Refresh = 5f;

        readonly IUniverseReader _universe;
        readonly ILandingHudModel _landing;
        readonly ISurfaceLaunchWindow _window;
        readonly HudSettings _settings;
        readonly SurfaceLaunchSample[] _samples = new SurfaceLaunchSample[Samples];
        float _age = float.PositiveInfinity;

        public SurfaceWindowModel(IUniverseReader universe, ILandingHudModel landing, ISurfaceLaunchWindow window, HudSettings settings)
        {
            _universe = universe;
            _landing = landing;
            _window = window;
            _settings = settings;
        }

        public bool Shown { get; private set; }
        public bool Flat { get; private set; }
        public SurfaceLaunchWindowReadout Window { get; private set; }
        public double TimeToBest => Window.Best.LiftOffTime - _universe.Time;

        public void Present(float frameSeconds)
        {
            bool landed = _landing.HasStay && _landing.StayParentName.Length > 0 && _universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            if (!landed)
            {
                Shown = false;
                _age = float.PositiveInfinity;
                return;
            }

            _age += frameSeconds;
            if (_age < Refresh)
            {
                return;
            }

            _age = 0f;
            _universe.TryGetActiveVehicle(out vehicle);
            var site = new GeodeticCoordinate(_landing.Stay.Latitude, _landing.Stay.Longitude, 0);
            Window = _window.Sample(vehicle.ReferenceBody, site, _universe.Time, Step, _samples);
            double low = double.PositiveInfinity, high = double.NegativeInfinity;
            for (int i = 0; i < _samples.Length; i++)
            {
                low = System.Math.Min(low, _samples[i].TeiDeltaV);
                high = System.Math.Max(high, _samples[i].TeiDeltaV);
            }

            Flat = high - low < _settings.LiftOffFlatSpread;
            Shown = !double.IsNaN(Window.Now.TeiDeltaV);
        }
    }
}
