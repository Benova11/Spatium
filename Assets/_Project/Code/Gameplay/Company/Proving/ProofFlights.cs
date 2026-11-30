using System;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;

namespace Spatium.Gameplay.Company.Proving
{
    /// <summary>
    /// One rehearsal of a proof, as the Design desk lists it (immutable, SI): which flight it was, the payload aboard, the open-loop
    /// settings it flew, how far it got, and what it left — Δv to spare when it reached the orbit, the Δv it was short by when it did not.
    /// </summary>
    public sealed class ProofRehearsal
    {
        public ProofRehearsal(int index, double payloadKg, double pitchOverSpeedMs, double pitchKickRad, double maxDynamicPressurePa, FlightBeat beatReached,
            bool reachedOrbit, double reserveMs, double shortByMs, string outcome)
        {
            Index = index;
            PayloadKg = payloadKg;
            PitchOverSpeedMs = pitchOverSpeedMs;
            PitchKickRad = pitchKickRad;
            MaxDynamicPressurePa = maxDynamicPressurePa;
            BeatReached = beatReached;
            ReachedOrbit = reachedOrbit;
            ReserveMs = reserveMs;
            ShortByMs = shortByMs;
            Outcome = outcome ?? string.Empty;
        }

        /// <summary>1 for the first flight finished (the order flights finish in is the threads').</summary>
        public int Index { get; }

        public double PayloadKg { get; }
        public double PitchOverSpeedMs { get; }
        public double PitchKickRad { get; }
        public double MaxDynamicPressurePa { get; }
        public FlightBeat BeatReached { get; }
        public bool ReachedOrbit { get; }

        /// <summary>Δv left at orbit, m/s (0 when it did not reach it).</summary>
        public double ReserveMs { get; }

        /// <summary>Δv missing, m/s (0 when it reached the orbit, or broke before the question arose).</summary>
        public double ShortByMs { get; }

        /// <summary>The simulation's own line for the flight.</summary>
        public string Outcome { get; }
    }

    /// <summary>
    /// A proof under way (immutable snapshot; what the Design desk's rehearsal stream shows): the record being proven, what the proof is
    /// doing, rehearsals flown of those planned so far, the rehearsal just finished, and the best so far — the most Δv left while the
    /// climb is trimmed, the heaviest payload carried once payloads are tried. <see cref="Idle"/> when nothing is being proven.
    /// </summary>
    public sealed class ProofActivity
    {
        public static readonly ProofActivity Idle = new ProofActivity(string.Empty, string.Empty, string.Empty, 0, string.Empty, 0, 0, null, double.NaN, 0);

        public ProofActivity(string fingerprint, string destinationId, string designId, int block, string stage, int flights, int planned, ProofRehearsal last,
            double bestReserveMs, double bestPayloadKg)
        {
            Fingerprint = fingerprint;
            DestinationId = destinationId;
            DesignId = designId;
            Block = block;
            Stage = stage;
            Flights = flights;
            Planned = planned;
            Last = last;
            BestReserveMs = bestReserveMs;
            BestPayloadKg = bestPayloadKg;
        }

        public bool Running => Fingerprint.Length > 0;
        public string Fingerprint { get; }
        public string DestinationId { get; }
        public string DesignId { get; }

        /// <summary>The block the record is for: the design's own, or its next — a draft on the desk.</summary>
        public int Block { get; }

        /// <summary>The simulation's stage name: "trim", "payload" or "engine out".</summary>
        public string Stage { get; }

        public int Flights { get; }
        public int Planned { get; }

        /// <summary>The rehearsal just finished; null before the first.</summary>
        public ProofRehearsal Last { get; }

        /// <summary>The Δv left by the best rehearsal so far, m/s; NaN until one reaches the orbit.</summary>
        public double BestReserveMs { get; }

        /// <summary>The payload aboard the best rehearsal so far, kg (0 until one reaches the orbit).</summary>
        public double BestPayloadKg { get; }
    }

