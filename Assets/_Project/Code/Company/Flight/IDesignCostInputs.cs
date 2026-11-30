using System;
using System.Collections.Generic;

namespace Spatium.Company.Flight
{
    /// <summary>How many engines of one type a rocket carries.</summary>
    public sealed class EngineTally
    {
        public EngineTally(string engineId, int count)
        {
            EngineId = engineId;
            Count = count;
        }

        public string EngineId { get; }
        public int Count { get; }
    }

    /// <summary>One stage's tanks: propellant held, tank length, and how wide they are (0 when the flight side does not say).</summary>
    public sealed class StageTanks
    {
        public StageTanks(double propellantKg, double lengthM, double diameterM)
        {
            PropellantKg = propellantKg;
            LengthM = lengthM;
            DiameterM = diameterM;
        }

        public double PropellantKg { get; }
        public double LengthM { get; }

        /// <summary>The stage's diameter, m (what a drawing to scale needs); 0 when not known.</summary>
        public double DiameterM { get; }
    }

    /// <summary>
    /// The physical bill of a sheet, which the company prices: the engines by type (in first-use order, booster first), each stage's
    /// tanks, the nose cover. Prices (unit costs, the learning curve, tank cost per kg) are the company's.
    /// </summary>
    public sealed class DesignBill
    {
        public DesignBill(IReadOnlyList<EngineTally> engines, IReadOnlyList<StageTanks> stages, string fairingId)
        {
            Engines = engines ?? Array.Empty<EngineTally>();
            Stages = stages ?? Array.Empty<StageTanks>();
            FairingId = fairingId ?? string.Empty;
        }

        public IReadOnlyList<EngineTally> Engines { get; }
        public IReadOnlyList<StageTanks> Stages { get; }
        public string FairingId { get; }
    }

    /// <summary>What a sheet is made of, from the flight side's part data (what a tank step holds and how long it is).</summary>
    public interface IDesignCostInputs
    {
        DesignBill Bill(FlightSheet sheet);
    }
}
