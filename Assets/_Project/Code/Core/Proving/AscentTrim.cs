using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;

namespace Spatium.Core.Proving
{
    /// <summary>Why a trim found no program that flies a design (<see cref="AscentTrimResult.Refusal"/>).</summary>
    public enum TrimRefusal
    {
        /// <summary>A program flies it.</summary>
        None = 0,

        /// <summary>It does not lift off: its first stage's thrust-to-weight at the pad is 1 or less.</summary>
        NeverLeavesPad = 1,

        /// <summary>A stage after the first lights at a thrust-to-weight under the settings' weak-stage figure: it falls back while it burns.</summary>
        WeakUpperStage = 2,

        /// <summary>Its stages cannot give the Δv the orbit needs on any setting.</summary>
        NotEnoughDeltaV = 3,

        /// <summary>Every setting broke it up.</summary>
        BreaksUp = 4,

        /// <summary>Powered guidance converged on no setting.</summary>
        GuidanceFails = 5,

        /// <summary>The target cannot be flown from the site directly (an inclination under its latitude).</summary>
        TargetUnreachable = 6,
    }

    /// <summary>What a trim found (immutable; no wall-clock figure): the program chosen and its flight, or why none flies.</summary>
    public sealed class AscentTrimResult
    {
        public AscentTrimResult(TrimRefusal refusal, string reason, AscentParameters program, AscentOutcome flight, LaunchFacts facts, int flights, int working)
        {
            Refusal = refusal;
            Reason = reason;
            Program = program;
            Flight = flight;
            Facts = facts;
            Flights = flights;
            Working = working;
        }

        public bool Flies => Refusal == TrimRefusal.None;
        public TrimRefusal Refusal { get; }

        /// <summary>The plain reason: the chosen setting and what it left, or the dominant reason it cannot fly.</summary>
        public string Reason { get; }

        /// <summary>The program chosen (the most Δv left); null when nothing flies.</summary>
        public AscentParameters Program { get; }

        /// <summary>The chosen program's flight; when nothing flies, the candidate that came closest (the seed when all failed alike).</summary>
        public AscentOutcome Flight { get; }

        public LaunchFacts Facts { get; }

        /// <summary>Flights flown.</summary>
        public int Flights { get; }

        /// <summary>Settings that reached the orbit.</summary>
        public int Working { get; }
    }

    /// <summary>
    /// A trim's progress after each flight (a rehearsal): how many are flown of how many, how many reached the orbit, the flight just
    /// finished with its program, and the best so far (the most Δv left; null until one reaches the orbit). The order rehearsals finish
    /// in is the threads'; the trim's result does not depend on it.
    /// </summary>
    public readonly struct TrimProgress
    {
        public TrimProgress(int flown, int total, int working, AscentOutcome last, AscentParameters lastProgram, AscentOutcome best, AscentParameters bestProgram)
        {
            Flown = flown;
            Total = total;
            Working = working;
            Last = last;
            LastProgram = lastProgram;
            Best = best;
            BestProgram = bestProgram;
        }

        public int Flown { get; }
        public int Total { get; }
        public int Working { get; }
        public AscentOutcome Last { get; }
        public AscentParameters LastProgram { get; }
        public AscentOutcome Best { get; }
        public AscentParameters BestProgram { get; }
    }

    /// <summary>
    /// Picks the ascent program a design flies (S7 T1): the seed — the fitted kick (<see cref="AscentKick.Fitted"/>) at the seed's pitch-over and
    /// max-Q — then the grid of open-loop settings, every one flown on the real simulation, in parallel; the setting that reaches the target
    /// with the most Δv left wins (ties: the first in the list, the seed first). Deterministic whatever the threads do; cancellable.
    /// </summary>
    public interface IAscentTrim
    {
        /// <summary>The trim on the thread pool (its flights on worker threads); <paramref name="flown"/> hears of each flight finished.</summary>
        Task<AscentTrimResult> Trim(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<TrimProgress> flown = null);

        /// <summary>The same trim, waited for on the calling thread (its flights on worker threads).</summary>
        AscentTrimResult Search(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<TrimProgress> flown);
    }

