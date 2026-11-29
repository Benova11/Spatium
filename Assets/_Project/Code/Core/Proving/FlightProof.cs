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

    /// <summary>A proof's progress: what it is doing and the flights flown so far.</summary>
    public readonly struct ProofProgress
    {
        public ProofProgress(string stage, int flights)
        {
            Stage = stage;
            Flights = flights;
        }

        /// <summary>"trim", "payload" or "engine out".</summary>
        public string Stage { get; }

        public int Flights { get; }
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
                LaunchFacts f = DesignTrim.Facts;
                double stage = f.UpperStageExhaustVelocity * System.Math.Log(f.UpperStageIgnitionMass / f.UpperStageBurnoutMass);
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
            ? $"{Design.Name}: cannot fly to {Target} — {Reason} ({Flights} flights, {WallTime.TotalSeconds:F1} s)"
            : $"{Design.Name}: {Payload / 1000:F2} t to {Target} (designed {Design.DesignPayload / 1000:F2} t, {PayloadMargin:P1}); first-flight reserve {Reserve:F0} m/s " +
              $"({ReserveShare:P1} of the upper stage); {Trim.Reason}; {Losses}; max q {Trim.Flight.MaxDynamicPressure / 1000:F1} kPa, peak joint " +
              $"{Trim.Flight.MaxUtilisation:P0} ({Trim.Flight.WorstJoint}){(TrimPayload != Design.DesignPayload ? $"; trimmed at {TrimPayload / 1000:F2} t" : "")}; engine out: {EngineOutVerdict}; {Flights} flights, {WallTime.TotalSeconds:F1} s";
    }

    /// <summary>
    /// Proves a design to a target (S7 T1): the trim at the design payload picks the program — when no setting gets the design payload there for
    /// want of Δv, the trim runs again at a payload lighter by what the shortfall is worth (the rocket equation on the last ascent stage, half
    /// again for the stages below), at most <see cref="LighterTrims"/> times; the payload search flies the program at other payloads for the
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
            var counter = new Counter(n => progress?.Report(new ProofProgress("trim", flights + n)));
            AscentTrimResult designTrim = _trim.Search(design.At(design.DesignPayload), options.Site, target, cancellation, counter);
            flights += designTrim.Flights;
            AscentTrimResult trim = designTrim;
            double trimPayload = design.DesignPayload;
            for (int retry = 0; retry < LighterTrims && trim.Refusal == TrimRefusal.NotEnoughDeltaV && trim.Flight != null && trim.Flight.Shortfall > 0; retry++)
            {
                double lighter = trimPayload + LighterFactor * PayloadSearch.PayloadFor(trim.Flight.Facts, -trim.Flight.Shortfall);
                if (!(lighter > PayloadPartDesign.MinimumPayload))
                {
                    break;
                }

                trimPayload = lighter;
                trim = _trim.Search(design.At(trimPayload), options.Site, target, cancellation, counter);
                flights += trim.Flights;
            }

            if (!trim.Flies)
            {
                return new ProofResult(design, target, designTrim, designTrim, design.DesignPayload, null, null, null, flights, clock.Elapsed);
            }

            var trials = new Trials(_runner, design, options.Site, trim, trimPayload, _settings.TimeLimit, cancellation, () =>
            {
                flights++;
                progress?.Report(new ProofProgress("payload", flights));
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
                    finished => progress?.Report(new ProofProgress("engine out", before + finished)));
                flights += outcomes.Length;
                for (int i = 0; i < outcomes.Length; i++)
                {
                    engineOut.Add(new EngineOutFlight(options.EngineOutTimes[i], outcomes[i]));
                }
            }

            return new ProofResult(design, target, designTrim, trim, trimPayload, payload, payloadFlight, engineOut, flights, clock.Elapsed);
        }

        /// <summary>The payload search's flights: the trim's program at each payload; the trim's own payload's flight is the trim's, not flown again.</summary>
        sealed class Trials : IPayloadTrials
        {
            readonly IAscentRunner _runner;
            readonly IProofDesign _design;
            readonly ILaunchSite _site;
            readonly AscentTrimResult _trim;
            readonly double _timeLimit;
            readonly CancellationToken _cancellation;
            readonly Action _flown;
            readonly Dictionary<double, AscentOutcome> _outcomes = new Dictionary<double, AscentOutcome>();

            public Trials(IAscentRunner runner, IProofDesign design, ILaunchSite site, AscentTrimResult trim, double trimPayload, double timeLimit,
                CancellationToken cancellation, Action flown)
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
                    _flown();
                }

                LaunchFacts f = outcome.Facts;
                return new PayloadTrial(payload, outcome.ReachedOrbit, outcome.ResidualDeltaV, f.UpperStageIgnitionMass, f.UpperStageBurnoutMass, f.UpperStageExhaustVelocity);
            }

            public AscentOutcome Outcome(double payload) => _outcomes.TryGetValue(payload, out AscentOutcome outcome) ? outcome : null;
        }

        /// <summary>Forwards a count to a callback (the trim's progress, re-worded as the proof's).</summary>
        sealed class Counter : IProgress<int>
        {
            readonly Action<int> _report;

            public Counter(Action<int> report) => _report = report;

            public void Report(int value) => _report(value);
        }
    }
}
