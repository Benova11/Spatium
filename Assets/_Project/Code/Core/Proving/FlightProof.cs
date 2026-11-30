using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;

namespace Spatium.Core.Proving
{
    /// <summary>How a proof is flown (immutable): the pad, the payload tolerance and flight budget of the payload search, and the engine-out times.</summary>
    public sealed class ProofOptions
    {
        /// <summary>The payload search stops within this fraction of the payload (1 %).</summary>
        public const double DefaultTolerance = 0.01;

        /// <summary>The payload search's most flights.</summary>
        public const int DefaultMaxFlights = 8;

        public ProofOptions(ILaunchSite site, IReadOnlyList<double> engineOutTimes, double tolerance = DefaultTolerance, int maxPayloadFlights = DefaultMaxFlights)
        {
            Site = site ?? throw new ArgumentNullException(nameof(site));
            if (!(tolerance > 0)) throw new ArgumentOutOfRangeException(nameof(tolerance));
            if (maxPayloadFlights < 1) throw new ArgumentOutOfRangeException(nameof(maxPayloadFlights));
            var times = new double[engineOutTimes?.Count ?? 0];
            for (int i = 0; i < times.Length; i++)
            {
                times[i] = engineOutTimes[i];
            }

            Array.Sort(times);
            EngineOutTimes = times;
            Tolerance = tolerance;
            MaxPayloadFlights = maxPayloadFlights;
        }

        public ILaunchSite Site { get; }

        /// <summary>From lift-off, s, ascending: one first-stage engine is lost at each in its own flight at the design payload; empty: no check.</summary>
        public IReadOnlyList<double> EngineOutTimes { get; }

        public double Tolerance { get; }
        public int MaxPayloadFlights { get; }
    }

    /// <summary>
    /// A proof's progress after each flight (a rehearsal): what it is doing, the flights flown of those planned so far (a retrim or a
    /// widened search adds to the plan), the payload aboard, the flight just finished with its program, and the best of the stage so far —
    /// the most Δv left of a trim, the heaviest payload carried of a payload search (null until a flight reaches the orbit).
    /// </summary>
    public readonly struct ProofProgress
    {
        public const string TrimStage = "trim", PayloadStage = "payload", EngineOutStage = "engine out";

        public ProofProgress(string stage, int flights, int planned, double payload, AscentOutcome last, AscentParameters lastProgram, AscentOutcome best,
            double bestPayload)
        {
            Stage = stage;
            Flights = flights;
            Planned = planned;
            Payload = payload;
            Last = last;
            LastProgram = lastProgram;
            Best = best;
            BestPayload = bestPayload;
        }

        /// <summary><see cref="TrimStage"/>, <see cref="PayloadStage"/> or <see cref="EngineOutStage"/>.</summary>
        public string Stage { get; }

        public int Flights { get; }

        /// <summary>Flights flown and asked for so far (at least <see cref="Flights"/>).</summary>
        public int Planned { get; }

        /// <summary>The payload aboard the flight just finished, kg.</summary>
        public double Payload { get; }

        public AscentOutcome Last { get; }
        public AscentParameters LastProgram { get; }

        /// <summary>The best flight of the stage so far; null until one reaches the orbit.</summary>
        public AscentOutcome Best { get; }

        /// <summary>The payload aboard <see cref="Best"/>, kg (0 with none).</summary>
        public double BestPayload { get; }
    }

    /// <summary>One engine-out flight: when the engine went and how the flight ended.</summary>
    public readonly struct EngineOutFlight
    {
        public EngineOutFlight(double time, AscentOutcome outcome)
        {
            Time = time;
            Outcome = outcome;
        }

        /// <summary>From lift-off, s.</summary>
        public double Time { get; }

        public AscentOutcome Outcome { get; }
    }

    /// <summary>What a proof found (<see cref="ProofResult.Finding"/>): a kind, never a sentence.</summary>
    public enum ProofFinding
    {
        /// <summary>It flies with the payload it was drawn for, or more.</summary>
        Flies = 0,