    /// <inheritdoc cref="IAscentTrim"/>
    public sealed class AscentTrim : IAscentTrim
    {
        readonly IAscentRunner _runner;
        readonly IPadReadout _pad;
        readonly AscentTrimSettings _settings;

        public AscentTrim(IAscentRunner runner, IPadReadout pad, AscentTrimSettings settings)
        {
            _runner = runner;
            _pad = pad;
            _settings = settings;
        }

        public Task<AscentTrimResult> Trim(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<TrimProgress> flown = null) =>
            Task.Run(() => Search(vehicle, site, target, cancellation, flown), cancellation);

        public AscentTrimResult Search(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<TrimProgress> flown)
        {
            LaunchFacts facts = _pad.Read(vehicle, site);
            double azimuth = LaunchAzimuth.ForInclination(target.Inclination, facts.Latitude, facts.PadEastSpeed, facts.CircularSpeed(target.Altitude));
            if (double.IsNaN(azimuth))
            {
                return new AscentTrimResult(TrimRefusal.TargetUnreachable,
                    $"{target} is not reached directly from {site.Name} (latitude {facts.Latitude * MathD.RadiansToDegrees:F1}°)", null, null, facts, 0, 0);
            }

            AscentParameters baseline = _settings.Template.WithTarget(target.Altitude, azimuth);
            List<AscentParameters> candidates = Candidates(baseline, facts.LiftOffThrustToWeight);
            var search = new Batches(_runner, _settings, vehicle, site, candidates, cancellation, flown);
            int kicks = _settings.Kicks.Count, rows = (candidates.Count - 1) / kicks;
            if (_settings.NarrowKickSteps <= 0)
            {
                search.Fly(search.Unflown());
                return Choose(candidates, search.Outcomes, facts);
            }

            // From the seed outwards: every row (a pitch-over speed and a max-Q limit) starts around the grid's kick nearest the fitted one
            // and is climbed along its kicks while its best lies on the edge of what it has flown.
            int centre = Nearest(_settings.Kicks, AscentKick.Fitted(facts.LiftOffThrustToWeight)), steps = _settings.NarrowKickSteps;
            var low = new int[rows];
            var high = new int[rows];
            var batch = new List<int> { 0 };
            for (int row = 0; row < rows; row++)
            {
                low[row] = System.Math.Max(0, centre - steps);
                high[row] = System.Math.Min(kicks - 1, centre + steps);
                AddKicks(batch, row, low[row], high[row], kicks);
            }

            while (batch.Count > 0)
            {
                search.Fly(batch);
                batch = new List<int>();
                for (int row = 0; row < rows; row++)
                {
                    int best = BestKick(search.Outcomes, row, low[row], high[row], kicks);
                    if (best < 0)
                    {
                        continue;
                    }

                    if (best == low[row] && low[row] > 0)
                    {
                        int to = System.Math.Max(0, low[row] - steps);
                        AddKicks(batch, row, to, low[row] - 1, kicks);
                        low[row] = to;
                    }

                    if (best == high[row] && high[row] < kicks - 1)
                    {
                        int to = System.Math.Min(kicks - 1, high[row] + steps);
                        AddKicks(batch, row, high[row] + 1, to, kicks);
                        high[row] = to;
                    }
                }
            }

            if (!search.AnyReached)
            {
                search.Fly(search.Unflown());
            }

            return Choose(candidates, search.Outcomes, facts);
        }

        /// <summary>The grid's candidates of row <paramref name="row"/> with kicks <paramref name="from"/>…<paramref name="to"/> (candidate 0 is the seed).</summary>
        static void AddKicks(List<int> batch, int row, int from, int to, int kicks)
        {
            for (int k = from; k <= to; k++)
            {
                batch.Add(1 + row * kicks + k);
            }
        }

        /// <summary>The kick (its place in the grid) of a row's flight with the most Δv left among those flown that reached the orbit; −1 when none did.</summary>
        static int BestKick(AscentOutcome[] outcomes, int row, int from, int to, int kicks)
        {
            int best = -1;
            for (int k = from; k <= to; k++)
            {
                AscentOutcome o = outcomes[1 + row * kicks + k];
                if (o != null && o.ReachedOrbit && (best < 0 || o.ResidualDeltaV > outcomes[1 + row * kicks + best].ResidualDeltaV))
                {
                    best = k;
                }
            }

            return best;
        }