    /// <summary>
    /// Flies one proof: a ticket of the company's in, the finished <see cref="ProofReport"/> out, off the calling thread, cancellable,
    /// with a rehearsal stream. It changes nothing in the company — the proof service takes the report in by command.
    /// </summary>
    public interface IProofFlights
    {
        Task<ProofReport> Prove(ProofTicket ticket, CancellationToken cancellation, IProgress<ProofActivity> progress);
    }

    /// <summary>
    /// The simulation's Prove behind <see cref="IProofFlights"/> (S8 T1): the ticket's sheet drawn into its vehicle
    /// (<see cref="ISheetDesigns"/>), trimmed at a little under the payload the hall estimates to the destination and flown by
    /// <c>Spatium.Core.Proving.IFlightProof</c> on the thread pool; the result re-worded as the company's report. The report's figures
    /// are the simulation's and do not depend on threads or timing.
    /// </summary>
    public sealed class SimulationProofFlights : IProofFlights
    {
        readonly ISheetMapping _mapping;
        readonly ISheetDesigns _designs;
        readonly IFlightEstimator _estimator;
        readonly IFlightProof _proof;
        readonly ILaunchSite _site;

        public SimulationProofFlights(ISheetMapping mapping, ISheetDesigns designs, IFlightEstimator estimator, IFlightProof proof, ILaunchSite site)
        {
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _designs = designs ?? throw new ArgumentNullException(nameof(designs));
            _estimator = estimator ?? throw new ArgumentNullException(nameof(estimator));
            _proof = proof ?? throw new ArgumentNullException(nameof(proof));
            _site = site ?? throw new ArgumentNullException(nameof(site));
        }

        public async Task<ProofReport> Prove(ProofTicket ticket, CancellationToken cancellation, IProgress<ProofActivity> progress)
        {
            if (ticket == null) throw new ArgumentNullException(nameof(ticket));
            FlightDestination destination = _mapping.Destination(ticket.DestinationId);
            if (!destination.Proven)
            {
                throw new ArgumentException($"The flight side does not prove '{ticket.DestinationId}'.", nameof(ticket));
            }

            if (!_designs.TryDraw(ticket.Sheet, out SheetVehicle vehicle, out string problem))
            {
                return new ProofReport(ticket.Fingerprint, ticket.DestinationId, false, 0, 0, 0, 0, 0, ProofProgramSettings.None,
                    new ProofVerdict(ProofVerdictKind.CannotBeBuilt, 0, 0, 0, ticket.Sheet.Stages.Count, problem), 0);
            }

            double estimate = _estimator.MaxPayloadKg(ticket.Sheet, ticket.DestinationId);
            double trimPayload = System.Math.Max(_mapping.Settings.MinimumDrawnPayload, _mapping.Settings.TrimPayloadShare * estimate);
            var design = new DrawnFor(vehicle, trimPayload);
            var relay = progress == null ? null : new Relay(ticket, progress);
            ProofResult result = await _proof.Prove(design, destination.Target, new ProofOptions(_site, null), cancellation, relay).ConfigureAwait(false);
            return Report(ticket, design, result);
        }

        static ProofReport Report(ProofTicket ticket, IProofDesign design, ProofResult result)
        {
            // The upper stage's whole Δv has one home (gate-4 S6): the launch facts of the trim the reserve comes from.
            double stage = result.DesignTrim.Facts.UpperStageDeltaV;
            AscentParameters program = result.Program;
            ProofProgramSettings settings = program == null ? ProofProgramSettings.None
                : new ProofProgramSettings(program.PitchOverSpeed, program.PitchKick, program.MaxDynamicPressure, program.TargetAltitude, program.LaunchAzimuth, result.TrimPayload);
            // The verdict crosses as a kind and its numbers (gate-4 S8) — a near miss too, when the design flies: the screens word it.
            return new ProofReport(ticket.Fingerprint, ticket.DestinationId, result.Flies, result.Payload, design.DesignPayload, Finite(result.Reserve),
                Finite(result.ReserveShare), stage > 0 ? stage : 0, settings, Verdict(result), result.Flights);
        }