        /// <summary>The design payload does not reach the target; a lighter one does.</summary>
        JustShort = 1,

        /// <summary>A stage after the first cannot hold itself up.</summary>
        UpperStageTooWeak = 2,

        /// <summary>Its stages cannot give the Δv the orbit needs.</summary>
        NotEnoughSpeed = 3,

        NeverLeavesPad = 4,
        BreaksUp = 5,
        GuidanceFails = 6,

        /// <summary>The target cannot be flown from the site directly.</summary>
        TargetUnreachable = 7,
    }

    /// <summary>
    /// A proof's report (immutable, SI): whether the design flies; the payload it really carries to the target (the heaviest flight that reached
    /// it); the program chosen (by the trim at the design payload, or — when the design payload is short of the target — at the lighter payload
    /// the proof tried next); the "first flight" reserve at the design's own payload (Δv left, negative when short; and as a share of the last
    /// ascent stage's Δv);
    /// the margins (payload over the design's, max q, peak connection utilisation); the loss breakdown of the design-payload flight; the
    /// engine-out verdict; and the cost (flights flown, wall time — the one figure that is not the simulation's and differs run to run).
    /// </summary>
    public sealed class ProofResult
    {
        public ProofResult(IProofDesign design, AscentTarget target, AscentTrimResult designTrim, AscentTrimResult trim, double trimPayload,
            PayloadSearchResult payload, AscentOutcome payloadFlight, IReadOnlyList<EngineOutFlight> engineOut, int flights, TimeSpan wallTime)
        {
            Design = design;
            Target = target;
            DesignTrim = designTrim;
            Trim = trim;
            TrimPayload = trimPayload;
            PayloadSearch = payload;
            PayloadFlight = payloadFlight;
            EngineOut = engineOut ?? Array.Empty<EngineOutFlight>();
            Flights = flights;
            WallTime = wallTime;
        }

        public IProofDesign Design { get; }
        public AscentTarget Target { get; }

        /// <summary>The trim at the design payload.</summary>
        public AscentTrimResult DesignTrim { get; }

        /// <summary>The trim whose program the proof flies (<see cref="DesignTrim"/>, or one at a lighter payload when that was short), or why nothing flies.</summary>
        public AscentTrimResult Trim { get; }

        /// <summary>The payload <see cref="Trim"/> was flown at, kg.</summary>
        public double TrimPayload { get; }

        public bool Flies => Trim.Flies && PayloadSearch != null && PayloadSearch.Best.Reached;

        /// <summary>Why it does not fly (the trim's dominant reason), or the chosen program's line.</summary>
        public string Reason => Trim.Reason;

        /// <summary>
        /// A near miss: the design payload does not reach the target, a lighter one does — the design flies, carrying
        /// <see cref="Payload"/> instead of what it was drawn for.
        /// </summary>
        public bool JustShort => Flies && !DesignTrim.Flies;

        /// <summary>
        /// What the proof found, as a kind (gate-4 S8: the screens word it from this and the numbers beside it — <see cref="Payload"/>,
        /// <see cref="IProofDesign.DesignPayload"/>, <see cref="ShortBy"/>, <see cref="WeakStage"/>). A weak upper stage that only just
        /// misses is <see cref="ProofFinding.JustShort"/> — the lighter payload flies; "too weak" is kept for a stage that cannot do it at
        /// any useful payload.
        /// </summary>
        public ProofFinding Finding
        {
            get
            {
                if (JustShort)
                {
                    return ProofFinding.JustShort;
                }

                if (Flies)
                {
                    return ProofFinding.Flies;
                }

                // The one table from why a trim refused to what the proof found.
                switch (DesignTrim.Refusal)
                {
                    case TrimRefusal.WeakUpperStage: return ProofFinding.UpperStageTooWeak;
                    case TrimRefusal.NotEnoughDeltaV: return ProofFinding.NotEnoughSpeed;
                    case TrimRefusal.NeverLeavesPad: return ProofFinding.NeverLeavesPad;
                    case TrimRefusal.BreaksUp: return ProofFinding.BreaksUp;
                    case TrimRefusal.GuidanceFails: return ProofFinding.GuidanceFails;
                    case TrimRefusal.TargetUnreachable: return ProofFinding.TargetUnreachable;
                    default: return ProofFinding.NotEnoughSpeed;
                }
            }
        }