        static int Nearest(IReadOnlyList<double> values, double value)
        {
            int nearest = 0;
            for (int i = 1; i < values.Count; i++)
            {
                if (System.Math.Abs(values[i] - value) < System.Math.Abs(values[nearest] - value))
                {
                    nearest = i;
                }
            }

            return nearest;
        }

        /// <summary>
        /// A trim's flights, flown a batch at a time: each candidate's outcome at its place in the list (null while unflown), and the progress
        /// after every flight — how many flown of those asked for so far, the flight just finished and the best so far.
        /// </summary>
        sealed class Batches
        {
            readonly IAscentRunner _runner;
            readonly AscentTrimSettings _settings;
            readonly FlightVehicle _vehicle;
            readonly ILaunchSite _site;
            readonly List<AscentParameters> _candidates;
            readonly CancellationToken _cancellation;
            readonly IProgress<TrimProgress> _progress;
            int _flown, _asked, _working, _best = -1;

            public Batches(IAscentRunner runner, AscentTrimSettings settings, FlightVehicle vehicle, ILaunchSite site, List<AscentParameters> candidates,
                CancellationToken cancellation, IProgress<TrimProgress> progress)
            {
                _runner = runner;
                _settings = settings;
                _vehicle = vehicle;
                _site = site;
                _candidates = candidates;
                _cancellation = cancellation;
                _progress = progress;
                Outcomes = new AscentOutcome[candidates.Count];
            }

            public AscentOutcome[] Outcomes { get; }
            public bool AnyReached => _working > 0;

            public List<int> Unflown()
            {
                var list = new List<int>();
                for (int i = 0; i < Outcomes.Length; i++)
                {
                    if (Outcomes[i] == null)
                    {
                        list.Add(i);
                    }
                }

                return list;
            }

            public void Fly(List<int> indices)
            {
                var flights = new List<AscentFlight>(indices.Count);
                foreach (int i in indices)
                {
                    flights.Add(new AscentFlight(_vehicle, _site, _candidates[i], EngineOutPlan.None, _settings.TimeLimit));
                }

                _asked += flights.Count;
                FlightBatch.Fly(_runner, flights, _settings.Parallelism, _cancellation, (finished, index, o) =>
                {
                    // Under the batch's lock: one report at a time.
                    int candidate = indices[index];
                    _flown++;
                    if (o.ReachedOrbit)
                    {
                        _working++;
                        if (_best < 0 || o.ResidualDeltaV > Outcomes[_best].ResidualDeltaV)
                        {
                            _best = candidate;
                        }
                    }

                    Outcomes[candidate] = o;
                    _progress?.Report(new TrimProgress(_flown, _asked, _working, o, _candidates[candidate], _best < 0 ? null : Outcomes[_best],
                        _best < 0 ? null : _candidates[_best]));
                });
            }
        }

        /// <summary>The seed, then the grid (pitch-over, then max-Q, then kick, each in the settings' order).</summary>
        List<AscentParameters> Candidates(AscentParameters baseline, double liftOffThrustToWeight)
        {
            var list = new List<AscentParameters> { baseline.WithOpenLoop(_settings.SeedPitchOverSpeed, AscentKick.Fitted(liftOffThrustToWeight), _settings.SeedDynamicPressureLimit) };
            foreach (double pitchOver in _settings.PitchOverSpeeds)
            {
                foreach (double maxQ in _settings.DynamicPressureLimits)
                {
                    foreach (double kick in _settings.Kicks)
                    {
                        list.Add(baseline.WithOpenLoop(pitchOver, kick, maxQ));
                    }
                }
            }

            return list;
        }