        static ProofVerdict Verdict(ProofResult result)
        {
            int stages = result.DesignTrim.Facts.StageCount;
            ProofFinding finding = result.Finding;
            if (finding == ProofFinding.UpperStageTooWeak)
            {
                int weak = result.WeakStage(out double thrustToWeight);
                return new ProofVerdict(ProofVerdictKind.UpperStageTooWeak, 0, Finite(thrustToWeight), weak + 1, stages, string.Empty);
            }

            if (finding == ProofFinding.NeverLeavesPad)
            {
                return new ProofVerdict(ProofVerdictKind.DoesNotLiftOff, 0, Finite(result.DesignTrim.Facts.LiftOffThrustToWeight), 1, stages, string.Empty);
            }

            return new ProofVerdict(KindOf(finding), Finite(result.ShortBy), 0, 0, stages, string.Empty);
        }

        /// <summary>The one table from what the simulation's proof found to the company's verdict kind.</summary>
        public static ProofVerdictKind KindOf(ProofFinding finding)
        {
            switch (finding)
            {
                case ProofFinding.Flies: return ProofVerdictKind.Flies;
                case ProofFinding.JustShort: return ProofVerdictKind.JustShort;
                case ProofFinding.UpperStageTooWeak: return ProofVerdictKind.UpperStageTooWeak;
                case ProofFinding.NeverLeavesPad: return ProofVerdictKind.DoesNotLiftOff;
                case ProofFinding.BreaksUp: return ProofVerdictKind.BreaksUp;
                case ProofFinding.GuidanceFails: return ProofVerdictKind.GuidanceFails;
                case ProofFinding.TargetUnreachable: return ProofVerdictKind.OrbitNotReachable;
                default: return ProofVerdictKind.NotEnoughSpeed;
            }
        }

        static double Finite(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0 : value;

        /// <summary>The vehicle as built, proven from another payload than its structure was drawn for (the destination's own estimate).</summary>
        sealed class DrawnFor : IProofDesign
        {
            readonly SheetVehicle _vehicle;

            public DrawnFor(SheetVehicle vehicle, double payload)
            {
                _vehicle = vehicle;
                DesignPayload = payload;
            }

            public string Name => _vehicle.Name;
            public double DesignPayload { get; }
            public FlightVehicle At(double payload) => _vehicle.At(payload);
        }

        /// <summary>The simulation's progress as the desk's rehearsal stream.</summary>
        sealed class Relay : IProgress<ProofProgress>
        {
            readonly ProofTicket _ticket;
            readonly IProgress<ProofActivity> _progress;

            public Relay(ProofTicket ticket, IProgress<ProofActivity> progress)
            {
                _ticket = ticket;
                _progress = progress;
            }

            public void Report(ProofProgress p)
            {
                AscentOutcome o = p.Last;
                AscentParameters program = p.LastProgram;
                ProofRehearsal last = o == null || program == null ? null
                    : new ProofRehearsal(p.Flights, p.Payload, program.PitchOverSpeed, program.PitchKick, program.MaxDynamicPressure, BeatOf(o.Kind), o.ReachedOrbit,
                        o.ReachedOrbit ? o.ResidualDeltaV : 0, o.Shortfall, o.Reason);
                _progress.Report(new ProofActivity(_ticket.Fingerprint, _ticket.DestinationId, _ticket.DesignId, _ticket.Block, p.Stage, p.Flights, p.Planned, last,
                    p.Best != null ? p.Best.ResidualDeltaV : double.NaN, p.BestPayload));
            }
        }

        /// <summary>The one table from how a headless ascent ended to the furthest beat of the company's flight it reached.</summary>
        public static FlightBeat BeatOf(AscentOutcomeKind kind)
        {
            switch (kind)
            {
                case AscentOutcomeKind.ReachedOrbit:
                    return FlightBeat.Orbit;
                case AscentOutcomeKind.NeverLeftPad:
                    return FlightBeat.Liftoff;
                case AscentOutcomeKind.BrokeUp:
                    return FlightBeat.MaxQ;
                case AscentOutcomeKind.GuidanceDidNotConverge:
                    return FlightBeat.Staging;
                default:
                    return FlightBeat.UpperBurn;
            }
        }
    }
}
