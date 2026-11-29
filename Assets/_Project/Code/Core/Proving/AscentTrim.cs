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
    /// Picks the ascent program a design flies (S7 T1): the seed — the fitted kick (<see cref="AscentKick.Fitted"/>) at the seed's pitch-over and
    /// max-Q — then the grid of open-loop settings, every one flown on the real simulation, in parallel; the setting that reaches the target
    /// with the most Δv left wins (ties: the first in the list, the seed first). Deterministic whatever the threads do; cancellable.
    /// </summary>
    public interface IAscentTrim
    {
        /// <summary>The trim on the thread pool (its flights on worker threads); <paramref name="flown"/> counts the flights finished.</summary>
        Task<AscentTrimResult> Trim(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<int> flown = null);

        /// <summary>The same trim, waited for on the calling thread (its flights on worker threads).</summary>
        AscentTrimResult Search(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<int> flown);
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

        public Task<AscentTrimResult> Trim(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<int> flown = null) =>
            Task.Run(() => Search(vehicle, site, target, cancellation, flown), cancellation);

        public AscentTrimResult Search(FlightVehicle vehicle, ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<int> flown)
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
            var flights = new List<AscentFlight>(candidates.Count);
            foreach (AscentParameters program in candidates)
            {
                flights.Add(new AscentFlight(vehicle, site, program, EngineOutPlan.None, _settings.TimeLimit));
            }

            int done = 0;
            AscentOutcome[] outcomes = FlightBatch.Fly(_runner, flights, _settings.Parallelism, cancellation,
                () => flown?.Report(Interlocked.Increment(ref done)));
            return Choose(candidates, outcomes, facts);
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

        AscentTrimResult Choose(List<AscentParameters> candidates, AscentOutcome[] outcomes, LaunchFacts facts)
        {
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
