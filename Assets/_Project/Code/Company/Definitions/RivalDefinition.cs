using System;
using System.Collections.Generic;

namespace Spatium.Company.Definitions
{
    /// <summary>What the rival's rocket can carry to a destination. A reach that needs its new upper stage opens only after that stage's test flight.</summary>
    public sealed class RivalReach
    {
        public RivalReach(string destinationId, double maxPayloadKg, bool needsNewUpperStage)
        {
            DestinationId = destinationId;
            MaxPayloadKg = maxPayloadKg;
            NeedsNewUpperStage = needsNewUpperStage;
        }

        public string DestinationId { get; }
        public double MaxPayloadKg { get; }
        public bool NeedsNewUpperStage { get; }
    }

    /// <summary>One of the rival's own scripted flights. A test flight of the new upper stage opens (or delays) its high reach.</summary>
    public sealed class RivalOwnFlight
    {
        public RivalOwnFlight(int month, string label, string destinationId, double failureChance, bool testsNewUpperStage)
        {
            Month = month;
            Label = label;
            DestinationId = destinationId;
            FailureChance = failureChance;
            TestsNewUpperStage = testsNewUpperStage;
        }

        public int Month { get; }
        public string Label { get; }
        public string DestinationId { get; }

        /// <summary>Chance it fails; for the routine flights this is the rival's usual rate.</summary>
        public double FailureChance { get; }

        public bool TestsNewUpperStage { get; }
    }

    /// <summary>The rival's lines on the news wire.</summary>
    public sealed class RivalQuotes
    {
        public RivalQuotes(string opening, IReadOnlyList<string> onSigning, string onFailure, string onUndercut)
        {
            Opening = opening;
            OnSigning = onSigning ?? Array.Empty<string>();
            OnFailure = onFailure;
            OnUndercut = onUndercut;
        }

        public string Opening { get; }
        public IReadOnlyList<string> OnSigning { get; }
        public string OnFailure { get; }
        public string OnUndercut { get; }
    }

    /// <summary>
    /// The scripted rival (paper game <c>RIVAL</c>): what it can carry, when its new upper stage is due, its own flights, how often
    /// it fails, its prices and its voice. Its flights succeed or fail from the game seed.
    /// </summary>
    public sealed class RivalDefinition
    {
        public RivalDefinition(IReadOnlyList<RivalReach> reach, int newUpperStageMonth, int upperStageRetryMonths, double failureChance,
            double prizeAttemptFailureChance, IReadOnlyList<RivalOwnFlight> ownFlights, RivalQuotes quotes, double priceMPerKg)
        {
            Reach = reach ?? Array.Empty<RivalReach>();
            NewUpperStageMonth = newUpperStageMonth;
            UpperStageRetryMonths = upperStageRetryMonths;
            FailureChance = failureChance;
            PrizeAttemptFailureChance = prizeAttemptFailureChance;
            OwnFlights = ownFlights ?? Array.Empty<RivalOwnFlight>();
            Quotes = quotes;
            PriceMPerKg = priceMPerKg;
        }

        public IReadOnlyList<RivalReach> Reach { get; }

        /// <summary>The month from which its high reach is planned (before its test flight resolves it).</summary>
        public int NewUpperStageMonth { get; }

        /// <summary>How long a failed upper-stage test delays its high reach, months.</summary>
        public int UpperStageRetryMonths { get; }

        /// <summary>Chance any routine rival flight (its own or a customer's) fails.</summary>
        public double FailureChance { get; }

        public double PrizeAttemptFailureChance { get; }
        public IReadOnlyList<RivalOwnFlight> OwnFlights { get; }
        public RivalQuotes Quotes { get; }

        /// <summary>Its advertised price to low orbit, M per kg (before any price cut).</summary>
        public double PriceMPerKg { get; }
    }
}
