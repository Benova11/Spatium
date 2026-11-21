using System.Collections.Generic;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Builds <see cref="ILandingHudModel"/> once per frame, after <see cref="FlightHudModel"/>: Core's surface, touchdown, gear and site
    /// read-outs for the active vehicle, graded by <see cref="SurfaceColumnRules"/> with the HUD's tunables. Allocation-free in steady
    /// state (the leg list grows to the vehicle's leg count once).
    /// </summary>
    public sealed class LandingHudModel : IFramePresenter, ILandingHudModel
    {
        /// <summary>Below this horizontal surface speed the heading has no direction, m/s.</summary>
        const double MinimumHeadingSpeed = 1.0;

        /// <summary>The site read-outs (terrain sampling, the next pass) are refreshed this often, s of frame time.</summary>
        const float SiteInterval = 0.25f;

        readonly IUniverseReader _universe;
        readonly IFlightHudModel _hud;
        readonly LandingSources _sources;
        readonly HudSettings _settings;
        readonly List<LegReadout> _legs = new List<LegReadout>(8);

        VehicleId _vehicle;
        TouchdownReport _lastReport;
        float _siteAge = float.PositiveInfinity;

        public LandingHudModel(IUniverseReader universe, IFlightHudModel hud, LandingSources sources, HudSettings settings)
        {
            _universe = universe;
            _hud = hud;
            _sources = sources;
            _settings = settings;
            Clear();
        }

        public bool SurfaceColumn { get; private set; }
        public double RadarAltitude { get; private set; }
        public bool RadarPrimary { get; private set; }
        public double VerticalSpeed { get; private set; }
        public bool DescentRateCaution { get; private set; }
        public double HorizontalSpeed { get; private set; }
        public double TimeToImpact { get; private set; }
        public double ImpactSpeed { get; private set; }
        public bool StopShown { get; private set; }
        public double StopHeight { get; private set; }
        public double StopFraction { get; private set; }
        public ReadoutLevel StopLevel { get; private set; }
        public double IgnitionIn { get; private set; }
        public bool CrossPointer { get; private set; }
        public double ForwardSpeed { get; private set; }
        public double LateralSpeed { get; private set; }
        public double CrossPointerScale => _settings.CrossPointerFullScale;
        public double HoverTime { get; private set; }
        public bool CannotHover { get; private set; }
        public IReadOnlyList<LegReadout> Legs => _legs;
        public LegState LegsSummary { get; private set; }
        public double LegsSecondsLeft { get; private set; }
        public bool Contact { get; private set; }
        public bool Landed { get; private set; }
        public bool Tipping { get; private set; }
        public double Tilt { get; private set; }
        public double TipAngleLimit { get; private set; }
        public TouchdownReport Touchdown { get; private set; }
        public int TouchdownSerial { get; private set; }
        public TouchdownMessage TouchdownMessage { get; private set; }
        public bool HasSite { get; private set; }
        public SiteReadout Site { get; private set; }
        public double SiteSunAtArrival { get; private set; }
        public ReadoutLevel SiteSlopeLevel { get; private set; }
        public Vector3d SurfaceHeading { get; private set; }
        public ProgramPhase DescentPhase { get; private set; }

        public void Present(float frameSeconds)
        {
            if (!_hud.HasVehicle || _hud.VehicleLost || !_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                Clear();
                return;
            }

            if (vehicle.Id != _vehicle)
            {
                _vehicle = vehicle.Id;
                _siteAge = float.PositiveInfinity;
                // A report from before this vehicle had focus is shown, not announced.
                _sources.Touchdowns.TryGetLastTouchdown(vehicle.Id, out _lastReport);
                Touchdown = _lastReport;
                TouchdownMessage = _lastReport != null ? TouchdownMessages.Select(_lastReport, _sources.Limits) : default;
            }

            ProgramStatus program = _hud.Program;
            bool running = program.State == ProgramState.Armed || program.State == ProgramState.Active || program.State == ProgramState.Hold;
            DescentPhase = running && program.Program == FlightProgramId.Descent ? program.Phase : ProgramPhase.None;
            ReadLegs(vehicle);
            ReadSurface(vehicle);
            ReadTouchdown(vehicle);
            ReadSite(vehicle, frameSeconds);
        }

        void ReadSurface(IVehicleReader vehicle)
        {
            double ceiling = _sources.Bodies.Get(vehicle.ReferenceBody).SurfaceFrameCeiling;
            SurfaceColumn = SurfaceColumnRules.ShowsColumn(_hud.AtmosphereHeight, _hud.Altitude, ceiling, DescentPhase != ProgramPhase.None);
            Landed = vehicle.Situation == Situation.Landed;
            if (!_sources.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface))
            {
                ClearSurface();
                return;
            }

            RadarAltitude = surface.RadarAltitude;
            RadarPrimary = SurfaceColumn && SurfaceColumnRules.RadarPrimary(RadarAltitude, _settings.RadarPrimaryAltitude);
            VerticalSpeed = surface.VerticalSpeed;
            HorizontalSpeed = surface.HorizontalSpeed;
            TimeToImpact = Landed || double.IsInfinity(surface.TimeToImpact) ? double.NaN : surface.TimeToImpact;
            // Ballistic speed at the terrain: v_z' = √(v_z² + 2gh) with the local g = μ/r², the horizontal speed kept.
            double r = vehicle.Position.Magnitude;
            double g = _sources.Bodies.Get(vehicle.ReferenceBody).GravitationalParameter / (r * r);
            double sink = System.Math.Sqrt(VerticalSpeed * VerticalSpeed + 2 * g * System.Math.Max(0, RadarAltitude));
            ImpactSpeed = double.IsNaN(TimeToImpact) ? double.NaN : System.Math.Sqrt(sink * sink + HorizontalSpeed * HorizontalSpeed);
            DescentRateCaution = SurfaceColumn && !Landed
                && SurfaceColumnRules.DescentRateCaution(VerticalSpeed, RadarAltitude, _settings.CrossPointerBelow, _settings.DescentRateSeconds);

            // On the ground (a pad or the hull touching) there is nothing left to stop.
            StopShown = SurfaceColumn && !Landed && !Contact && SurfaceColumnRules.StopShown(surface.StopHeight);
            StopHeight = StopShown ? surface.StopHeight : double.NaN;
            StopFraction = StopShown ? SurfaceColumnRules.StopFraction(StopHeight, RadarAltitude) : double.NaN;
            StopLevel = StopShown ? SurfaceColumnRules.StopLevel(StopFraction, _settings.StopCaution, _settings.StopWarning) : ReadoutLevel.None;
            IgnitionIn = StopShown && SurfaceColumnRules.IgnitionShown(surface.IgnitionLatest, TimeToImpact, _hud.Thrust > 0)
                ? surface.IgnitionLatest
                : double.NaN;

            CrossPointer = SurfaceColumn && !Landed && SurfaceColumnRules.CrossPointer(RadarAltitude, _settings.CrossPointerBelow);
            ForwardSpeed = surface.ForwardSpeed;
            LateralSpeed = surface.LateralSpeed;
            // Hover applies in flight; landed with the engine off it is not news.
            CannotHover = !Landed && surface.HoverThrottle > 1;
            HoverTime = CannotHover || Landed ? double.NaN : surface.HoverTime;

            // The live tip check (brief §D read-out): TipAngle is how much further it may lean; negative = past the edge.
            Vector3d up = vehicle.Position.Normalized;
            Tilt = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), up);
            TipAngleLimit = double.IsNaN(surface.TipAngle) ? double.NaN : Tilt + surface.TipAngle;
            Tipping = !double.IsNaN(surface.TipAngle) && surface.TipAngle < 0;

            Vector3d relative = vehicle.Velocity - _sources.Frames.RotationVelocityAt(vehicle.ReferenceBody, vehicle.Position);
            Vector3d horizontal = relative - up * Vector3d.Dot(relative, up);
            SurfaceHeading = horizontal.Magnitude > MinimumHeadingSpeed ? horizontal.Normalized : Vector3d.Zero;
        }

        void ReadLegs(IVehicleReader vehicle)
        {
            _legs.Clear();
            LegsSummary = LegState.Stowed;
            LegsSecondsLeft = 0;
            bool hasContact = _sources.Touchdowns.TryGetContact(vehicle.Id, out IGroundContactReader contact);
            double now = _universe.Time;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                IPartReader part = vehicle.Parts[i];
                if (!_sources.Gear.TryGetLeg(part, out LandingLegModuleDefinition definition, out ILandingLegModuleReader leg))
                {
                    continue;
                }

                double extension = _sources.Gear.Extension(definition, leg, now);
                bool down = _sources.Gear.IsDown(definition, leg, now);
                bool loaded = false, bottomed = false;
                for (int c = 0; hasContact && c < contact.Count; c++)
                {
                    ContactPointLoad point = contact[c];
                    if (point.PartInstanceId == part.InstanceId && point.NormalLoad > 0)
                    {
                        loaded = true;
                        bottomed |= point.Bottomed;
                    }
                }

                LegState state = LegStateRule.Of(leg.Target, extension, down, loaded, bottomed);
                double left = state == LegState.Deploying ? (1 - extension) * definition.DeployTime
                    : state == LegState.Stowing ? extension * definition.DeployTime
                    : 0;
                _legs.Add(new LegReadout(state, left, extension, System.Math.Atan2(part.Position.Y, part.Position.X)));
                LegsSummary = state > LegsSummary ? state : LegsSummary;
                LegsSecondsLeft = System.Math.Max(LegsSecondsLeft, left);
            }

            Contact = hasContact && (contact.Touching || contact.Count > 0);
        }

        void ReadTouchdown(IVehicleReader vehicle)
        {
            if (!_sources.Touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report) || ReferenceEquals(report, _lastReport))
            {
                return;
            }

            _lastReport = report;
            Touchdown = report;
            TouchdownMessage = TouchdownMessages.Select(report, _sources.Limits);
            TouchdownSerial++;
        }

        void ReadSite(IVehicleReader vehicle, float frameSeconds)
        {
            _siteAge += frameSeconds;
            if (_siteAge < SiteInterval)
            {
                return;
            }

            _siteAge = 0;
            HasSite = _sources.Sites.TryGetTarget(vehicle.Id, out SiteReadout site);
            Site = site;
            if (!HasSite)
            {
                SiteSunAtArrival = double.NaN;
                SiteSlopeLevel = ReadoutLevel.None;
                return;
            }

            SiteSlopeLevel = SurfaceColumnRules.SlopeLevel(site.Slope, _settings.SlopeCaution, _sources.Limits.MaxSlope);
            SiteSunAtArrival = double.IsNaN(site.TimeNextPass) ? double.NaN
                : _sources.Sites.SunElevation(vehicle.ReferenceBody, site.Latitude, site.Longitude, site.TimeNextPass);
        }

        void ClearSurface()
        {
            RadarPrimary = StopShown = CrossPointer = CannotHover = DescentRateCaution = Tipping = false;
            RadarAltitude = VerticalSpeed = HorizontalSpeed = TimeToImpact = ImpactSpeed = StopHeight = StopFraction = IgnitionIn = double.NaN;
            ForwardSpeed = LateralSpeed = HoverTime = Tilt = TipAngleLimit = double.NaN;
            StopLevel = ReadoutLevel.None;
            SurfaceHeading = Vector3d.Zero;
        }

        void Clear()
        {
            SurfaceColumn = Landed = Contact = HasSite = false;
            DescentPhase = ProgramPhase.None;
            ClearSurface();
            _legs.Clear();
            LegsSummary = LegState.Stowed;
            LegsSecondsLeft = 0;
            SiteSunAtArrival = double.NaN;
            SiteSlopeLevel = ReadoutLevel.None;
        }
    }
}
