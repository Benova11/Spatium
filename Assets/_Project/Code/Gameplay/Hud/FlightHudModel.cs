using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Builds <see cref="IFlightHudModel"/> once per frame, after the simulation step and before the UI presenters.
    /// Reads only reader interfaces and the derived-figure services; allocation-free in steady state (stage labels are
    /// built once per activation and engine, and rebuilt for a new focus vehicle).
    /// </summary>
    public sealed class FlightHudModel : IFramePresenter, IFlightHudModel, IHudCommands
    {
        const int MaxStages = 8;

        /// <summary>Below this speed (m/s) in the active frame prograde has no meaning: the ball hides its markers.</summary>
        const double MinimumDirectionSpeed = 0.5;

        /// <summary>A commanded throttle this close to full counts as full (the bucket's reason is not shown).</summary>
        const double FullThrottle = 0.995;

        readonly IUniverseReader _universe;
        readonly ISimulationClockControl _clock;
        readonly IFlightControlState _control;
        readonly IVehicleTelemetry _telemetry;
        readonly IStageStack _stageStack;
        readonly IFlightGeometry _geometry;
        readonly HudSources _sources;

        readonly SpeedFrameSelector _frame = new SpeedFrameSelector();
        readonly MaxDynamicPressureMarker _maxQ = new MaxDynamicPressureMarker();
        readonly PassPeak _qPass = new PassPeak();
        readonly StageSummary[] _summaries = new StageSummary[MaxStages];
        readonly EngineCondition[] _stageEngines = new EngineCondition[MaxStages];
        readonly int[] _stageRestarts = new int[MaxStages];
        readonly List<HudStage> _stages = new List<HudStage>(MaxStages);
        // Keyed by activation and role: a break renumbers the activations, and focus can move to another vehicle.
        readonly Dictionary<(int Activation, string Role), string> _labels = new Dictionary<(int Activation, string Role), string>();
        VehicleId _vehicle;
        bool _togglePending;

        public FlightHudModel(IUniverseReader universe, ISimulationClockControl clock, IFlightControlState control,
            IVehicleTelemetry telemetry, IStageStack stageStack, IFlightGeometry geometry, HudSources sources)
        {
            _universe = universe;
            _clock = clock;
            _control = control;
            _telemetry = telemetry;
            _stageStack = stageStack;
            _geometry = geometry;
            _sources = sources;
            Clear();
        }

        public bool HasVehicle { get; private set; }
        public bool VehicleLost { get; private set; }
        public string VehicleName { get; private set; } = string.Empty;
        public double MissionElapsed { get; private set; }
        public double SimTime { get; private set; }
        public double WarpRequested { get; private set; }
        public double WarpEffective { get; private set; }
        public double WarpLimitMax { get; private set; }
        public WarpLimitReason WarpLimitReason { get; private set; }
        public string WarpLimitBody { get; private set; } = string.Empty;
        public double WarpLimitAltitude { get; private set; }
        public string WarpLimitVehicle { get; private set; } = string.Empty;
        public bool AscentEngaged { get; private set; }
        public bool AscentCompleted { get; private set; }
        public ProgramStatus Program { get; private set; }
        public FlightProgramId ProgramSelection { get; private set; }
        public bool TrajectoryAlertsArmed { get; private set; }
        public bool Paused { get; private set; }
        public string ReferenceBodyName { get; private set; } = string.Empty;
        public string DatumLabel { get; private set; } = string.Empty;
        public double AtmosphereHeight { get; private set; }
        public bool InFlight { get; private set; }
        public bool ClosedOrbit { get; private set; }
        public double ApoapsisAltitude { get; private set; }
        public double PeriapsisAltitude { get; private set; }
        public double TimeToApoapsis { get; private set; }
        public double TimeToPeriapsis { get; private set; }
        public double ReferenceRadius { get; private set; } = double.NaN;

        // Review N5 (UX return-and-entry §6.1): never a negative apsis — one rule for every view.
        public bool Suborbital => InFlight && PeriapsisAltitude < 0;
        public bool Buried => InFlight && ApoapsisAltitude < 0;
        public double ShownApoapsis => Buried ? double.NaN : ApoapsisAltitude;
        public double ShownTimeToApoapsis => Buried ? double.NaN : TimeToApoapsis;
        public double ShownPeriapsis => Suborbital ? double.NaN : PeriapsisAltitude;
        public double ShownTimeToPeriapsis => Suborbital ? double.NaN : TimeToPeriapsis;
        public double Inclination { get; private set; }
        public double Period { get; private set; }
        public double TimeToImpact { get; private set; }
        public double Altitude { get; private set; }
        public double TerrainAltitude => double.NaN;
        public double VerticalSpeed { get; private set; }
        public double SpeedSurface { get; private set; }
        public double SpeedOrbital { get; private set; }
        public SpeedFrame Frame => _frame.Frame;
        public double Speed => Frame == SpeedFrame.Surface ? SpeedSurface : SpeedOrbital;
        public bool FrameChanged { get; private set; }
        public HudAttitude Attitude { get; private set; }
        public double ThrottleCommand { get; private set; }
        public double ThrottleActual { get; private set; }
        public double ThrustToWeight { get; private set; }
        public double ProperAcceleration { get; private set; }
        public double Thrust { get; private set; }
        public bool ThrottleLimitedByDynamicPressure { get; private set; }
        public bool InAir { get; private set; }
        public double Mach { get; private set; }
        public double DynamicPressure { get; private set; }
        public double AngleOfAttack { get; private set; }
        public double QAlpha { get; private set; }
        public double MaxDynamicPressure { get; private set; }
        public bool MaxQPassed => _maxQ.Passed && HasVehicle && !VehicleLost;
        public bool MaxQPassedThisFrame { get; private set; }
        public bool PeakDynamicPressureInEntry { get; private set; }
        public bool StructureKnown { get; private set; }
        public double StructuralLoad { get; private set; }
        public double StructuralPeak { get; private set; }
        public double LoadDesignLimit => 1.0 / StructuralLimitRules.UltimateFactor;
        public StructuralLoadLevel LoadLevel { get; private set; }
        public string LoadConnection { get; private set; } = string.Empty;
        public string LoadComponent { get; private set; } = string.Empty;
        public AttitudeMode HoldMode { get; private set; }
        public IReadOnlyList<HudStage> Stages => _stages;
        public double TotalDeltaV { get; private set; }
        public string CraftLabel { get; private set; } = string.Empty;
        public bool Restored { get; private set; }
        int _restores;
        public double OnboardPropellant { get; private set; } = double.NaN;
        public StagingNext Staging { get; private set; }

        public void ToggleSpeedFrame() => _togglePending = true;

        public void Present(float frameSeconds)
        {
            SimTime = _universe.Time;
            WarpRequested = _clock.RequestedWarpRate;
            WarpEffective = _clock.WarpRate;
            Paused = _clock.RequestedWarpRate <= 0;
            double launch = _sources.Mission.LaunchTime;
            MissionElapsed = double.IsNaN(launch) ? double.NaN : SimTime - launch;
            ThrottleCommand = _control.ThrottleCommand;
            HoldMode = _control.HoldMode;
            AscentEngaged = _sources.Autopilot.AscentEngaged;
            AscentCompleted = _sources.Autopilot.AscentCompleted;
            Program = _sources.Autopilot.Status;
            ProgramSelection = _sources.Autopilot.Selection;
            MaxQPassedThisFrame = false;

            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                HasVehicle = false;
                Clear();
                return;
            }

            HasVehicle = true;
            VehicleName = vehicle.Name;
            if (vehicle.Id != _vehicle)
            {
                _vehicle = vehicle.Id;
                _frame.Reset();
                _maxQ.Reset();
                _qPass.Reset();
                _labels.Clear();
            }

            ReadBody(vehicle);
            Restored = _sources.Restores.RestoreCount != _restores;
            _restores = _sources.Restores.RestoreCount;
            VehicleLost = vehicle.Situation == Situation.Destroyed;
            if (VehicleLost)
            {
                Clear();
                return;
            }

            FlightGeometryReading geometry = ReadGeometry(vehicle);
            ReadPropulsion(vehicle);
            ReadAir(geometry);
            ReadStructure(vehicle);
            ReadStages(vehicle);
            ReadWarpLimit(vehicle);
            double ceiling = _sources.Bodies.Get(vehicle.ReferenceBody).SurfaceFrameCeiling;
            bool climbingUnderThrust = Thrust > 0 && VerticalSpeed > 0 && Altitude < ceiling;
            // Planning UX §7.3: below an airless body's surface-frame ceiling the STOP warning speaks for the terrain, not the periapsis.
            bool airlessDescent = !(AtmosphereHeight > 0) && Altitude < ceiling;
            TrajectoryAlertsArmed = InFlight && !climbingUnderThrust && !AscentEngaged && !airlessDescent;
        }

        void ReadWarpLimit(IVehicleReader vehicle)
        {
            WarpLimit limit = _sources.WarpLimits.Current();
            WarpLimitMax = limit.MaxRate;
            WarpLimitReason = limit.Reason;
            if (!limit.Body.IsNone && !ReferenceEquals(_warpLimitBodyId, limit.Body.Value))
            {
                _warpLimitBodyId = limit.Body.Value;
                WarpLimitBody = _sources.Bodies.Get(limit.Body).DisplayName;
            }
            else if (limit.Body.IsNone)
            {
                _warpLimitBodyId = null;
                WarpLimitBody = string.Empty;
            }

            WarpLimitAltitude = limit.Vehicle == vehicle.Id ? Altitude : double.NaN;
            WarpLimitVehicle = limit.Vehicle != vehicle.Id && !limit.Vehicle.IsNone && _universe.TryGetVehicle(limit.Vehicle, out IVehicleReader other)
                ? other.Name ?? string.Empty
                : string.Empty;
        }

        string _warpLimitBodyId;

        void ReadBody(IVehicleReader vehicle)
        {
            CelestialBodyAsset body = _sources.Bodies.Get(vehicle.ReferenceBody);
            ReferenceBodyName = body.DisplayName;
            DatumLabel = body.AltitudeDatumLabel;
        }

        FlightGeometryReading ReadGeometry(IVehicleReader vehicle)
        {
            FlightGeometryReading g = _geometry.Read(vehicle, SimTime);
            CelestialBodyAsset body = _sources.Bodies.Get(vehicle.ReferenceBody);

            _frame.Update(g.Altitude, body.SurfaceFrameCeiling, _sources.Settings.FrameHysteresis);
            if (_togglePending)
            {
                _togglePending = false;
                _frame.Toggle();
            }

            FrameChanged = _frame.ChangedThisUpdate;
            AtmosphereHeight = g.AtmosphereHeight;
            ReferenceRadius = g.BodyRadius;
            InFlight = vehicle.Situation == Situation.Flying || vehicle.Situation == Situation.Coasting;
            ClosedOrbit = g.ClosedOrbit;
            ApoapsisAltitude = g.ApoapsisAltitude;
            PeriapsisAltitude = g.PeriapsisAltitude;
            TimeToApoapsis = g.TimeToApoapsis;
            TimeToPeriapsis = g.TimeToPeriapsis;
            Inclination = g.Inclination;
            Period = g.Period;
            TimeToImpact = g.TimeToImpact;
            Altitude = g.Altitude;
            VerticalSpeed = g.VerticalSpeed;
            SpeedSurface = g.SpeedSurface;
            SpeedOrbital = g.SpeedOrbital;

            bool surface = _frame.Frame == SpeedFrame.Surface;
            Attitude = new HudAttitude(g.Angles, g.East, g.North, g.Up,
                surface ? g.SurfacePrograde : g.OrbitalPrograde,
                surface ? g.SurfaceNormal : g.OrbitalNormal,
                surface ? g.SurfaceRadial : g.OrbitalRadial,
                (surface ? g.SpeedSurface : g.SpeedOrbital) > MinimumDirectionSpeed);
            return g;
        }

        /// <summary>
        /// The air data (spec §2.7): shown only in flight through air (not on the pad, not in vacuum); Mach from a minimum,
        /// angle of attack while q means something.
        /// </summary>
        void ReadAir(in FlightGeometryReading g)
        {
            HudSettings settings = _sources.Settings;
            InAir = InFlight && g.AirDensity > 0;
            DynamicPressure = InAir ? g.DynamicPressure : double.NaN;
            Mach = InAir && g.Mach >= settings.MinimumMach ? g.Mach : double.NaN;
            // Folded to the nearer end (UX return-and-entry §9.1: a capsule flying shield first reads its trim, ≈ 20°, not 160°).
            AngleOfAttack = InAir && g.DynamicPressure > settings.AngleOfAttackMinimumDynamicPressure
                ? System.Math.Min(g.AngleOfAttack, System.Math.PI - g.AngleOfAttack)
                : double.NaN;
            QAlpha = AerodynamicLoadRule.QAlpha(DynamicPressure, AngleOfAttack);
            // Gate S3: the peak of this pass through the air — the launch's max-Q never carries into the entry (above the air, none).
            _qPass.Update(!(g.Altitude < g.AtmosphereHeight), g.DynamicPressure, g.MaxDynamicPressure, g.MaxDynamicPressureTime, SimTime);
            if (double.IsNaN(_qPass.Peak))
            {
                _maxQ.Reset();
            }

            MaxDynamicPressure = _qPass.Peak;
            PeakDynamicPressureInEntry = _qPass.Entering;
            MaxQPassedThisFrame = _maxQ.Update(g.DynamicPressure, _qPass.Peak, settings.MaxQPassedDrop, settings.MaxQMinimumPeak);

            // The ascent program's max-Q bucket (Core's GravityTurnGuidance) throttles down from the program's BucketStart of its limit.
            AscentParameters program = _sources.Vehicle.AscentProgram;
            double bucketStart = program.BucketStart * program.MaxDynamicPressure;
            ThrottleLimitedByDynamicPressure = AscentEngaged && InAir && Thrust > 0 && g.DynamicPressure >= bucketStart
                                               && ThrottleCommand < FullThrottle;
        }

        void ReadStructure(IVehicleReader vehicle)
        {
            StructureKnown = _sources.Vehicle.Structure.TryRead(vehicle.Id, out StructuralReading reading);
            StructuralLoad = StructureKnown ? reading.WorstUtilisation : double.NaN;
            StructuralPeak = StructureKnown ? reading.PeakUtilisation : double.NaN;
            LoadConnection = StructureKnown ? reading.Connection : string.Empty;
            LoadComponent = StructureKnown ? reading.Component : string.Empty;
            LoadLevel = !StructureKnown ? StructuralLoadLevel.None
                : reading.WorstUtilisation >= _sources.Settings.LoadWarning ? StructuralLoadLevel.Warning
                : reading.DesignLimitUtilisation >= 1 ? StructuralLoadLevel.Caution
                : StructuralLoadLevel.None;
        }

        void ReadPropulsion(IVehicleReader vehicle)
        {
            if (_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry))
            {
                Thrust = telemetry.Thrust;
                ThrustToWeight = Altitude <= ReferenceRadius ? telemetry.ThrustToWeight : double.NaN;
                ProperAcceleration = telemetry.Acceleration;
            }

            // The engines' spooled output (the module query's one rule): it follows the plume and the physics through the
            // spool-down tail after a shutdown, instead of dropping to 0 the moment the shutdown is commanded.
            double throttle = 0;
            int engines = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                double level = _sources.Vehicle.Modules.EngineLevel(vehicle.Parts[i]);
                if (level > 0)
                {
                    throttle += level;
                    engines++;
                }
            }

            ThrottleActual = engines > 0 ? throttle / engines : 0;
        }

        void ReadStages(IVehicleReader vehicle)
        {
            int count = _stageStack.Compute(vehicle.Id, _summaries);
            _stages.Clear();
            TotalDeltaV = _sources.Vehicle.DeltaV.Total(vehicle.Id);
            int current = -1;
            for (int i = 0; i < count; i++)
            {
                if (_summaries[i].Burning)
                {
                    current = i;
                    break;
                }
            }

            if (current < 0 && count > 0)
            {
                current = 0;
            }

            ReadStageEngines(vehicle, count);
            for (int i = 0; i < count; i++)
            {
                StageSummary s = _summaries[i];
                _stages.Add(new HudStage(StageLabel(s.Activation), s.PropellantFraction, s.DeltaV, s.BurnTime, i == current, s.Activation,
                    _stageEngines[i], _stageRestarts[i]));
            }

            Staging = _sources.Vehicle.Staging.Next(vehicle.Id);
            ReadCraft(vehicle, count);
        }

        /// <summary>Gate S7: with no propulsive stage, the vehicle's role label and the propellant aboard (its RCS).</summary>
        void ReadCraft(IVehicleReader vehicle, int count)
        {
            CraftLabel = string.Empty;
            OnboardPropellant = double.NaN;
            if (count > 0)
            {
                return;
            }

            for (int a = System.Math.Max(0, vehicle.CurrentStage); a < vehicle.StageCount && CraftLabel.Length == 0; a++)
            {
                if (_sources.Vehicle.Roles.RoleOf(vehicle.Id, a).Length > 0)
                {
                    CraftLabel = StageLabel(a);
                }
            }

            double propellant = 0;
            for (int p = 0; p < vehicle.Parts.Count; p++)
            {
                IReadOnlyList<IPartModuleReader> modules = vehicle.Parts[p].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    propellant += modules[m] is ITankModuleReader tank ? tank.Amount : 0;
                }
            }

            OnboardPropellant = propellant;
            CraftLabel = CraftLabel.Length > 0 ? CraftLabel : vehicle.Name;
        }

        /// <summary>Per stage row, its engines' worst condition and fewest restarts left (the part query's rule).</summary>
        void ReadStageEngines(IVehicleReader vehicle, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _stageEngines[i] = EngineCondition.None;
                _stageRestarts[i] = EngineStatus.Unlimited;
            }

            IHudPartQuery parts = _sources.Vehicle.Parts;
            for (int p = 0; p < vehicle.Parts.Count; p++)
            {
                IPartReader part = vehicle.Parts[p];
                EngineStatus engine = parts.Engine(part);
                if (!engine.HasEngine)
                {
                    continue;
                }

                int activation = _stageStack.ActivationOf(vehicle.Id, part.InstanceId);
                for (int i = 0; i < count; i++)
                {
                    if (_summaries[i].Activation != activation)
                    {
                        continue;
                    }

                    if (engine.Condition > _stageEngines[i])
                    {
                        _stageEngines[i] = engine.Condition;
                    }

                    if (engine.RestartsLeft != EngineStatus.Unlimited
                        && (_stageRestarts[i] == EngineStatus.Unlimited || engine.RestartsLeft < _stageRestarts[i]))
                    {
                        _stageRestarts[i] = engine.RestartsLeft;
                    }

                    break;
                }
            }
        }

        public string StageLabel(int activation)
        {
            string role = _universe.TryGetActiveVehicle(out IVehicleReader vehicle) ? _sources.Vehicle.Roles.RoleOf(vehicle.Id, activation) : string.Empty;
            if (activation < 0)
            {
                return string.Empty;
            }

            if (!_labels.TryGetValue((activation, role), out string label))
            {
                // "S9 DESCENT": the activation number, then the stage's role (Core's: authored, else from its parts).
                label = role.Length > 0 ? "S" + (activation + 1) + " " + role : "S" + (activation + 1);
                _labels[(activation, role)] = label;
            }

            return label;
        }

        void Clear()
        {
            InFlight = ClosedOrbit = FrameChanged = TrajectoryAlertsArmed = false;
            ApoapsisAltitude = PeriapsisAltitude = TimeToApoapsis = TimeToPeriapsis = double.NaN;
            Inclination = Period = TimeToImpact = Altitude = double.NaN;
            VerticalSpeed = SpeedSurface = SpeedOrbital = double.NaN;
            ThrottleActual = ThrustToWeight = ProperAcceleration = double.NaN;
            Thrust = 0;
            InAir = ThrottleLimitedByDynamicPressure = MaxQPassedThisFrame = StructureKnown = false;
            Mach = DynamicPressure = AngleOfAttack = MaxDynamicPressure = StructuralLoad = StructuralPeak = double.NaN;
            QAlpha = 0;
            LoadConnection = LoadComponent = string.Empty;
            LoadLevel = StructuralLoadLevel.None;
            TotalDeltaV = double.NaN;
            CraftLabel = string.Empty;
            OnboardPropellant = double.NaN;
            _stages.Clear();
            Staging = StagingNext.None;
        }
    }
}
