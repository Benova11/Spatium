using System;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>The live flight against its record, at the moment the ascent ended in the scene (SI; the honesty check of a watched flight).</summary>
    public sealed class WatchLiveCheck
    {
        public WatchLiveCheck(bool reachedOrbit, double apoapsisAltitude, double periapsisAltitude, double inclination, double spare, double flightTime,
            AscentOutcome record, WatchSettings settings)
        {
            ReachedOrbit = reachedOrbit;
            ApoapsisAltitude = apoapsisAltitude;
            PeriapsisAltitude = periapsisAltitude;
            Inclination = inclination;
            Spare = spare;
            FlightTime = flightTime;
            SameVerdict = reachedOrbit == record.ReachedOrbit;
            SameOrbit = !reachedOrbit || !record.ReachedOrbit ||
                (Math.Abs(apoapsisAltitude - record.ApoapsisAltitude) <= settings.OrbitApsisTolerance &&
                 Math.Abs(periapsisAltitude - record.PeriapsisAltitude) <= settings.OrbitApsisTolerance &&
                 Math.Abs(inclination - record.Inclination) <= settings.OrbitInclinationTolerance);
        }

        public bool ReachedOrbit { get; }
        public double ApoapsisAltitude { get; }
        public double PeriapsisAltitude { get; }
        public double Inclination { get; }

        /// <summary>Δv left on the ascent's stages, m/s (as the record counts it).</summary>
        public double Spare { get; }

        /// <summary>From lift-off to the ascent's end in the scene, s.</summary>
        public double FlightTime { get; }

        /// <summary>The scene's flight ended as its record did (orbit, or not).</summary>
        public bool SameVerdict { get; }

        /// <summary>Both reached orbit and the orbits agree within the stated tolerance (true when either did not).</summary>
        public bool SameOrbit { get; }

        public bool Agrees => SameVerdict && SameOrbit;
    }

    /// <summary>
    /// The watched flight's hands on the live simulation — what the headless runner does to its world, done to the scene's
    /// (S8 T6): engage the program on the vehicle's input, lose the propulsion, release the payload, set the playback rate, take extra
    /// fixed steps, and ask the runner's own questions (is the ascent over, what is left, which orbit). No player input reaches the vehicle.
    /// </summary>
    public interface IWatchSimulation
    {
        /// <summary>Simulation time, s.</summary>
        double Time { get; }

        /// <summary>The playback rate in effect (the clock's: what the simulation's limits allowed of the rate asked for).</summary>
        double Rate { get; }

        /// <summary>The flight's vehicle (the piece that keeps flying it after each separation); false once it is gone.</summary>
        bool TryVehicle(out IVehicleReader vehicle);

        void Engage(AscentParameters program);

        /// <summary>Every running engine flames out; the number lost.</summary>
        int LoseEngines();

        /// <summary>Lets the payload go, <paramref name="speed"/> m/s clear of the stage; false when it is not aboard.</summary>
        bool ReleasePayload(double speed);

        void SetRate(double rate);

        /// <summary>One more fixed step now (skipping ahead: the same step, taken sooner).</summary>
        void Step();

        AscentVerdict Verdict(AscentParameters program);

        /// <summary>The Δv left on the stages the ascent may still fire, m/s.</summary>
        double Residual();

        WatchLiveCheck Check(AscentOutcome record, double liftOffTime, WatchSettings settings, AscentVerdict verdict);
    }

    public sealed class WatchSimulation : IWatchSimulation
    {
        readonly UniverseState _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly ISimulationClockControl _clock;
        readonly WatchFlightServices _flight;
        readonly SimulationSettings _settings;
        StageSummary[] _stages = new StageSummary[StageBuffer.FirstLength];
        VehicleId _vehicle;

        public WatchSimulation(UniverseState universe, ISimulationCoordinator coordinator, ISimulationClockControl clock, WatchFlightServices flight,
            SimulationSettings settings)
        {
            _universe = universe ?? throw new ArgumentNullException(nameof(universe));
            _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _flight = flight ?? throw new ArgumentNullException(nameof(flight));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public double Time => _universe.Time;

        public double Rate => _clock.WarpRate;

        public bool TryVehicle(out IVehicleReader vehicle)
        {
            if (TryState(out VehicleState state))
            {
                vehicle = _flight.Readers.TryGetVehicle(state.Id, out IVehicleReader reader) ? reader : null;
                return vehicle != null;
            }

            vehicle = null;
            return false;
        }

        bool TryState(out VehicleState state)
        {
            if (_vehicle.Equals(default(VehicleId)))
            {
                _vehicle = _universe.ActiveVehicleId;
            }

            return _universe.TryGetVehicle(_vehicle, out state);
        }

        public void Engage(AscentParameters program)
        {
            if (TryState(out VehicleState vehicle))
            {
                // Exactly as the headless runner engages it: the program on the vehicle's input, once.
                _flight.Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 0).WithAscent(program));
            }
        }

        public int LoseEngines() => TryState(out VehicleState vehicle) ? PropulsionLoss.Apply(_flight.Shutdown, vehicle, _universe.Time) : 0;

        public bool ReleasePayload(double speed)
        {
            if (!TryState(out VehicleState vehicle))
            {
                return false;
            }

            foreach (PartState part in vehicle.Parts)
            {
                if (part.InstanceId == SheetVehicleBuilder.PayloadInstance)
                {
                    // The impulse that gives the payload the release speed (the stage, far heavier, barely moves).
                    double mass = _flight.Parts.Get(part.DefinitionId).DryMass;
                    _flight.Separation.Separate(_universe, vehicle, part.InstanceId, speed * mass);
                    return true;
                }
            }

            return false;
        }

        public void SetRate(double rate)
        {
            if (Math.Abs(_clock.RequestedWarpRate - rate) > 1e-9)
            {
                _clock.RequestWarpRate(rate);
            }
        }

        public void Step()
        {
            double rate = _clock.WarpRate;
            _coordinator.Advance(rate > 0 ? _settings.FixedStep / rate : _settings.FixedStep);
        }

        public AscentVerdict Verdict(AscentParameters program) =>
            TryVehicle(out IVehicleReader vehicle) ? AscentEnd.Of(vehicle, _flight.Guidance, program) : AscentVerdict.Ended;

        public double Residual() => TryState(out VehicleState vehicle) && vehicle.Situation != Situation.Destroyed
            ? AscentEnd.Residual(_flight.Stages, vehicle.Id, vehicle.AscentStageLimit, ref _stages)
            : 0;

        public WatchLiveCheck Check(AscentOutcome record, double liftOffTime, WatchSettings settings, AscentVerdict verdict)
        {
            double apoapsis = double.NaN, periapsis = double.NaN, inclination = double.NaN;
            bool reached = verdict == AscentVerdict.ReachedOrbit;
            if (TryState(out VehicleState vehicle) && vehicle.Situation != Situation.Destroyed)
            {
                if (_flight.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit))
                {
                    apoapsis = orbit.Orbit.ApoapsisAltitude;
                    periapsis = orbit.Orbit.PeriapsisAltitude;
                    inclination = orbit.Orbit.Inclination;
                }
            }

            return new WatchLiveCheck(reached, apoapsis, periapsis, inclination, Residual(), double.IsNaN(liftOffTime) ? 0 : _universe.Time - liftOffTime, record,
                settings);
        }
    }

    /// <summary>The flight scene's Core services the watched flight drives, as one dependency.</summary>
    public sealed class WatchFlightServices
    {
        public WatchFlightServices(IUniverseReader readers, IControlInputBuffer inputs, IAscentGuidance guidance, IEngineShutdown shutdown,
            ISeparationService separation, IStageStack stages, IOrbitReader orbits, IPartCatalog parts)
        {
            Readers = readers ?? throw new ArgumentNullException(nameof(readers));
            Inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
            Guidance = guidance ?? throw new ArgumentNullException(nameof(guidance));
            Shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
            Separation = separation ?? throw new ArgumentNullException(nameof(separation));
            Stages = stages ?? throw new ArgumentNullException(nameof(stages));
            Orbits = orbits ?? throw new ArgumentNullException(nameof(orbits));
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
        }

        public IUniverseReader Readers { get; }
        public IControlInputBuffer Inputs { get; }
        public IAscentGuidance Guidance { get; }
        public IEngineShutdown Shutdown { get; }
        public ISeparationService Separation { get; }
        public IStageStack Stages { get; }
        public IOrbitReader Orbits { get; }
        public IPartCatalog Parts { get; }
    }
}
