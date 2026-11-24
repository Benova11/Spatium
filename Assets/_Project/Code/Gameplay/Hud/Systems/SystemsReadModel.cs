using System;
using System.Collections.Generic;
using MessagePipe;
using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <inheritdoc cref="ISystemsReadModel"/>
    /// <remarks>
    /// Read again every <see cref="HudSettings.SlowReadoutSeconds"/> of wall time, and at once on a vehicle-system event, a new active vehicle or a
    /// checkpoint restore. Runs after the flight and entry models (it reads their loss and entry facts).
    /// </remarks>
    public sealed class SystemsReadModel : ISystemsReadModel, IFramePresenter, IDisposable
    {
        readonly Spatium.Core.Simulation.IUniverseReader _universe;
        readonly SystemsReadouts _readouts;
        readonly IFlightHudModel _hud;
        readonly IEntryHudModel _entry;
        readonly SystemsLevelRules _levels;
        readonly HudSources _sources;
        readonly IDisposable _subscription;
        readonly Dictionary<int, string> _labels = new Dictionary<int, string>();
        readonly Spatium.Core.Assembly.MissionTimeline _timeline;
        StageSummary[] _stages = new StageSummary[16];
        VehicleId _vehicle;
        int _restores = -1;
        float _sinceRead = float.PositiveInfinity;
        bool _dirty;

        public SystemsReadModel(Spatium.Core.Simulation.IUniverseReader universe, SystemsReadouts readouts, IFlightHudModel hud, IEntryHudModel entry,
            SystemsLevelRules levels, HudSources sources, ISubscriber<VehicleSystemEvent> events, Spatium.Core.Assembly.MissionTimeline timeline)
        {
            _timeline = timeline;
            _universe = universe;
            _readouts = readouts;
            _hud = hud;
            _entry = entry;
            _levels = levels;
            _sources = sources;
            _subscription = events.Subscribe(e =>
            {
                if (e.Vehicle == _vehicle)
                {
                    _dirty = true;
                }
            });
        }

        public bool HasVehicle { get; private set; }
        public int Revision { get; private set; }
        public double ReadTime { get; private set; }
        public SystemsRegime Regime { get; private set; }
        public bool HasPower { get; private set; }
        public PowerReadout Power { get; private set; }
        public bool BusDead => HasPower && !Power.Ground && !Power.BusUp;
        public bool HasLife { get; private set; }
        public LifeSupportReadout Life { get; private set; }
        public bool HasComms { get; private set; }
        public CommsReadout Comms { get; private set; }
        public bool HasRcs { get; private set; }
        public AttitudePropellantReadout Rcs { get; private set; }
        public bool HasAppendages { get; private set; }
        public AppendageReadout Appendages { get; private set; }
        public int ActiveHost { get; private set; } = -1;
        public int SealedHost { get; private set; } = -1;
        public bool HasStop { get; private set; }
        public SystemStop Stop { get; private set; }
        public string ShadowBodyName { get; private set; } = string.Empty;
        public string OcculterName { get; private set; } = string.Empty;
        public double WingsSquare { get; private set; }
        public double SunElevation { get; private set; } = double.NaN;
        public SystemsLevels Levels { get; private set; }
        public double PowerEmptyIn { get; private set; } = double.NaN;
        public double ConsequenceHorizon { get; private set; } = double.PositiveInfinity;
        public StowedExpectation Stowed { get; private set; }

        public string HostLabel(int host) =>
            !HasRcs || host < 0 || host >= Rcs.Hosts.Count ? string.Empty : PartLabel(Rcs.Hosts[host].PartInstanceId);

        public string PartLabel(int part)
        {
            if (part < 0 || _vehicle == VehicleId.None)
            {
                return string.Empty;
            }

            if (!_labels.TryGetValue(part, out string label))
            {
                // Core's one home of the form (S11 RETURN); cached per part (a stage's label does not change while it flies).
                label = Label(part);
                _labels[part] = label;
            }

            return label;
        }

        /// <summary>
        /// A part's stage label: its own activation's when it is in one; else its section's engine stage (Core's <see cref="IPartStages"/> rule,
        /// the hall's too: an RCS host's tank is S11 RETURN), or the vehicle's last stage for the capsule's section (no engine of its own).
        /// </summary>
        string Label(int part)
        {
            int activation = _readouts.Stages.ActivationOf(_vehicle, part);
            if (activation < 0)
            {
                PartStage stage = _readouts.PartStages.Of(_vehicle, part);
                activation = stage.EngineActivation;
                if (activation < 0 && stage.CommandSection && _universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle))
                {
                    activation = vehicle.StageCount - 1;
                }
            }

            return activation < 0 ? "RCS" : StageLabels.Of(activation, _readouts.Roles.RoleOf(_vehicle, activation));
        }

        public void Present(float frameSeconds)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                if (HasVehicle)
                {
                    Clear();
                }

                return;
            }

            int restores = _sources.Restores.RestoreCount;
            bool changed = vehicle.Id != _vehicle || restores != _restores;
            if (changed)
            {
                // Labels stay (a part's stage label does not change; the summary names hosts that have left the vehicle).
                _vehicle = vehicle.Id;
                _restores = restores;
            }

            _sinceRead += frameSeconds;
            Regime = RegimeOf(vehicle);
            if (!changed && !_dirty && _sinceRead < _sources.Settings.SlowReadoutSeconds)
            {
                return;
            }

            _sinceRead = 0;
            _dirty = false;
            Read(vehicle);
        }

        public void Dispose() => _subscription.Dispose();

        void Read(IVehicleReader vehicle)
        {
            HasVehicle = true;
            ReadTime = _universe.Time;
            HasPower = _readouts.Power.TryGet(_vehicle, out PowerReadout power);
            Power = power;
            HasLife = _readouts.Life.TryGet(_vehicle, out LifeSupportReadout life);
            Life = life;
            HasComms = _readouts.Comms.TryGet(_vehicle, out CommsReadout comms);
            Comms = comms;
            HasRcs = _readouts.Rcs.TryGet(_vehicle, out AttitudePropellantReadout rcs) && rcs.Hosts.Count > 0;
            Rcs = rcs;
            HasAppendages = _readouts.Appendages.TryGet(_vehicle, out AppendageReadout appendages);
            Appendages = appendages;
            HasStop = _readouts.Stops.TryGetNextStop(_vehicle, out SystemStop stop);
            Stop = stop;
            FindHosts();
            for (int i = 0; HasRcs && i < rcs.Hosts.Count; i++)
            {
                HostLabel(i);
            }

            ShadowBodyName = HasPower ? _readouts.BodyName(power.ShadowBody) : string.Empty;
            OcculterName = HasComms ? _readouts.BodyName(comms.Link.Occulter) : string.Empty;
            WingsSquare = HasPower ? Square(power) : 0;
            SunElevation = vehicle.Situation == Situation.Landed ? Elevation(vehicle) : double.NaN;
            ReadHorizon(vehicle);
            Stowed = HasAppendages ? Expectation(vehicle) : StowedExpectation.None;
            double now = _universe.Time;
            ReadoutLevel pools = HasLife ? _levels.Pools(in life) : ReadoutLevel.None;
            // §5.1 rule 2 (gate S6 B3): around the entry, a supply running out after splashdown + the recovery wait is no caution (LiOH 23h).
            pools = pools == ReadoutLevel.Caution && !EntryConsequenceHorizon.Relevant(now + life.FirstEmptyIn, ConsequenceHorizon) ? ReadoutLevel.None : pools;
            Levels = new SystemsLevels(HasPower ? PowerLevel(in power, now) : ReadoutLevel.None, HasLife ? _levels.Cabin(in life) : ReadoutLevel.None,
                pools, ActiveHost >= 0 ? _levels.Rcs(rcs.Hosts[ActiveHost]) : ReadoutLevel.None);
            Revision++;
        }

        /// <summary>
        /// The entry's horizon and the one battery estimator (gate S6 B3): from the entry's lead on and once down after it, the capsule-alone forecast
        /// (the whole vehicle kept: the load it draws now to splashdown, its recovered load after) — what the mission summary reads; else the walk.
        /// </summary>
        void ReadHorizon(IVehicleReader vehicle)
        {
            double now = _universe.Time;
            bool downAfterEntry = _entry.Column == HudColumn.Entry && _entry.Down && _entry.Splash != null;
            double downAt = downAfterEntry ? _entry.Splash.Time : double.NaN;
            double toInterface = _entry.TimeToInterface;
            ConsequenceHorizon = EntryConsequenceHorizon.Of(now, toInterface, _timeline.EntryDuration, _timeline.RecoveryWait,
                _sources.Settings.EntryRelevanceLead, downAt);
            PowerEmptyIn = HasPower ? Power.EmptyIn : double.NaN;
            if (!HasPower || !EntryConsequenceHorizon.Applies(ConsequenceHorizon) || Power.Ground || !Power.BusUp)
            {
                return;
            }

            double splash = downAfterEntry ? now : EntryConsequenceHorizon.Splash(now, toInterface, _timeline.EntryDuration);
            double interfaceTime = downAfterEntry ? now : now + System.Math.Max(0.0, toInterface);
            if (_readouts.Separation.TryGetAfter(_vehicle, -1, interfaceTime, splash, _timeline.RecoveryWait, out CapsuleAlonePower capsule))
            {
                PowerEmptyIn = double.IsPositiveInfinity(capsule.EmptyAt) ? double.NaN : capsule.EmptyAt - now;
            }
        }

        /// <summary>
        /// Whether the plan needs the wings stowed now (Core's <see cref="WingsStowedRule"/>): ASCENT or DESCENT engaged (or selected while landed),
        /// the next plan node's burn, or the planned span from lift-off to TLI cut-off (§2.5: the record's <c>tli</c> leg not yet flown), each
        /// peaking above the wings' load limit.
        /// </summary>
        StowedExpectation Expectation(IVehicleReader vehicle)
        {
            double limit = Appendages.Wings.Count > 0 ? Appendages.Wings.LoadLimit : 0;
            if (!(limit > 0))
            {
                return StowedExpectation.None;
            }

            double now = _universe.Time;
            if (_stages.Length < vehicle.StageCount + 1)
            {
                _stages = new StageSummary[vehicle.StageCount * 2 + 2];
            }

            int count = _readouts.Stages.Compute(_vehicle, _stages);
            double phasePeak = WingsStowedRule.PeakAcceleration(_stages, count, double.PositiveInfinity, out double phaseBurn);

            ProgramStatus program = _hud.Program;
            bool live = program.State == ProgramState.Armed || program.State == ProgramState.Active || program.State == ProgramState.Hold;
            FlightProgramId id = live ? program.Program : vehicle.Situation == Situation.Landed ? _hud.ProgramSelection : FlightProgramId.None;
            // The lunar lift-off is its own program (SurfaceAscent): it stows the wings as the Earth ascent does.
            StowedPhase engaged = id == FlightProgramId.Ascent || id == FlightProgramId.SurfaceAscent ? StowedPhase.Ascent
                : id == FlightProgramId.Descent ? StowedPhase.Descent : StowedPhase.None;

            double nodeIgnition = double.NaN, nodePeak = 0, nodeBurn = 0;
            FlightPlan plan = _readouts.Plans.PlanOf(_vehicle);
            for (int i = 0; i < plan.Count; i++)
            {
                double ignition = _readouts.BurnTiming.IgnitionTime(_vehicle, i);
                double burn = _readouts.BurnTiming.Estimate(_vehicle, i).BurnTime;
                if (!(ignition + burn >= now))
                {
                    continue;
                }

                nodeIgnition = ignition;
                nodeBurn = burn;
                nodePeak = WingsStowedRule.PeakAcceleration(_stages, count, plan.Nodes[i].DeltaVMagnitude, out _);
                break;
            }

            double launch = _sources.Mission.LaunchTime;
            bool beforeTli = !(_readouts.Mission.Record.UsedOn(TliLeg) > 0);
            double stowedUntil = beforeTli && launch <= now ? System.Math.Max(now, launch + _timeline.StowedFromLiftOff) : double.NaN;
            return WingsStowedRule.Expect(engaged, phasePeak, phaseBurn, stowedUntil, nodeIgnition, nodePeak, nodeBurn, now,
                _sources.Settings.StowedBurnLookAhead, limit);
        }

        /// <summary>
        /// PWR's grade on <see cref="PowerEmptyIn"/>: around the entry a bus dropping after splashdown + the recovery wait is no caution (gate S6 B3);
        /// with the wings stowed by plan (<see cref="Stowed"/>) the drain is expected — no caution unless the bus drops before the phase ends plus
        /// the grace (B2; a warning still is). After the phase (a cut-off with the wings still stowed) the ordinary grade speaks at once.
        /// </summary>
        ReadoutLevel PowerLevel(in PowerReadout power, double now)
        {
            ReadoutLevel level = _levels.Power(in power, PowerEmptyIn);
            if (level != ReadoutLevel.Caution)
            {
                return level;
            }

            double emptyAt = now + PowerEmptyIn;
            if (!EntryConsequenceHorizon.Relevant(emptyAt, ConsequenceHorizon))
            {
                return ReadoutLevel.None;
            }

            bool expected = power.Shortfall == PowerShortfall.WingsStowed && Stowed.Expected;
            return expected && !WingsStowedRule.CautionWhileExpected(Stowed, emptyAt, _sources.Settings.PhaseEndGrace) ? ReadoutLevel.None : level;
        }

        const string TliLeg = "tli";

        void Clear()
        {
            HasVehicle = HasPower = HasLife = HasComms = HasRcs = HasAppendages = HasStop = false;
            PowerEmptyIn = double.NaN;
            ConsequenceHorizon = double.PositiveInfinity;
            Stowed = StowedExpectation.None;
            ActiveHost = SealedHost = -1;
            Regime = SystemsRegime.None;
            Levels = default;
            _vehicle = VehicleId.None;
            Revision++;
        }

        /// <summary>The host supplying torque (active and not sealed; else the first unsealed), and the sealed reserve.</summary>
        void FindHosts()
        {
            ActiveHost = SealedHost = -1;
            if (!HasRcs)
            {
                return;
            }

            IReadOnlyList<RcsHostReadout> hosts = Rcs.Hosts;
            for (int i = 0; i < hosts.Count; i++)
            {
                if (hosts[i].Sealed)
                {
                    SealedHost = SealedHost < 0 ? i : SealedHost;
                }
                else if (ActiveHost < 0 || (hosts[i].Active && !hosts[ActiveHost].Active))
                {
                    ActiveHost = i;
                }
            }
        }

        /// <summary>Σ output / |sin ψ| over the deployed wings: what they would give square to the Sun.</summary>
        static double Square(in PowerReadout power)
        {
            double total = 0;
            IReadOnlyList<WingReadout> wings = power.Wings;
            for (int i = 0; wings != null && i < wings.Count; i++)
            {
                double sine = System.Math.Abs(wings[i].SinPsi);
                total += sine > 1e-6 ? wings[i].Output / sine : 0;
            }

            return total;
        }

        double Elevation(IVehicleReader vehicle)
        {
            Vector3d up = vehicle.State.Position;
            if (!(up.SqrMagnitude > 0))
            {
                return double.NaN;
            }

            SunState sun = _readouts.Sunlight.At(vehicle.ReferenceBody, up, _universe.Time);
            double sine = Vector3d.Dot(sun.Direction.Normalized, up.Normalized);
            return System.Math.Asin(sine < -1 ? -1 : sine > 1 ? 1 : sine);
        }

        SystemsRegime RegimeOf(IVehicleReader vehicle)
        {
            if (_hud.VehicleLost || vehicle.Situation == Situation.Destroyed || (HasLife && Life.Condition == CrewCondition.Lost))
            {
                return SystemsRegime.Lost;
            }

            if (vehicle.Situation == Situation.Prelaunch)
            {
                return SystemsRegime.Pad;
            }

            // The entry column's own regime (EI − prep to splashdown; never the pad or a powered ascent): one rule, EntryColumnRules.
            if (_entry.Column == HudColumn.Entry)
            {
                return SystemsRegime.Entry;
            }

            return vehicle.Situation == Situation.Landed ? SystemsRegime.Landed : SystemsRegime.Flight;
        }
    }
}
