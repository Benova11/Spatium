using System;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Company.Flight;
using Spatium.Company.State;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>
    /// The watched flight's tunables (immutable, SI; one home): how a draw is turned into a flight, and how the flight is shown.
    /// </summary>
    public sealed class WatchSettings
    {
        public WatchSettings(double reserveTolerance, int planFlights, double speedPerEngineFactor, double verdictNudge, double liftOffLossTime, double stagingLossDelay,
            double orbitLossLead, double countdown, double releaseDelay, double resultDelay, double failureHold, double lastSecondsAtRealTime, double chapterRealTime,
            double coastRate, double boostRate, double upperRate, double orbitApsisTolerance, double orbitInclinationTolerance, double releaseSpeed)
        {
            if (planFlights < 2) throw new ArgumentOutOfRangeException(nameof(planFlights));
            ReserveTolerance = reserveTolerance;
            PlanFlights = planFlights;
            SpeedPerEngineFactor = speedPerEngineFactor;
            VerdictNudge = verdictNudge;
            LiftOffLossTime = liftOffLossTime;
            StagingLossDelay = stagingLossDelay;
            OrbitLossLead = orbitLossLead;
            Countdown = countdown;
            ReleaseDelay = releaseDelay;
            ResultDelay = resultDelay;
            FailureHold = failureHold;
            LastSecondsAtRealTime = lastSecondsAtRealTime;
            ChapterRealTime = chapterRealTime;
            CoastRate = coastRate;
            BoostRate = boostRate;
            UpperRate = upperRate;
            OrbitApsisTolerance = orbitApsisTolerance;
            OrbitInclinationTolerance = orbitInclinationTolerance;
            ReleaseSpeed = releaseSpeed;
        }

        /// <summary>
        /// The prototype's values: the day's flight within 3 m/s of the company's figure in at most six headless flights; the count from
        /// T−10 s (the brief), the payload released 12 s after cut-off, the result 8 s after that and a failure held for 6 s (UX §5.4);
        /// 1× for 12 s around each beat and for the last 25 s (UX §5.3), 2× through the booster's climb, up to 8× on the upper stage and
        /// 30× on the coast (the simulation's own limits may allow less: the strip shows the rate in effect).
        /// </summary>
        public static WatchSettings Default => new WatchSettings(reserveTolerance: 3.0, planFlights: 6, speedPerEngineFactor: 9000.0, verdictNudge: 0.0015,
            liftOffLossTime: 6.0, stagingLossDelay: 4.0, orbitLossLead: 20.0, countdown: 10.0, releaseDelay: 12.0, resultDelay: 8.0, failureHold: 6.0,
            lastSecondsAtRealTime: 25.0, chapterRealTime: 12.0, coastRate: 30.0, boostRate: 2.0, upperRate: 8.0, orbitApsisTolerance: 5000.0,
            orbitInclinationTolerance: 0.002, releaseSpeed: 0.8);

        /// <summary>How close the flight of record's Δv to spare must come to the company's figure, m/s.</summary>
        public double ReserveTolerance { get; }

        /// <summary>Headless flights a plan may take.</summary>
        public int PlanFlights { get; }

        /// <summary>The first guess of what the engines' day is worth: m/s of Δv to spare per unit of the specific-impulse factor.</summary>
        public double SpeedPerEngineFactor { get; }

        /// <summary>The step of the factor taken when the flight of record ends the other way than the company's resolution.</summary>
        public double VerdictNudge { get; }

        /// <summary>A failure at lift-off happens this long after it, s.</summary>
        public double LiftOffLossTime { get; }

        /// <summary>A failure at staging: this long after the separation, s (the upper engine has lit).</summary>
        public double StagingLossDelay { get; }

        /// <summary>A failure at orbit: this long before the nominal cut-off, s.</summary>
        public double OrbitLossLead { get; }

        /// <summary>Watch opens this long before lift-off, s.</summary>
        public double Countdown { get; }

        /// <summary>The payload is released this long after cut-off, s (simulation time).</summary>
        public double ReleaseDelay { get; }

        /// <summary>The result card comes up this long after the release, s (wall time).</summary>
        public double ResultDelay { get; }

        /// <summary>A failure is held on screen this long before its card, s (wall time).</summary>
        public double FailureHold { get; }

        /// <summary>The end of the upper stage's burn shown at 1×, s.</summary>
        public double LastSecondsAtRealTime { get; }

        /// <summary>Each beat is shown at 1× from this long before it to this long after it, s.</summary>
        public double ChapterRealTime { get; }

        public double CoastRate { get; }
        public double BoostRate { get; }
        public double UpperRate { get; }

        /// <summary>A watched flight and its record agree on the orbit within this, m on each apsis and rad of inclination (the tests' stated tolerance).</summary>
        public double OrbitApsisTolerance { get; }

        public double OrbitInclinationTolerance { get; }

        /// <summary>The payload leaves the stage at this speed, m/s.</summary>
        public double ReleaseSpeed { get; }

        /// <summary>The bounds of an engine's day: the factor on specific impulse a plan may use (0.92–1.08).</summary>
        public double MinEngineFactor => 0.92;

        public double MaxEngineFactor => 1.08;
    }

    /// <summary>
    /// Turns a company flight's draw into the flight the simulation flies (S8 T6), off the calling thread: the vehicle at the flight's
    /// payload under the proof's trimmed program, the engines' day found so that the flight ends with the Δv to spare the company's
    /// resolution says — a shortfall when it says short — and, when the draw says a part fails, the propulsion lost at that beat.
    /// </summary>
    public interface IWatchPlanner
    {
        Task<WatchPlan> Plan(WatchTicket ticket, WatchVehicle vehicle, ProofProgram program, CancellationToken cancellation);
    }

    /// <summary>
    /// The reference planner. The flight is flown headlessly (<see cref="IAscentRunner"/>, the proofs' runner) first as drawn; then the
    /// one factor on every engine's specific impulse (<see cref="EngineDay"/>) is moved by the secant rule until the Δv left at orbit —
    /// counted negative as the Δv missing when it falls short — is the company's figure within <see cref="WatchSettings.ReserveTolerance"/>,
    /// and nudged further if the flight still ends the other way than the resolution. A part's failure is the nominal flight with every
    /// running engine lost at the beat's time (<see cref="PropulsionLossPlan"/>). The last flight flown is the flight of record.
    /// </summary>
    public sealed class WatchPlanner : IWatchPlanner
    {
        readonly IAscentRunner _runner;
        readonly ILaunchSite _site;
        readonly AscentTrimSettings _trim;
        readonly WatchSettings _settings;

        public WatchPlanner(IAscentRunner runner, ILaunchSite site, AscentTrimSettings trim, WatchSettings settings)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
            _site = site ?? throw new ArgumentNullException(nameof(site));
            _trim = trim ?? throw new ArgumentNullException(nameof(trim));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public Task<WatchPlan> Plan(WatchTicket ticket, WatchVehicle vehicle, ProofProgram program, CancellationToken cancellation)
        {
            if (ticket == null) throw new ArgumentNullException(nameof(ticket));
            if (vehicle == null) throw new ArgumentNullException(nameof(vehicle));
            if (program == null) throw new ArgumentNullException(nameof(program));
            return Task.Run(() => Fly(ticket, vehicle, program, cancellation), cancellation);
        }

        WatchPlan Fly(WatchTicket ticket, WatchVehicle vehicle, ProofProgram proof, CancellationToken cancellation)
        {
            AscentParameters program = _trim.Template.WithOpenLoop(proof.PitchOverSpeedMs, proof.PitchKickRad, proof.MaxDynamicPressurePa)
                .WithTarget(proof.TargetAltitudeM, proof.LaunchAzimuthRad);
            FlightVehicle drawn = vehicle.AsDrawn;
            AscentOutcome nominal = _runner.Fly(new AscentFlight(drawn, _site, program, EngineOutPlan.None), cancellation);
            int flights = 1;
            FlightRecord record = ticket.Record;

            if (ticket.PartFails)
            {
                var loss = new PropulsionLossPlan(LossTime(record.FailureBeat, nominal.Timeline));
                AscentOutcome lost = _runner.Fly(new AscentFlight(drawn, _site, program, EngineOutPlan.None, AscentFlight.DefaultTimeLimit, loss), cancellation);
                return new WatchPlan(drawn, program, loss, 1.0, nominal, lost, !lost.ReachedOrbit, flights + 1);
            }

            double target = record.ActualSpeedToSpareMs;
            bool orbit = record.Succeeded;
            double factor = 1.0, spare = Spare(nominal);
            AscentOutcome best = nominal, last = nominal;
            double bestFactor = 1.0;
            double previousFactor = double.NaN, previousSpare = double.NaN;
            while (flights < _settings.PlanFlights && !(Math.Abs(spare - target) <= _settings.ReserveTolerance && last.ReachedOrbit == orbit))
            {
                double next;
                if (Math.Abs(spare - target) <= _settings.ReserveTolerance)
                {
                    // Close enough, and still the wrong side of the orbit: a nudge the way the resolution went.
                    next = factor + (orbit ? _settings.VerdictNudge : -_settings.VerdictNudge);
                }
                else if (double.IsNaN(previousFactor) || Math.Abs(spare - previousSpare) < 1e-6)
                {
                    next = factor + (target - spare) / _settings.SpeedPerEngineFactor;
                }
                else
                {
                    next = factor + (target - spare) * (factor - previousFactor) / (spare - previousSpare);
                }

                // An engine's day is a few per cent at most: a wilder step is the secant leaving the curve (a break-up, a guidance failure),
                // or a resolution the vehicle cannot fly at all — the plan then says it does not agree.
                next = Math.Min(_settings.MaxEngineFactor, Math.Max(_settings.MinEngineFactor, next));
                if (next == factor)
                {
                    // Held at the bound it already stands on: the same flight again would say the same. The best so far is the plan.
                    break;
                }

                previousFactor = factor;
                previousSpare = spare;
                factor = next;
                AscentOutcome flown = _runner.Fly(new AscentFlight(EngineDay.With(drawn, factor), _site, program, EngineOutPlan.None), cancellation);
                flights++;
                last = flown;
                spare = Spare(flown);
                if (Better(flown, spare, best, Spare(best), target, orbit))
                {
                    best = flown;
                    bestFactor = factor;
                }
            }

            return new WatchPlan(EngineDay.With(drawn, bestFactor), program, PropulsionLossPlan.None, bestFactor, nominal, best, best.ReachedOrbit == orbit, flights);
        }

        /// <summary>A flight ending the way the resolution says beats one that does not; then the nearer Δv to spare.</summary>
        static bool Better(AscentOutcome flown, double spare, AscentOutcome best, double bestSpare, double target, bool orbit)
        {
            bool agrees = flown.ReachedOrbit == orbit, bestAgrees = best.ReachedOrbit == orbit;
            return agrees != bestAgrees ? agrees : Math.Abs(spare - target) < Math.Abs(bestSpare - target);
        }

        /// <summary>
        /// The Δv a flight had to spare, m/s: what its stages had left at orbit; when it did not make it, the Δv it was missing, counted
        /// negative (at least a metre a second: a flight that fell short is short).
        /// </summary>
        public static double Spare(AscentOutcome outcome) => outcome.ReachedOrbit ? outcome.ResidualDeltaV : -Math.Max(1.0, outcome.Shortfall);

        /// <summary>The one table from the company's beat to the moment the propulsion is lost, s from lift-off, on the nominal flight's timeline.</summary>
        double LossTime(FlightBeat beat, AscentTimeline nominal)
        {
            double staging = WatchTimeline.StagingTime(nominal);
            double end = nominal.EndTime;
            switch (beat)
            {
                case FlightBeat.Liftoff:
                    return _settings.LiftOffLossTime;
                case FlightBeat.MaxQ:
                    return double.IsNaN(nominal.MaxDynamicPressureTime) ? _settings.LiftOffLossTime : nominal.MaxDynamicPressureTime;
                case FlightBeat.Staging:
                    return double.IsNaN(staging) ? 0.5 * end : staging + _settings.StagingLossDelay;
                case FlightBeat.UpperBurn:
                    return double.IsNaN(staging) ? 0.5 * end : 0.5 * (staging + end);
                default:
                    return Math.Max(0, end - _settings.OrbitLossLead);
            }
        }
    }

    /// <summary>Reads a headless flight's timeline as the watched flight's beats (which separation is the staging, which the nose cover).</summary>
    public static class WatchTimeline
    {
        /// <summary>The booster's separation, s from lift-off: the first separation that is not the nose cover's; NaN when the flight never staged.</summary>
        public static double StagingTime(AscentTimeline timeline)
        {
            for (int i = 0; i < timeline.Separations.Count; i++)
            {
                if (timeline.Separations[i].PartInstanceId != SheetVehicleBuilder.FairingInstance)
                {
                    return timeline.Separations[i].Time;
                }
            }

            return double.NaN;
        }

        /// <summary>The nose cover's release, s from lift-off; NaN when it never went.</summary>
        public static double NoseCoverTime(AscentTimeline timeline) => timeline.SeparationOf(SheetVehicleBuilder.FairingInstance);
    }
}