        /// <summary>
        /// The Δv the design payload's best climb was short of the orbit by, m/s (0 when it reached it, or broke before the question arose):
        /// a near miss's shortfall at the payload it was drawn for, a refusal's on its best climb.
        /// </summary>
        public double ShortBy => DesignTrim.Flies ? 0 : DesignTrim.Flight?.Shortfall ?? 0;

        /// <summary>The weakest stage after the first at the design payload: its index (−1 for a single stage) and its thrust-to-weight at ignition.</summary>
        public int WeakStage(out double thrustToWeight) => DesignTrim.Facts.WeakestUpperStage(out thrustToWeight);

        /// <summary>
        /// The finding as one line for logs and tools (no screen shows it — the UI words <see cref="Finding"/> itself): "flies: carries
        /// 12.30 t" · "just short: carries 9.60 t, not 10.00 t (3 m/s short at 10.00 t)" · "upper stage too weak: thrust-to-weight 0.45 at
        /// ignition (stage 2 of 2)" · "not enough speed: the best climb fell short by 240 m/s" · the trim's own reason for the rest.
        /// </summary>
        public string FindingLine
        {
            get
            {
                string T(double kg) => (kg / 1000).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " t";
                string N(double value, string format) => value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
                switch (Finding)
                {
                    case ProofFinding.JustShort:
                        return $"just short: carries {T(Payload)}, not {T(Design.DesignPayload)}" +
                               (ShortBy > 0 ? $" ({N(ShortBy, "F0")} m/s short at {T(Design.DesignPayload)})" : string.Empty);
                    case ProofFinding.Flies:
                        return $"flies: carries {T(Payload)}";
                    case ProofFinding.UpperStageTooWeak:
                        int weak = WeakStage(out double twr);
                        return $"upper stage too weak: thrust-to-weight {N(twr, "F2")} at ignition (stage {weak + 1} of {DesignTrim.Facts.StageCount})";
                    case ProofFinding.NotEnoughSpeed when DesignTrim.Refusal == TrimRefusal.NotEnoughDeltaV:
                        return ShortBy > 0 ? $"not enough speed: the best climb fell short by {N(ShortBy, "F0")} m/s" : "not enough speed: no climb reached orbit";
                    default:
                        return DesignTrim.Reason;
                }
            }
        }

        /// <summary>The program chosen; null when nothing flies.</summary>
        public AscentParameters Program => Trim.Program;

        /// <summary>The payload search (null when nothing flies).</summary>
        public PayloadSearchResult PayloadSearch { get; }

        /// <summary>The payload proven to the target, kg (0 when nothing flies).</summary>
        public double Payload => Flies ? PayloadSearch.Best.Payload : 0;

        /// <summary>The flight at the proven payload (null when nothing flies).</summary>
        public AscentOutcome PayloadFlight { get; }

        /// <summary>The flight at the design payload (the trim's chosen one; when nothing flies there, the closest).</summary>
        public AscentOutcome DesignFlight => DesignTrim.Flight;

        /// <summary>The "first flight" reserve at the design payload: the Δv left, m/s; negative (the shortfall) when it falls short there.</summary>
        public double Reserve => DesignTrim.Flies ? DesignTrim.Flight.ResidualDeltaV : -(DesignTrim.Flight?.Shortfall ?? 0);

