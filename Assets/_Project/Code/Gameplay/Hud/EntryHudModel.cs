using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Builds <see cref="IEntryHudModel"/> once per frame, after <see cref="LandingHudModel"/>: Core's entry, parachute, crew-load and
    /// shield-cover read-outs for the active vehicle, the entry its current path makes (re-predicted when the planning read model's
    /// prediction changes; kept once inside the interface, where the conic no longer crosses it — RNG then measures to that landing point),
    /// graded by <see cref="EntryColumnRules"/> with the HUD's tunables. Allocation-free in steady state.
    /// </summary>
    public sealed class EntryHudModel : IFramePresenter, IEntryHudModel
    {
        const double G0 = PhysicalConstants.StandardGravity;

        readonly IUniverseReader _universe;
        readonly IFlightHudModel _hud;
        readonly ILandingHudModel _landing;
        readonly IPlanningReadModel _planning;
        readonly EntrySources _sources;
        readonly IEntryGuidanceCues _guidance;
        readonly HudSettings _settings;
        readonly EntryPrediction _prediction = new EntryPrediction();
        readonly EntryPrediction _scratch = new EntryPrediction();
        readonly ParachuteSetReadout[] _buffer = new ParachuteSetReadout[8];
        readonly List<ParachuteSetReadout> _chutes = new List<ParachuteSetReadout>(8);
        readonly PassPeak _gPass = new PassPeak();

        VehicleId _vehicle;
        int _version = -1, _partCount = -1, _restores;
        bool _captured, _entered;
        TouchdownReport _lastReport;

        public EntryHudModel(IUniverseReader universe, IFlightHudModel hud, ILandingHudModel landing, IPlanningReadModel planning, EntrySources sources,
            IEntryGuidanceCues guidance, HudSettings settings)
        {
            _universe = universe;
            _hud = hud;
            _landing = landing;
            _planning = planning;
            _sources = sources;
            _guidance = guidance;
            _settings = settings;
            Clear();
        }

        public HudColumn Column { get; private set; }
        public bool HoldsPresence { get; private set; }
        public bool EntryChip { get; private set; }
        public bool Captured => _captured;
        public string BodyName { get; private set; } = string.Empty;
        public double Acceleration { get; private set; }
        public double PeakAcceleration { get; private set; }
        public double CrewLimit { get; private set; }
        public ReadoutLevel AccelerationLevel { get; private set; }
        public CrewLoadReadout Crew { get; private set; }
        public double HeatFlux { get; private set; }
        public double HeatLoad { get; private set; }
        public double FluxLimit { get; private set; }
        public ReadoutLevel HeatLevel { get; private set; }
        public bool HasShield { get; private set; }
        public double Ablator { get; private set; }
        public double AblatorInitial { get; private set; }
        public ReadoutLevel ShieldLevel { get; private set; }
        public double BondTemperature { get; private set; }
        public double BondLimit { get; private set; }
        public ReadoutLevel BondLevel { get; private set; }
        public double Bank { get; private set; }
        public double BankCommand { get; private set; }
        public EntryGuidanceCue Guidance { get; private set; }
        public bool BankIndicatorShown { get; private set; }
        public double FlightPathAngle { get; private set; }
        public double ShieldAngle { get; private set; }

        public bool ShieldOffAirflow => ShieldAngle > _settings.ShieldAttitudeAngle;
        public bool CorridorShown { get; private set; }
        public EntryPrediction Prediction => _prediction;
        public EntryCorridor Corridor { get; private set; } = EntryCorridor.None;
        public double RangeToGo { get; private set; }
        public double TimeToInterface { get; private set; }
        public IReadOnlyList<ParachuteSetReadout> Chutes => _chutes;
        public bool ChutesArmed { get; private set; }
        public bool StageAttached { get; private set; }
        public EntryPrepList Prep { get; private set; }
        public bool Down { get; private set; }
        public bool DownAfterEntry { get; private set; }
        public double CanopyTimeToGround { get; private set; } = double.NaN;
        public bool PeriapsisIsEntry { get; private set; }
        public bool OrbitCollapsed { get; private set; }
        public TouchdownReport Splash { get; private set; }
        public int SplashSerial { get; private set; }

        public void Present(float frameSeconds)
        {
            if (!_hud.HasVehicle || _hud.VehicleLost || !_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                Clear();
                return;
            }

            if (vehicle.Id != _vehicle || _sources.Restores.RestoreCount != _restores)
            {
                // Another vehicle, or the same after a checkpoint restore: latched values start again from the state (a restored report is
                // shown, not announced).
                _restores = _sources.Restores.RestoreCount;
                _vehicle = vehicle.Id;
                _version = -1;
                _partCount = -1;
                _captured = false;
                _entered = false;
                _prediction.Clear();
                _gPass.Reset();
                _sources.Touchdowns.TryGetLastTouchdown(vehicle.Id, out _lastReport);
                Splash = _lastReport;
            }

            ReadParts(vehicle);
            ReadPrediction(vehicle);
            ReadEntry(vehicle);
            ReadChutes(vehicle);
            ReadSplash(vehicle);
            CanopyTimeToGround = !Down && _sources.Chutes.AnyOut(vehicle.Id) ? _sources.Chutes.TimeToGround(vehicle.Id, _landing.RadarAltitude) : double.NaN;

            bool recoverable = HasShield || _chutes.Count > 0;
            CelestialBodyDefinition body = _sources.Bodies.Get(vehicle.ReferenceBody);
            Corridor = _prediction.HasEntry ? _sources.Bodies.Get(_prediction.Body).Atmosphere.Entry : body.Atmosphere.Entry;
            bool above = !InsideInterface(vehicle);
            bool entry = EntryColumnRules.ShowsEntry(body.Atmosphere.Entry.Exists, recoverable, above, TimeToInterface, _settings.EntryPrepSeconds,
                EntryColumnRules.FallingUnpowered(_hud.InAir, _hud.VerticalSpeed, _hud.Thrust), _entered, Down);
            // The latch: in the regime inside the interface (or down after it); cleared above it again (a skip-out) and by a new vehicle.
            _entered = entry && (!above || Down) || (_entered && Down);
            EntryChip = (HasShield && entry) || _hud.HoldMode == Spatium.Core.Flight.AttitudeMode.Entry;
            Column = EntryColumnRules.Select(entry, _landing.SurfaceColumn || _landing.Landed);
            HoldsPresence = entry && (InsideInterface(vehicle) || Down);
            ReadPrep(entry);
            BodyName = _hud.ReferenceBodyName;
            PeriapsisIsEntry = EntryColumnRules.PeriapsisIsEntry(_prediction.HasEntry && _prediction.Body == vehicle.ReferenceBody, _prediction.Fit,
                _hud.PeriapsisAltitude, body.Atmosphere.Entry.InterfaceAltitude);
            OrbitCollapsed = EntryColumnRules.OrbitCollapsed(AnyChuteOut(), _hud.InAir, _hud.Altitude, _settings.OrbitCollapseAltitude);
        }

        /// <summary>Per part set: the shield's flux limit (εσT_max⁴, Core's) — the first heat shield's.</summary>
        void ReadParts(IVehicleReader vehicle)
        {
            if (vehicle.Parts.Count == _partCount)
            {
                return;
            }

            _partCount = vehicle.Parts.Count;
            FluxLimit = double.NaN;
            for (int i = 0; i < vehicle.Parts.Count && double.IsNaN(FluxLimit); i++)
            {
                PartDefinition definition = _sources.Parts.Get(vehicle.Parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is HeatShieldModuleDefinition shield)
                    {
                        FluxLimit = shield.MaxFlux;
                    }
                }
            }
        }

        /// <summary>The current path's entry, re-predicted per prediction; kept (with its landing point) once the vehicle is inside the interface.</summary>
        void ReadPrediction(IVehicleReader vehicle)
        {
            if (_planning.HasTrajectory && _planning.PredictionVersion != _version)
            {
                _version = _planning.PredictionVersion;
                _sources.Predictor.Predict(_planning.Path, _scratch);
                if (_scratch.HasEntry || !InsideInterface(vehicle))
                {
                    _prediction.CopyFrom(_scratch);
                }
            }

            TimeToInterface = _prediction.HasEntry ? _prediction.InterfaceTime - _universe.Time : double.NaN;
            RangeToGo = double.NaN;
            if (_prediction.HasEntry && _prediction.HasLandingPoint && _prediction.Body == vehicle.ReferenceBody)
            {
                GeodeticCoordinate here = _sources.Frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, _universe.Time);
                RangeToGo = GreatCircle.Angle(here, _prediction.LandingPoint) * _sources.Bodies.Get(vehicle.ReferenceBody).Radius;
            }
        }

        bool InsideInterface(IVehicleReader vehicle)
        {
            EntryCorridor corridor = _sources.Bodies.Get(vehicle.ReferenceBody).Atmosphere.Entry;
            return corridor.Exists && _hud.Altitude < corridor.InterfaceAltitude;
        }

        void ReadEntry(IVehicleReader vehicle)
        {
            _sources.Entry.TryGet(vehicle.Id, out EntryReadout entry);
            _sources.Crew.TryGet(vehicle.Id, out CrewLoadReadout crew);
            double caution = _settings.EntryCautionFraction;
            Acceleration = entry.SensedAcceleration;
            // Gate S3: the peak of this pass, from the interface down — the launch's g never carries into the entry.
            _gPass.Update(!InsideInterface(vehicle), entry.SensedAcceleration, entry.PeakAcceleration, entry.PeakAccelerationTime, _universe.Time);
            PeakAcceleration = _gPass.Peak;
            Crew = crew;
            CrewLimit = crew.Limit.Acceleration;
            AccelerationLevel = EntryColumnRules.Grade(Acceleration, CrewLimit, caution, 1.0);
            HeatFlux = entry.StagnationFlux;
            HeatLoad = entry.HeatLoad;
            HeatLevel = EntryColumnRules.Grade(HeatFlux, FluxLimit, caution, 1.0);
            HasShield = entry.HasShield;
            Ablator = HasShield ? entry.Ablator : double.NaN;
            AblatorInitial = HasShield ? entry.AblatorInitial : double.NaN;
            ShieldLevel = HasShield ? EntryColumnRules.ShieldLevel(entry.Ablator, entry.AblatorInitial, _settings.ShieldCautionFraction) : ReadoutLevel.None;
            BondTemperature = entry.HottestLimit > 0 ? entry.HottestTemperature : double.NaN;
            BondLimit = entry.HottestLimit > 0 ? entry.HottestLimit : double.NaN;
            BondLevel = EntryColumnRules.Grade(BondTemperature, BondLimit, caution, _settings.BondWarningFraction);
            Bank = entry.Bank;
            BankCommand = entry.BankCommand;
            FlightPathAngle = _hud.InAir ? entry.FlightPathAngle : double.NaN;
            ShieldAngle = _hud.InAir ? entry.AngleOfAttack : double.NaN;
            Guidance = _guidance.Read(vehicle.Id);
            if (Guidance.RangeToGo > 0)
            {
                // ENTRY flying: RNG is guidance's range to its target (UX §9.2).
                RangeToGo = Guidance.RangeToGo;
            }
            StageAttached = _sources.Cover.Read(vehicle.Id) == ShieldCoverState.Covered;

            bool inside = InsideInterface(vehicle);
            _captured = inside && (_captured || EntryColumnRules.Captured(Acceleration, _settings.EntryCaptureG * G0));
            bool flying = vehicle.Situation == Situation.Flying;
            CorridorShown = flying && !_captured && _prediction.HasEntry;
            BankIndicatorShown = flying && _captured && !AnyChuteOut();
        }

        /// <summary>The PREP checklist from state (UX §8.1): ENTRY flying counts as oriented, and past PREP as the shield forward.</summary>
        void ReadPrep(bool entry)
        {
            ProgramStatus program = _hud.Program;
            bool flying = program.IsEngaged(FlightProgramId.Entry);
            bool pastPrep = flying && program.Phase != ProgramPhase.EntryPrep;
            AttitudeMode hold = _hud.HoldMode;
            bool shown = entry && TimeToInterface > 0 && TimeToInterface < _settings.EntryPrepSeconds;
            StagingNext drop = _hud.Staging;
            string stage = StageAttached && drop.DroppedStage >= 0 ? _hud.StageLabel(drop.DroppedStage) : string.Empty;
            Prep = new EntryPrepList(shown, flying || hold == AttitudeMode.Retrograde || hold == AttitudeMode.Entry, !StageAttached,
                pastPrep || (hold == AttitudeMode.Entry && !StageAttached), ChutesArmed, stage);
        }

        bool AnyChuteOut()
        {
            for (int i = 0; i < _chutes.Count; i++)
            {
                if (_chutes[i].State != ParachuteCanopyState.Packed)
                {
                    return true;
                }
            }

            return false;
        }

        void ReadChutes(IVehicleReader vehicle)
        {
            int count = _sources.Chutes.Read(vehicle.Id, _buffer, out bool armed);
            ChutesArmed = armed;
            _chutes.Clear();
            for (int i = 0; i < count && i < _buffer.Length; i++)
            {
                _chutes.Add(_buffer[i]);
            }
        }

        void ReadSplash(IVehicleReader vehicle)
        {
            Down = vehicle.Situation == Situation.Splashed || vehicle.Situation == Situation.Landed;
            // T19 SF1: a splashdown is always after an entry; a landing is, when a canopy was out (the entry column's latch is not saved).
            DownAfterEntry = vehicle.Situation == Situation.Splashed || (Down && (Column == HudColumn.Entry || AnyChuteOut()));
            if (_sources.Touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report) && !ReferenceEquals(report, _lastReport))
            {
                _lastReport = report;
                Splash = report;
                SplashSerial++;
            }
        }

        void Clear()
        {
            _vehicle = default;
            Column = HudColumn.Standard;
            HoldsPresence = false;
            Acceleration = PeakAcceleration = HeatFlux = HeatLoad = double.NaN;
            CrewLimit = double.PositiveInfinity;
            FluxLimit = Ablator = AblatorInitial = BondTemperature = BondLimit = Bank = BankCommand = FlightPathAngle = ShieldAngle = double.NaN;
            RangeToGo = TimeToInterface = double.NaN;
            AccelerationLevel = HeatLevel = ShieldLevel = BondLevel = ReadoutLevel.None;
            HasShield = ChutesArmed = StageAttached = Down = DownAfterEntry = CorridorShown = BankIndicatorShown = PeriapsisIsEntry = OrbitCollapsed = false;
            CanopyTimeToGround = double.NaN;
            Guidance = EntryGuidanceCue.None;
            Prep = default;
            Corridor = EntryCorridor.None;
            _chutes.Clear();
            _prediction.Clear();
        }
    }
}
