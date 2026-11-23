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

        /// <summary>
        /// The RETURN row (UX §5.1, gate S10): shown while landed with a lift-off offered. TEI from lift-off now (Core's window), m/s.
        /// </summary>
        bool ReturnShown { get; }

        /// <summary>TEI Δv for a lift-off now (the window's estimate), m/s.</summary>
        double ReturnTei { get; }

        /// <summary>The ascent's budget line, m/s.</summary>
        double ReturnAscent { get; }

        /// <summary>What the stages the lift-off lights and after have (the stage stack's rows from the ignition on), m/s.</summary>
        double ReturnHave { get; }

        /// <summary>Ascent + TEI less what they have when positive (<c>SHORT 312 m/s</c>); 0 when it closes (<c>OK</c>), m/s.</summary>
        double ReturnShortfall { get; }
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
        readonly IFlightHudModel _hud;
        readonly Spatium.Core.Planning.ReturnBudget _budget;
        readonly SurfaceLaunchSample[] _samples = new SurfaceLaunchSample[Samples];
        float _age = float.PositiveInfinity;

        public SurfaceWindowModel(IUniverseReader universe, ILandingHudModel landing, ISurfaceLaunchWindow window, HudSettings settings,
            IFlightHudModel hud, Spatium.Core.Planning.ReturnBudget budget)
        {
            _hud = hud;
            _budget = budget;
            _universe = universe;
            _landing = landing;
            _window = window;
            _settings = settings;
        }

        public bool Shown { get; private set; }
        public bool Flat { get; private set; }
        public SurfaceLaunchWindowReadout Window { get; private set; }
        public double TimeToBest => Window.Best.LiftOffTime - _universe.Time;
        public bool ReturnShown { get; private set; }
        public double ReturnTei => Window.Now.TeiDeltaV;
        public double ReturnAscent => _budget.Ascent;
        public double ReturnHave { get; private set; } = double.NaN;
        public double ReturnShortfall { get; private set; } = double.NaN;

        public void Present(float frameSeconds)
        {
            bool landed = _landing.HasStay && _landing.StayParentName.Length > 0 && _universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            if (!landed)
            {
                Shown = ReturnShown = false;
                _age = float.PositiveInfinity;
                return;
            }

            ReadReturn();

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

        /// <summary>
        /// The stranded check before lift-off: what the lift-off's stages have (the rows from the stage it ignites on — the stage stack has
        /// already dropped what it leaves) against the ascent line plus TEI now.
        /// </summary>
        void ReadReturn()
        {
            Spatium.Core.Flight.StagingNext next = _hud.Staging;
            ReturnShown = Shown && next.Kind == Spatium.Core.Flight.StagingKind.LiftOff && next.IgniteStage >= 0 && _budget.Ascent > 0;
            if (!ReturnShown)
            {
                return;
            }

            double have = 0;
            System.Collections.Generic.IReadOnlyList<HudStage> stages = _hud.Stages;
            for (int i = 0; i < stages.Count; i++)
            {
                have += stages[i].Activation >= next.IgniteStage && !double.IsInfinity(stages[i].DeltaV) ? stages[i].DeltaV : 0;
            }

            ReturnHave = have;
            ReturnShortfall = System.Math.Max(0.0, _budget.Ascent + ReturnTei - have);
        }
    }
}