        /// <summary>
        /// The reserve as a share of the last ascent stage's whole Δv (v_e ln(m_i/m_b)) at the design payload — the facts of the trim the
        /// reserve comes from (<see cref="DesignTrim"/>), not of a lighter retrim.
        /// </summary>
        public double ReserveShare
        {
            get
            {
                double stage = DesignTrim.Facts.UpperStageDeltaV;
                return stage > 0 ? Reserve / stage : 0;
            }
        }

        /// <summary>(proven − design) / design payload: what the design carries beyond what it was drawn for.</summary>
        public double PayloadMargin => Design.DesignPayload > 0 ? (Payload - Design.DesignPayload) / Design.DesignPayload : 0;

        /// <summary>The losses of the trim's chosen flight.</summary>
        public AscentLosses Losses => Trim.Flight?.Losses ?? default;

        public IReadOnlyList<EngineOutFlight> EngineOut { get; }

        /// <summary>
        /// The earliest engine-out time from which every later one checked still reaches the orbit, s from lift-off; NaN when the last one
        /// checked fails (or none was checked).
        /// </summary>
        public double SurvivesEngineOutFrom
        {
            get
            {
                double from = double.NaN;
                for (int i = EngineOut.Count - 1; i >= 0 && EngineOut[i].Outcome.ReachedOrbit; i--)
                {
                    from = EngineOut[i].Time;
                }

                return from;
            }
        }

        /// <summary>The engine-out verdict in words.</summary>
        public string EngineOutVerdict => EngineOut.Count == 0 ? "not checked"
            : double.IsNaN(SurvivesEngineOutFrom) ? "does not survive an engine out"
            : $"survives one engine out from T+{SurvivesEngineOutFrom:F0} s";

        /// <summary>Flights flown (trim, payload search, engine-out checks).</summary>
        public int Flights { get; }

        /// <summary>Wall time the proof took (not a simulation result).</summary>
        public TimeSpan WallTime { get; }

        public override string ToString() => !Flies
            ? $"{Design.Name}: cannot fly to {Target} — {FindingLine}; {Reason} ({Flights} flights, {WallTime.TotalSeconds:F1} s)"
            : $"{Design.Name}: {(JustShort ? FindingLine + "; " : string.Empty)}{Payload / 1000:F2} t to {Target} (designed {Design.DesignPayload / 1000:F2} t, {PayloadMargin:P1}); first-flight reserve {Reserve:F0} m/s " +
              $"({ReserveShare:P1} of the upper stage); {Trim.Reason}; {Losses}; max q {Trim.Flight.MaxDynamicPressure / 1000:F1} kPa, peak joint " +
              $"{Trim.Flight.MaxUtilisation:P0} ({Trim.Flight.WorstJoint}){(TrimPayload != Design.DesignPayload ? $"; trimmed at {TrimPayload / 1000:F2} t" : "")}; engine out: {EngineOutVerdict}; {Flights} flights, {WallTime.TotalSeconds:F1} s";
    }

    /// <summary>
    /// Proves a design to a target (S7 T1): the trim at the design payload picks the program — when no setting gets the design payload there for
    /// want of Δv, the trim runs again at a payload lighter by what the shortfall is worth (the rocket equation on the last ascent stage, half
    /// again for the stages below), at most <see cref="LighterTrims"/> times; a design refused for a weak upper stage is tried lighter the same
    /// way when it is a near miss (S8 T1: the lighter payload is at least <see cref="NearMissPayloadShare"/> of the design's — a stage that
    /// misses by a few m/s carries a little less; one that cannot hold itself up is not flown three times over); the payload search flies the program at other payloads for the
    /// payload it really carries; the optional engine-out flights lose one first-stage engine at each time given. Async (a
    /// <see cref="Task"/> on the thread pool, its flights on worker threads), cancellable, safe from any thread; the result's simulation figures
    /// do not depend on threads or timing.
    /// </summary>
    public interface IFlightProof
    {
        Task<ProofResult> Prove(IProofDesign design, AscentTarget target, ProofOptions options, CancellationToken cancellation, IProgress<ProofProgress> progress = null);
    }

