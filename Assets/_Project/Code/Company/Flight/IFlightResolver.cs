using System;
using System.Collections.Generic;

namespace Spatium.Company.Flight
{
    /// <summary>
    /// A way a flight can fail that the company knows about and the flight side draws: a first-time item (a stretched tank, a new
    /// engine's first flight) or a routine part (an engine, the structure). The company says what and how likely (its heritage and
    /// reliability data); the flight side says whether it happens on this flight. <see cref="EngineId"/> is empty when no engine is to blame.
    /// </summary>
    public sealed class FlightRisk
    {
        public FlightRisk(string key, string label, double chance, FlightBeat beat, string part, IReadOnlyList<string> causes, string engineId)
        {
            Key = key ?? string.Empty;
            Label = label ?? string.Empty;
            Chance = chance;
            Beat = beat;
            Part = part ?? string.Empty;
            Causes = causes ?? Array.Empty<string>();
            EngineId = engineId ?? string.Empty;
        }

        /// <summary>A stable key for the item ("s1", "eng:hal", "structure").</summary>
        public string Key { get; }

        /// <summary>The read-out line ("First stage stretched to 64 t (longest flown: 56 t)").</summary>
        public string Label { get; }

        public double Chance { get; }
        public FlightBeat Beat { get; }

        /// <summary>The part a failure names ("stretched first-stage tank").</summary>
        public string Part { get; }

        /// <summary>The possible causes; one is picked when it fails.</summary>
        public IReadOnlyList<string> Causes { get; }

        public string EngineId { get; }
    }

    /// <summary>
    /// The risks of one flight: first-time items, each drawn on its own in beat order; and the routine parts, of which at most one
    /// fails (drawn on their combined chance, then picked by weight).
    /// </summary>
    public sealed class FlightRiskProfile
    {
        public static readonly FlightRiskProfile None = new FlightRiskProfile(Array.Empty<FlightRisk>(), Array.Empty<FlightRisk>());

        public FlightRiskProfile(IReadOnlyList<FlightRisk> firstTime, IReadOnlyList<FlightRisk> routine)
        {
            FirstTime = firstTime ?? Array.Empty<FlightRisk>();
            Routine = routine ?? Array.Empty<FlightRisk>();
        }

        public IReadOnlyList<FlightRisk> FirstTime { get; }
        public IReadOnlyList<FlightRisk> Routine { get; }
    }

    /// <summary>
    /// A committed flight: the sheet, where, how much, its risks, the 32-bit seed of its own random stream, and the nominal performance
    /// the company planned it on (its proof record's curve at this payload, or the instant estimate where there is no proof).
    /// </summary>
    public sealed class FlightRequest
    {
        public FlightRequest(FlightSheet sheet, string destinationId, double payloadKg, FlightRiskProfile risks, uint seed, FlightEstimate nominal)
        {
            Nominal = nominal ?? throw new ArgumentNullException(nameof(nominal));
            Sheet = sheet;
            DestinationId = destinationId;
            PayloadKg = payloadKg;
            Risks = risks ?? FlightRiskProfile.None;
            Seed = seed;
        }

        public FlightSheet Sheet { get; }
        public string DestinationId { get; }
        public double PayloadKg { get; }
        public FlightRiskProfile Risks { get; }
        public uint Seed { get; }

        /// <summary>What the flight is expected to do with nothing varying: the numbers it was given its go on.</summary>
        public FlightEstimate Nominal { get; }
    }

    public enum FlightFailureKind
    {
        None = 0,

        /// <summary>A first-time item failed.</summary>
        FirstTimeItem = 1,

        /// <summary>A routine part failed.</summary>
        Routine = 2,

        /// <summary>Nothing broke, but the variation left it short of orbit.</summary>
        Shortfall = 3,
    }

    /// <summary>Why a flight was lost: the beat, the part, the cause, the engine to blame (empty if none), the risk's key. <see cref="None"/> on success.</summary>
    public sealed class FlightFailure
    {
        public static readonly FlightFailure None = new FlightFailure(FlightFailureKind.None, FlightBeat.Orbit, string.Empty, string.Empty, string.Empty, string.Empty);

        public FlightFailure(FlightFailureKind kind, FlightBeat beat, string part, string cause, string engineId, string riskKey)
        {
            Kind = kind;
            Beat = beat;
            Part = part ?? string.Empty;
            Cause = cause ?? string.Empty;
            EngineId = engineId ?? string.Empty;
            RiskKey = riskKey ?? string.Empty;
        }

        public FlightFailureKind Kind { get; }
        public FlightBeat Beat { get; }
        public string Part { get; }
        public string Cause { get; }
        public string EngineId { get; }
        public string RiskKey { get; }
    }

    /// <summary>
    /// How a committed flight went: success or the failure, the nominal estimate it was flown on, the actual speed to spare and
    /// reserve, and the reserve forecast as the flight learned its own variation (after lift-off, after staging) for the webcast.
    /// </summary>
    public sealed class FlightResolution
    {
        public FlightResolution(FlightFailure failure, FlightEstimate nominal, double actualSpeedToSpareMs, double actualReserveFraction,
            double reserveForecastAfterLiftoff, double reserveForecastAfterStaging)
        {
            Failure = failure ?? FlightFailure.None;
            Nominal = nominal;
            ActualSpeedToSpareMs = actualSpeedToSpareMs;
            ActualReserveFraction = actualReserveFraction;
            ReserveForecastAfterLiftoff = reserveForecastAfterLiftoff;
            ReserveForecastAfterStaging = reserveForecastAfterStaging;
        }

        public bool Succeeded => Failure.Kind == FlightFailureKind.None;
        public FlightFailure Failure { get; }
        public FlightEstimate Nominal { get; }
        public double ActualSpeedToSpareMs { get; }
        public double ActualReserveFraction { get; }
        public double ReserveForecastAfterLiftoff { get; }
        public double ReserveForecastAfterStaging { get; }

        /// <summary>The furthest beat the flight reached: <see cref="FlightBeat.Orbit"/> on success, else the beat it failed at.</summary>
        public FlightBeat BeatReached => Succeeded ? FlightBeat.Orbit : Failure.Beat;
    }

    /// <summary>
    /// Flies a committed flight once from its seed. Deterministic: the same request gives the same resolution. <c>ProvenFlightResolver</c>
    /// resolves it from the proven nominal and the flight's own variation; <c>PaperFlightResolver</c> is the paper game's stand-in.
    /// </summary>
    public interface IFlightResolver
    {
        FlightResolution Resolve(FlightRequest request);
    }
}