        /// <summary>The choice among the candidates flown (those never flown — a narrowed search — are left out; the list's order is kept, the seed first).</summary>
        AscentTrimResult Choose(List<AscentParameters> all, AscentOutcome[] flown, LaunchFacts facts)
        {
            var candidates = new List<AscentParameters>(all.Count);
            var list = new List<AscentOutcome>(all.Count);
            for (int i = 0; i < flown.Length; i++)
            {
                if (flown[i] != null)
                {
                    candidates.Add(all[i]);
                    list.Add(flown[i]);
                }
            }

            AscentOutcome[] outcomes = list.ToArray();
            int best = -1, working = 0;
            for (int i = 0; i < outcomes.Length; i++)
            {
                if (outcomes[i].ReachedOrbit)
                {
                    working++;
                    if (best < 0 || outcomes[i].ResidualDeltaV > outcomes[best].ResidualDeltaV)
                    {
                        best = i;
                    }
                }
            }

            if (best >= 0)
            {
                AscentParameters program = candidates[best];
                string reason = $"pitch-over {program.PitchOverSpeed:F0} m/s, kick {program.PitchKick * MathD.RadiansToDegrees:F1}°, max-Q {program.MaxDynamicPressure / 1000:F0} kPa: " +
                                outcomes[best].Reason + $" ({working} of {outcomes.Length} settings fly)";
                return new AscentTrimResult(TrimRefusal.None, reason, program, outcomes[best], facts, outcomes.Length, working);
            }

            TrimRefusal refusal = Refuse(outcomes, facts, out string why, out int closest);
            return new AscentTrimResult(refusal, why, null, outcomes[closest], facts, outcomes.Length, 0);
        }

        /// <summary>
        /// The dominant reason nothing flies, and the candidate closest to orbit: no lift-off; a weak upper stage when one is under the weak-stage
        /// figure (whatever ended its flights); every setting broken up (the seed's break quoted); powered guidance never converging when that is
        /// what most settings did; else not enough Δv (the smallest shortfall quoted).
        /// </summary>
        TrimRefusal Refuse(AscentOutcome[] outcomes, LaunchFacts facts, out string reason, out int closest)
        {
            closest = 0;
            if (!(facts.LiftOffThrustToWeight > 1))
            {
                reason = $"it does not leave the pad: lift-off thrust-to-weight {facts.LiftOffThrustToWeight:F2}";
                return TrimRefusal.NeverLeavesPad;
            }

            int broke = 0, unconverged = 0, shortest = -1;
            for (int i = 0; i < outcomes.Length; i++)
            {
                AscentOutcome o = outcomes[i];
                broke += o.Kind == AscentOutcomeKind.BrokeUp ? 1 : 0;
                unconverged += o.Kind == AscentOutcomeKind.GuidanceDidNotConverge ? 1 : 0;
                if (o.Kind == AscentOutcomeKind.FellShort && o.Shortfall > 0 && (shortest < 0 || o.Shortfall < outcomes[shortest].Shortfall))
                {
                    shortest = i;
                }
            }

            closest = shortest >= 0 ? shortest : 0;
            int weak = facts.WeakestUpperStage(out double weakTwr);
            if (weak >= 0 && weakTwr < _settings.WeakStageThrustToWeight)
            {
                // First: a stage that cannot hold itself up falls back into the air while it burns, so what ends the flight — a shortfall, or a
                // fairing that breaks as it sinks into thicker air (the spike's #22) — follows from it.
                reason = $"the upper stage is too weak to hold altitude after staging: thrust-to-weight {weakTwr:F2} at ignition (stage {weak + 1} of {facts.StageCount})";
                return TrimRefusal.WeakUpperStage;
            }

            if (broke == outcomes.Length)
            {
                reason = "every setting breaks it up; the seed's: " + outcomes[0].Reason;
                return TrimRefusal.BreaksUp;
            }

            if (2 * unconverged > outcomes.Length)
            {
                reason = $"powered guidance did not converge on {unconverged} of {outcomes.Length} settings";
                return TrimRefusal.GuidanceFails;
            }

            reason = shortest >= 0
                ? $"not enough Δv: the best setting fell short by {outcomes[shortest].Shortfall:F0} m/s"
                : "not enough Δv: no setting reached orbit";
            return TrimRefusal.NotEnoughDeltaV;
        }
    }
}