    /// <inheritdoc cref="IFlightProof"/>
    public sealed class FlightProof : IFlightProof
    {
        /// <summary>Trims at a lighter payload after a design payload short of the target.</summary>
        public const int LighterTrims = 2;

        /// <summary>The lighter payload takes this many times what the shortfall is worth on the last ascent stage alone.</summary>
        const double LighterFactor = 1.5;

        /// <summary>
        /// A lighter trim sheds at least this share of the payload (S8 T1): the Δv a weak stage reports missing understates what it loses
        /// holding altitude, so a step worth only those few m/s falls short again (the spike's #33: 6 m/s short at 58.8 t, flies at 57.0 t).
        /// The payload search then flies the program heavier again, up to what it really carries.
        /// </summary>
        public const double LighterMinimumShare = 0.03;

        /// <summary>
        /// A weak upper stage is a near miss — tried again lighter — when the lighter payload is at least this share of the payload it fell
        /// short with (below it the stage is plainly too weak, and the refusal says so).
        /// </summary>
        public const double NearMissPayloadShare = 0.5;

        readonly IAscentTrim _trim;
        readonly IAscentRunner _runner;
        readonly AscentTrimSettings _settings;

        public FlightProof(IAscentTrim trim, IAscentRunner runner, AscentTrimSettings settings)
        {
            _trim = trim;
            _runner = runner;
            _settings = settings;
        }

        public Task<ProofResult> Prove(IProofDesign design, AscentTarget target, ProofOptions options, CancellationToken cancellation,
            IProgress<ProofProgress> progress = null) => Task.Run(() => Run(design, target, options, cancellation, progress), cancellation);

        ProofResult Run(IProofDesign design, AscentTarget target, ProofOptions options, CancellationToken cancellation, IProgress<ProofProgress> progress)
        {
            Stopwatch clock = Stopwatch.StartNew();
            int flights = 0;
            double aboard = design.DesignPayload;
            var counter = new Counter(p => progress?.Report(new ProofProgress(ProofProgress.TrimStage, flights + p.Flown, flights + p.Total, aboard, p.Last, p.LastProgram,
                p.Best, p.Best != null ? aboard : 0)));
            AscentTrimResult designTrim = _trim.Search(design.At(design.DesignPayload), options.Site, target, cancellation, counter);
            flights += designTrim.Flights;
            AscentTrimResult trim = designTrim;
            double trimPayload = design.DesignPayload;
            for (int retry = 0; retry < LighterTrims && FellShort(trim); retry++)
            {
                double lighter = System.Math.Min(trimPayload + LighterFactor * PayloadSearch.PayloadFor(trim.Flight.Facts, -trim.Flight.Shortfall),
                    (1 - LighterMinimumShare) * trimPayload);
                if (!(lighter > PayloadPartDesign.MinimumPayload) || (trim.Refusal == TrimRefusal.WeakUpperStage && lighter < NearMissPayloadShare * trimPayload))
                {
                    break;
                }

                trimPayload = lighter;
                aboard = lighter;
                trim = _trim.Search(design.At(trimPayload), options.Site, target, cancellation, counter);
                flights += trim.Flights;
            }

            if (!trim.Flies)
            {
                return new ProofResult(design, target, designTrim, designTrim, design.DesignPayload, null, null, null, flights, clock.Elapsed);
            }

            AscentOutcome heaviest = trim.Flight;
            double heaviestPayload = trimPayload;
            int planned = flights + options.MaxPayloadFlights - 1;
            var trials = new Trials(_runner, design, options.Site, trim, trimPayload, _settings.TimeLimit, cancellation, (payload, outcome) =>
            {
                flights++;
                if (outcome.ReachedOrbit && payload > heaviestPayload)
                {
                    heaviest = outcome;
                    heaviestPayload = payload;
                }

                progress?.Report(new ProofProgress(ProofProgress.PayloadStage, flights, System.Math.Max(planned, flights), payload, outcome, trim.Program, heaviest,
                    heaviestPayload));
            });
            PayloadSearchResult payload = PayloadSearch.Run(trials, trimPayload, options.Tolerance, options.MaxPayloadFlights);
            AscentOutcome payloadFlight = trials.Outcome(payload.Best.Payload);

            var engineOut = new List<EngineOutFlight>();
            if (options.EngineOutTimes.Count > 0)
            {
                var batch = new List<AscentFlight>();
                foreach (double time in options.EngineOutTimes)
                {
                    batch.Add(new AscentFlight(design.At(trimPayload), options.Site, trim.Program, new EngineOutPlan(time), _settings.TimeLimit));
                }

                int before = flights;
                AscentOutcome[] outcomes = FlightBatch.Fly(_runner, batch, _settings.Parallelism, cancellation,
                    (finished, index, outcome) => progress?.Report(new ProofProgress(ProofProgress.EngineOutStage, before + finished, before + batch.Count, trimPayload,
                        outcome, trim.Program, heaviest, heaviestPayload)));
                flights += outcomes.Length;
                for (int i = 0; i < outcomes.Length; i++)
                {
                    engineOut.Add(new EngineOutFlight(options.EngineOutTimes[i], outcomes[i]));
                }
            }

            return new ProofResult(design, target, designTrim, trim, trimPayload, payload, payloadFlight, engineOut, flights, clock.Elapsed);
        }

