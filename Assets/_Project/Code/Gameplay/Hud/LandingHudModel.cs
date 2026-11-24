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
        readonly IUniverseReader _universe;
        readonly IFlightHudModel _hud;
        readonly LandingSources _sources;
        readonly HudSettings _settings;
        readonly List<LegReadout> _legs = new List<LegReadout>(8);

        VehicleId _vehicle;
        TouchdownReport _lastReport;
        float _siteAge = float.PositiveInfinity;
        int _restores;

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
        public double TimeToImpactShown { get; private set; }
        public double TouchdownIn { get; private set; }
        public double ImpactSpeed { get; private set; }
        public bool StopShown { get; private set; }
        public double StopHeight { get; private set; }
        public double StopFraction { get; private set; }
        public double StopClearance { get; private set; }
        public double StopImpactTime { get; private set; }
        public double StopImpactSpeed { get; private set; }
        public ReadoutLevel StopLevel { get; private set; }
        public bool PoweredTouchdown => StopShown && StopLevel != ReadoutLevel.Warning && _hud.Thrust > 0;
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
        public bool Ascending { get; private set; }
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

            if (vehicle.Id != _vehicle || _sources.Restores.RestoreCount != _restores)
            {
                _restores = _sources.Restores.RestoreCount;
                _vehicle = vehicle.Id;
                _siteAge = float.PositiveInfinity;
                // A report from before this vehicle had focus is shown, not announced.
                _sources.Touchdowns.TryGetLastTouchdown(vehicle.Id, out _lastReport);
                Touchdown = _lastReport;
                TouchdownMessage = _lastReport != null ? TouchdownMessages.Select(_lastReport, _sources.Limits) : default;
            }

            ProgramStatus program = _hud.Program;
            bool running = program.IsRunning;
            DescentPhase = running && program.Program == FlightProgramId.Descent ? program.Phase : ProgramPhase.None;
            TouchdownIn = DescentPhase != ProgramPhase.None ? DescentTimeToGo.Touchdown(in program, _sources.Descent) : double.NaN;
            Ascending = program.IsEngaged(FlightProgramId.SurfaceAscent) && vehicle.Situation != Situation.Landed;
            ReadLegs(vehicle);
            ReadSurface(vehicle);
            ReadTouchdown(vehicle);
            ReadSite(vehicle, frameSeconds);
        }

        public bool HasStay { get; private set; }
        public Spatium.Core.Contact.SurfaceStayReadout Stay { get; private set; }
        public string StayBodyName { get; private set; } = string.Empty;
        public string StayParentName { get; private set; } = string.Empty;

        /// <summary>The SURFACE block's read-out while landed (Core's surface stay); body names from the presentation catalog.</summary>
        void ReadStay(IVehicleReader vehicle)
        {
            Spatium.Core.Contact.SurfaceStayReadout readout = default;
            HasStay = Landed && _sources.Stay.TryGet(vehicle.Id, out readout);
            if (!HasStay)
            {
                return;
            }

            Stay = readout;
            StayBodyName = _sources.Bodies.Get(vehicle.ReferenceBody).DisplayName;
            StayParentName = readout.Parent.IsNone ? string.Empty : _sources.Bodies.Get(readout.Parent).DisplayName;
        }

        void ReadSurface(IVehicleReader vehicle)
        {
            double ceiling = _sources.Bodies.Get(vehicle.ReferenceBody).SurfaceFrameCeiling;
            SurfaceColumn = SurfaceColumnRules.ShowsColumn(_hud.AtmosphereHeight, _hud.Altitude, ceiling, DescentPhase != ProgramPhase.None);
            Landed = vehicle.Situation == Situation.Landed;
            ReadStay(vehicle);
            if (!_sources.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface))
            {
                ClearSurface();
                return;
            }

            RadarAltitude = surface.RadarAltitude;
            RadarPrimary = SurfaceColumn && SurfaceColumnRules.RadarPrimary(RadarAltitude, _settings.RadarPrimaryAltitude);
            VerticalSpeed = surface.VerticalSpeed;
            HorizontalSpeed = surface.HorizontalSpeed;
            // Core's figure is a flat-ground drop; on an orbit whose periapsis clears the datum there is no impact to show (S5 T5: the
            // lunar lift-off's cut-off at 15 km periapsis warned of one in 2m 21s).
            TimeToImpact = Landed || !_hud.Suborbital || double.IsInfinity(surface.TimeToImpact) ? double.NaN : surface.TimeToImpact;
            ImpactSpeed = double.IsNaN(TimeToImpact) ? double.NaN : surface.ImpactSpeed;
            TimeToImpactShown = SurfaceReadout.ShownTimeToImpact(TimeToImpact, _hud.Thrust > 0, VerticalSpeed);
            DescentRateCaution = SurfaceColumn && !Landed
                && SurfaceColumnRules.DescentRateCaution(VerticalSpeed, RadarAltitude, _settings.CrossPointerBelow, _settings.DescentRateSeconds);

            // On the ground (a pad or the hull touching) there is nothing left to stop.
            StopShown = SurfaceColumn && !Landed && !Contact && SurfaceColumnRules.StopShown(surface.StopHeight, VerticalSpeed, DescentPhase != ProgramPhase.None);
            StopHeight = StopShown ? surface.StopHeight : double.NaN;
            StopFraction = StopShown ? SurfaceColumnRules.StopFraction(StopHeight, RadarAltitude) : double.NaN;
            StopClearance = StopShown ? surface.StopClearance : double.NaN;
            bool followed = StopShown && !double.IsNaN(surface.StopGroundTime);
            StopImpactTime = followed ? surface.StopGroundTime : StopShown ? TimeToImpact : double.NaN;
            StopImpactSpeed = followed ? surface.StopGroundSpeed : StopShown ? ImpactSpeed : double.NaN;
            StopLevel = StopShown ? SurfaceColumnRules.StopLevel(StopFraction, _settings.StopCaution, _settings.StopWarning) : ReadoutLevel.None;
            IgnitionIn = StopShown && SurfaceColumnRules.IgnitionShown(surface.IgnitionLatest, TimeToImpact, _hud.Thrust > 0)
                ? surface.IgnitionLatest
                : double.NaN;

            CrossPointer = SurfaceColumn && !Landed && SurfaceColumnRules.CrossPointer(RadarAltitude, _settings.CrossPointerBelow);
            ForwardSpeed = surface.ForwardSpeed;
            LateralSpeed = surface.LateralSpeed;
            // Hover applies in flight; landed with the engine off it is not news.
            CannotHover = !Landed && surface.HoverThrottle > 1;
            // UX return-and-entry §16 (N8): HVR from APPROACH on — in ARMED and BRAKING the status line carries the Δv margin.
            bool beforeApproach = DescentPhase == ProgramPhase.DescentArmed || DescentPhase == ProgramPhase.DescentBraking;
            HoverTime = CannotHover || Landed || beforeApproach ? double.NaN : surface.HoverTime;

            // The live tip check (brief §D read-out): TipAngle is how much further it may lean; negative = past the edge.
            Tilt = surface.Tilt;
            TipAngleLimit = surface.RigidTipLimit;
            Tipping = !double.IsNaN(surface.TipAngle) && surface.TipAngle < 0;
            SurfaceHeading = surface.SurfaceHeading;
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
            if (_siteAge < _settings.SlowReadoutSeconds)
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
            RadarAltitude = VerticalSpeed = HorizontalSpeed = TimeToImpact = TimeToImpactShown = ImpactSpeed = StopHeight = StopFraction = StopClearance = StopImpactTime = StopImpactSpeed = IgnitionIn = double.NaN;
            ForwardSpeed = LateralSpeed = HoverTime = Tilt = TipAngleLimit = double.NaN;
            StopLevel = ReadoutLevel.None;
            SurfaceHeading = Vector3d.Zero;
        }

        void Clear()
        {
            SurfaceColumn = Landed = Ascending = Contact = HasSite = HasStay = false;
            DescentPhase = ProgramPhase.None;
            TouchdownIn = double.NaN;
            ClearSurface();
            _legs.Clear();
            LegsSummary = LegState.Stowed;
            LegsSecondsLeft = 0;
            SiteSunAtArrival = double.NaN;
            SiteSlopeLevel = ReadoutLevel.None;
        }
    }
}
