using System;
using System.Collections.Generic;
using MessagePipe;
using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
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
        VehicleId _vehicle;
        int _restores = -1;
        float _sinceRead = float.PositiveInfinity;
        bool _dirty;

        public SystemsReadModel(Spatium.Core.Simulation.IUniverseReader universe, SystemsReadouts readouts, IFlightHudModel hud, IEntryHudModel entry,
            SystemsLevelRules levels, HudSources sources, ISubscriber<VehicleSystemEvent> events)
        {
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
        /// A part's stage label: its own activation's when it is in one; else the propulsive stage it leaves with — the last stage lit before the
        /// activation that drops it (an RCS host's tank: S11 RETURN), or the vehicle's last stage when nothing drops it (the capsule).
        /// </summary>
        string Label(int part)
        {
            int activation = _readouts.Stages.ActivationOf(_vehicle, part);
            if (activation < 0)
            {
                int drop = _readouts.PartStages.DropActivation(_vehicle, part);
                if (drop < 0)
                {
                    return "RCS";
                }

                activation = -1;
                IReadOnlyList<HudStage> stages = _hud.Stages;
                for (int i = 0; i < stages.Count; i++)
                {
                    if (stages[i].Activation < drop && stages[i].Activation > activation)
                    {
                        activation = stages[i].Activation;
                    }
                }

                if (activation < 0 && _universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle))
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
            Levels = new SystemsLevels(HasPower ? PowerLevel(in power) : ReadoutLevel.None, HasLife ? _levels.Cabin(in life) : ReadoutLevel.None,
                HasLife ? _levels.Pools(in life) : ReadoutLevel.None, ActiveHost >= 0 ? _levels.Rcs(rcs.Hosts[ActiveHost]) : ReadoutLevel.None);
            Revision++;
        }

        /// <summary>
        /// PWR's grade, with §2.5's one exception: from lift-off to TLI cut-off the wings are stowed by plan (their load limit), so the battery's
        /// drain is expected — not a caution (a warning still is). The plan's TLI is the record's leg (<c>tli</c>, Core's leg id).
        /// </summary>
        ReadoutLevel PowerLevel(in PowerReadout power)
        {
            ReadoutLevel level = _levels.Power(in power);
            bool beforeTli = !(_readouts.Mission.Record.UsedOn(TliLeg) > 0) || _hud.Thrust > 0 && Appendages.Wings.Deployed == 0;
            return level == ReadoutLevel.Caution && power.Shortfall == PowerShortfall.WingsStowed && beforeTli ? ReadoutLevel.None : level;
        }

        const string TliLeg = "tli";

        void Clear()
        {
            HasVehicle = HasPower = HasLife = HasComms = HasRcs = HasAppendages = HasStop = false;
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