        /// <summary>A trim that found no program because its closest flight ran out of Δv (refused for that, or for the weak stage that caused it).</summary>
        static bool FellShort(AscentTrimResult trim) =>
            (trim.Refusal == TrimRefusal.NotEnoughDeltaV || trim.Refusal == TrimRefusal.WeakUpperStage) && trim.Flight != null && trim.Flight.Shortfall > 0;

        /// <summary>The payload search's flights: the trim's program at each payload; the trim's own payload's flight is the trim's, not flown again.</summary>
        sealed class Trials : IPayloadTrials
        {
            readonly IAscentRunner _runner;
            readonly IProofDesign _design;
            readonly ILaunchSite _site;
            readonly AscentTrimResult _trim;
            readonly double _timeLimit;
            readonly CancellationToken _cancellation;
            readonly Action<double, AscentOutcome> _flown;
            readonly Dictionary<double, AscentOutcome> _outcomes = new Dictionary<double, AscentOutcome>();

            public Trials(IAscentRunner runner, IProofDesign design, ILaunchSite site, AscentTrimResult trim, double trimPayload, double timeLimit,
                CancellationToken cancellation, Action<double, AscentOutcome> flown)
            {
                _runner = runner;
                _design = design;
                _site = site;
                _trim = trim;
                _timeLimit = timeLimit;
                _cancellation = cancellation;
                _flown = flown;
                _outcomes[trimPayload] = trim.Flight;
            }

            public PayloadTrial Fly(double payload)
            {
                if (!_outcomes.TryGetValue(payload, out AscentOutcome outcome))
                {
                    outcome = _runner.Fly(new AscentFlight(_design.At(payload), _site, _trim.Program, EngineOutPlan.None, _timeLimit), _cancellation);
                    _outcomes[payload] = outcome;
                    _flown(payload, outcome);
                }

                LaunchFacts f = outcome.Facts;
                return new PayloadTrial(payload, outcome.ReachedOrbit, outcome.ResidualDeltaV, f.UpperStageIgnitionMass, f.UpperStageBurnoutMass, f.UpperStageExhaustVelocity);
            }

            public AscentOutcome Outcome(double payload) => _outcomes.TryGetValue(payload, out AscentOutcome outcome) ? outcome : null;
        }

        /// <summary>Forwards a trim's progress to a callback (re-worded as the proof's).</summary>
        sealed class Counter : IProgress<TrimProgress>
        {
            readonly Action<TrimProgress> _report;

            public Counter(Action<TrimProgress> report) => _report = report;

            public void Report(TrimProgress value) => _report(value);
        }
    }
}
