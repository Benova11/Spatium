using System;
using System.Collections.Generic;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The paper game's rounding (<c>Math.round</c>: half up, toward +∞), used where it rounds money.</summary>
    public static class CompanyMath
    {
        public static double Round2(double x) => Math.Floor(x * 100 + 0.5) / 100;

        public static double Round0(double x) => Math.Floor(x + 0.5);
    }

    /// <summary>Lookups by id in the state (lists, not dictionaries, so the order is the state's own).</summary>
    public static class StateLookup
    {
        public static JobState Job(this CompanyState s, string id) => Find(s.Jobs, j => j.JobId == id, "job", id);
        public static DesignState Design(this CompanyState s, string id) => Find(s.Designs, d => d.Id == id, "design", id);
        public static EngineLineState EngineLine(this CompanyState s, string id) => Find(s.Engines, e => e.EngineId == id, "engine line", id);

        /// <summary>The proof record with this fingerprint for the destination, or null when nobody asked for one.</summary>
        public static DesignProof Proof(this CompanyState s, string fingerprint, string destinationId) =>
            s.Proofs.Find(p => p.DestinationId == destinationId && p.Fingerprint == fingerprint);

        public static bool HasDesign(this CompanyState s, string id) => s.Designs.Exists(d => d.Id == id);
        public static bool HasJob(this CompanyState s, string id) => s.Jobs.Exists(j => j.JobId == id);

        public static FlightRecord FlightOrNull(this CompanyState s, int number) => s.Flights.Find(f => f.Number == number);

        public static ManifestEntry ManifestEntryOrNull(this CompanyState s, string id) => s.Manifest.Find(e => e.Id == id);

        /// <summary>Market cargo delivered to a destination so far, kg (read-only).</summary>
        public static double MarketDeliveredKg(this CompanyState s, string destinationId)
        {
            var m = s.Market.Find(x => x.DestinationId == destinationId);
            return m == null ? 0 : m.DeliveredKg;
        }

        /// <summary>The market record of a destination, created on first delivery (rules only).</summary>
        public static MarketDelivery MarketRecord(this CompanyState s, string destinationId)
        {
            var m = s.Market.Find(x => x.DestinationId == destinationId);
            if (m != null)
                return m;
            m = new MarketDelivery { DestinationId = destinationId };
            s.Market.Add(m);
            return m;
        }

        public static FirstRecord FirstAt(this CompanyState s, string destinationId) => s.Firsts.Find(f => f.DestinationId == destinationId);

        public static bool IsOver(this CompanyState s) => s.Outcome != CompanyOutcome.Running;

        static T Find<T>(List<T> list, Predicate<T> match, string what, string id)
        {
            var found = list.Find(match);
            if (found == null)
                throw new ArgumentException($"No {what} '{id}' in the company state.");
            return found;
        }
    }

    /// <summary>A rule's answer to a request: done, or refused with plain-language reasons (never an exception for a player's mistake).</summary>
    public sealed class RuleResult
    {
        public static readonly RuleResult Done = new RuleResult(Array.Empty<string>());

        RuleResult(IReadOnlyList<string> reasons)
        {
            Reasons = reasons;
        }

        public bool Accepted => Reasons.Count == 0;
        public IReadOnlyList<string> Reasons { get; }

        public static RuleResult Refused(params string[] reasons) => new RuleResult(reasons);
        public static RuleResult Refused(IReadOnlyList<string> reasons) => reasons.Count == 0 ? Done : new RuleResult(reasons);
    }
}
