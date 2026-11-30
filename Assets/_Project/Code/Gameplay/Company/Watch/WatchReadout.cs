using System;
using Spatium.Company.State;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>How the reserve stands against Prove's forecast (UX §5.2): the bar's colour comes with a mark and a word.</summary>
    public enum ReserveTone
    {
        /// <summary>At or above half of Prove's forecast.</summary>
        Good = 0,

        /// <summary>Below half of Prove's forecast.</summary>
        Low = 1,

        /// <summary>At zero or below: the stage runs dry before orbit.</summary>
        Short = 2,
    }

    /// <summary>What the flight director says, as a kind and its numbers (the UI words it: UX §9, the flight director's voice).</summary>
    public enum WatchCall
    {
        None = 0,

        /// <summary>The pad waits for the proof whose program the rocket flies.</summary>
        AwaitingProof = 1,

        /// <summary>The day's flight is being worked out.</summary>
        Planning = 2,

        /// <summary>Ready on the pad, the launch not asked for.</summary>
        Ready = 3,

        /// <summary>The count: <see cref="IWatchReadout.CallValue"/> is the pad's speed with the Earth's spin, m/s.</summary>
        Count = 4,
        LiftOff = 5,
        TowerClear = 6,
        MaxQ = 7,
        Staging = 8,
        NoseCover = 9,

        /// <summary>A reserve call: <see cref="IWatchReadout.CallValue"/> is the forecast reserve, a fraction.</summary>
        Reserve = 10,
        LastSeconds = 11,
        Orbit = 12,
        Released = 13,

        /// <summary>A part failed: <see cref="IWatchReadout.CallValue"/> is the company's beat it failed at (a <c>FlightBeat</c>).</summary>
        PartFailed = 14,

        /// <summary>The stage ran dry: <see cref="IWatchReadout.CallValue"/> is the speed it was short by, m/s.</summary>
        FellShort = 15,
    }

    /// <summary>The webcast strip's numbers (UX §5.2; SI — the UI formats them), read every frame.</summary>
    public interface IWatchReadout
    {
        /// <summary>Above sea level, m.</summary>
        double Altitude { get; }

        /// <summary>Speed around the Earth (inertial), m/s.</summary>
        double Speed { get; }

        /// <summary>The speed the orbit needs, m/s; NaN until the flight is planned.</summary>
        double TargetSpeed { get; }

        /// <summary>The forecast of the upper stage's fuel left at orbit, as a share of the stage's whole Δv (negative: short).</summary>
        double Reserve { get; }

        /// <summary>Prove's forecast of the same (the white tick).</summary>
        double ProvenReserve { get; }

        /// <summary>The same forecast as speed to spare, m/s (negative: short by that much).</summary>
        double SpeedToSpare { get; }

        ReserveTone Tone { get; }

        /// <summary>True while the forecast is the flight's own (the upper stage is burning) rather than the proof's adjusted.</summary>
        bool ReserveIsLive { get; }

        WatchCall Call { get; }
        double CallValue { get; }
    }

    /// <summary>
    /// Works out the webcast strip's read-out each frame (S8 T6). The margins: before the upper stage's guidance has a solution the
    /// forecast is the proof's, adjusted by what the flight has learned of its day — the company resolution's own forecasts after
    /// lift-off and after staging; from then it is the flight's: the Δv left on the stage less the Δv the guidance still wants, turned
    /// into a share of the stage's fuel on the nominal's own ratio. It ends on the reserve the company books (the day's flight was
    /// planned to). A lost flight freezes it.
    /// </summary>
    public sealed class WatchReadout : IFramePresenter, IWatchReadout
    {
        /// <summary>A beat's call stays this long before reserve calls take over, s of mission time; the tower is clear this long after lift-off.</summary>
        const double CallHold = 10.0, TowerClear = 8.0, StagingCallHold = 5.0;

        /// <summary>Reserve calls step by this much (UX §5.3: every 0.5 %).</summary>
        const double ReserveCallStep = 0.005;

        readonly IWatchDeskReader _desk;
        readonly IWatchFlight _flight;
        readonly IWatchSimulation _sim;
        readonly IBodyCatalog _bodies;
        readonly WatchSettings _settings;
        double _calledReserve = double.NaN, _atOrbit = double.NaN;

        public WatchReadout(IWatchDeskReader desk, IWatchFlight flight, IWatchSimulation sim, IBodyCatalog bodies, WatchSettings settings)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _flight = flight ?? throw new ArgumentNullException(nameof(flight));
            _sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public double Altitude { get; private set; }
        public double Speed { get; private set; }
        public double TargetSpeed { get; private set; } = double.NaN;
        public double Reserve { get; private set; }
        public double ProvenReserve { get; private set; }
        public double SpeedToSpare { get; private set; }
        public ReserveTone Tone { get; private set; }
        public bool ReserveIsLive { get; private set; }
        public WatchCall Call { get; private set; }
        public double CallValue { get; private set; }

        public void Present(float frameSeconds)
        {
            WatchTicket ticket = _desk.Ticket;
            if (ticket == null)
            {
                return;
            }

            FlightRecord record = ticket.Record;
            WatchPlan plan = _desk.Plan;
            bool flying = _sim.TryVehicle(out IVehicleReader vehicle);
            bool result = _flight.Phase == WatchPhase.Result && _flight.Skipped && plan != null;
            if (result && plan.Record.End.Known)
            {
                // Skipped: the record's own end.
                double radius = _bodies.Get(plan.Record.End.Body).Radius;
                Altitude = plan.Record.End.State.Position.Magnitude - radius;
                Speed = plan.Record.End.State.Velocity.Magnitude;
            }
            else if (flying)
            {
                Altitude = vehicle.Position.Magnitude - _bodies.Get(vehicle.ReferenceBody).Radius;
                Speed = vehicle.Velocity.Magnitude;
            }

            TargetSpeed = plan != null ? plan.TargetSpeed : double.NaN;
            ProvenReserve = record.NominalReserveFraction;
            // A part's failure freezes the bar where it stood (UX §5.4); a shortfall is the bar's own story and goes on to its end.
            bool frozen = ticket.PartFails && (_flight.PropulsionLost || _flight.Phase == WatchPhase.Lost);
            if (!frozen)
            {
                Margins(record, plan, flying ? vehicle : null, result);
            }

            Say(record, plan, flying ? vehicle : null);
        }

        void Margins(FlightRecord record, WatchPlan plan, IVehicleReader vehicle, bool result)
        {
            double nominal = record.NominalSpeedToSpareMs, proven = record.NominalReserveFraction;
            // What a m/s is worth in reserve: the nominal's own ratio (the company's rule); the stage's whole Δv when it has nothing to spare.
            double stage = plan != null ? plan.Record.Facts.UpperStageDeltaV : 0;
            double share = nominal > 0 && proven > 0 ? proven / nominal : stage > 0 ? 1.0 / stage : 0;
            double reserve = proven;
            bool live = false;
            WatchPhase phase = _flight.Phase;
            if (result || phase == WatchPhase.Result || phase == WatchPhase.Lost)
            {
                // The flight is over: what the company books (a flight lost for want of fuel reads short).
                reserve = record.ActualReserveFraction;
            }
            else if (phase == WatchPhase.Orbit || phase == WatchPhase.Released)
            {
                // What the stage had left at cut-off: read once (the payload's release changes what it could still do, not what was left).
                if (double.IsNaN(_atOrbit))
                {
                    _atOrbit = proven + (_sim.Residual() - nominal) * share;
                }

                reserve = _atOrbit;
                live = true;
            }
            else if (phase == WatchPhase.Ascent && vehicle != null)
            {
                PoweredGuidanceMemory guidance = vehicle.Program.Guidance;
                bool staged = _flight.BeatsPassed > (int)WatchBeatKind.Staging;
                if (staged && guidance.Status != PoweredGuidanceStatus.Idle && guidance.HasConverged)
                {
                    reserve = proven + (_sim.Residual() - guidance.VelocityToGo.Magnitude - nominal) * share;
                    live = true;
                }
                else
                {
                    reserve = staged ? record.ReserveAfterStaging : record.ReserveAfterLiftoff;
                }
            }

            Reserve = reserve;
            ReserveIsLive = live;
            SpeedToSpare = share > 0 ? nominal + (reserve - proven) / share : nominal;
            Tone = reserve <= 0 ? ReserveTone.Short : reserve < 0.5 * proven ? ReserveTone.Low : ReserveTone.Good;
        }

        /// <summary>The flight director's call for where the flight stands: one at a time, replaced at each beat (UX §5.2).</summary>
        void Say(FlightRecord record, WatchPlan plan, IVehicleReader vehicle)
        {
            double time = _flight.MissionTime;
            switch (_flight.Phase)
            {
                case WatchPhase.Standby:
                    Set(_desk.Stage == WatchStage.Ready ? WatchCall.Ready : _desk.Stage == WatchStage.Planning ? WatchCall.Planning : WatchCall.AwaitingProof, 0);
                    return;
                case WatchPhase.Countdown:
                    Set(WatchCall.Count, vehicle != null ? vehicle.Velocity.Magnitude : 0);
                    return;
                case WatchPhase.Orbit:
                    Set(WatchCall.Orbit, 0);
                    return;
                case WatchPhase.Released:
                    Set(WatchCall.Released, 0);
                    return;
                case WatchPhase.Lost:
                case WatchPhase.Result:
                    if (plan != null && !record.Succeeded)
                    {
                        if (_desk.Ticket.PartFails)
                        {
                            Set(WatchCall.PartFailed, (int)record.FailureBeat);
                        }
                        else
                        {
                            Set(WatchCall.FellShort, Math.Max(0, -record.ActualSpeedToSpareMs));
                        }
                    }
                    else if (_flight.Phase == WatchPhase.Result)
                    {
                        Set(WatchCall.Released, 0);
                    }

                    return;
            }

            if (_flight.PropulsionLost)
            {
                Set(WatchCall.PartFailed, (int)record.FailureBeat);
                return;
            }

            // The ascent: the newest beat's call while it is fresh, then the reserve as it moves, then the last seconds.
            int passed = _flight.BeatsPassed;
            WatchBeat last = passed > 0 ? _flight.Beats[passed - 1] : default;
            double since = passed > 0 ? time - last.Time : 0;
            double end = _flight.Beats.Count > (int)WatchBeatKind.CutOff ? _flight.Beats[(int)WatchBeatKind.CutOff].Time : double.NaN;
            if (!double.IsNaN(end) && time >= end - _settings.LastSecondsAtRealTime)
            {
                Set(WatchCall.LastSeconds, Math.Max(0, end - time));
                return;
            }

            if (passed > 0 && last.Kind == WatchBeatKind.LiftOff)
            {
                Set(since < TowerClear ? WatchCall.LiftOff : WatchCall.TowerClear, 0);
                return;
            }

            if (passed > 0 && since < CallHold)
            {
                // A nose cover that goes right behind the staging waits for the staging's call to be heard.
                double staging = _flight.Beats.Count > (int)WatchBeatKind.Staging ? _flight.Beats[(int)WatchBeatKind.Staging].Time : double.NaN;
                bool stagingStillFresh = last.Kind == WatchBeatKind.NoseCover && !double.IsNaN(staging) && time - staging < StagingCallHold;
                Set(last.Kind == WatchBeatKind.MaxQ ? WatchCall.MaxQ : last.Kind == WatchBeatKind.Staging || stagingStillFresh ? WatchCall.Staging : WatchCall.NoseCover, 0);
                _calledReserve = double.NaN;
                return;
            }

            if (ReserveIsLive)
            {
                double stepped = Math.Floor(Reserve / ReserveCallStep) * ReserveCallStep;
                if (double.IsNaN(_calledReserve) || Math.Abs(stepped - _calledReserve) >= ReserveCallStep * 0.999)
                {
                    _calledReserve = stepped;
                }

                Set(WatchCall.Reserve, _calledReserve);
            }
        }

        void Set(WatchCall call, double value)
        {
            Call = call;
            CallValue = value;
        }
    }
}
