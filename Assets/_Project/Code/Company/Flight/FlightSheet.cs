using System;
using System.Collections.Generic;

namespace Spatium.Company.Flight
{
    /// <summary>One stage as the flight side sees it: which engine, how many, how long the tanks are (in the sheet's steps).</summary>
    public sealed class StageSheet
    {
        public StageSheet(string engineId, int engineCount, int tankSteps)
        {
            EngineId = engineId ?? string.Empty;
            EngineCount = engineCount;
            TankSteps = tankSteps;
        }

        public string EngineId { get; }
        public int EngineCount { get; }
        public int TankSteps { get; }
    }

    /// <summary>
    /// A rocket design as a plain sheet record, the only shape a design crosses the flight contract in: stages bottom-up (booster
    /// first), and the nose cover. No company state, no simulation types. The payload mass travels beside it.
    /// </summary>
    public sealed class FlightSheet
    {
        public FlightSheet(IReadOnlyList<StageSheet> stages, string fairingId)
        {
            Stages = stages ?? Array.Empty<StageSheet>();
            FairingId = fairingId ?? string.Empty;
        }

        public IReadOnlyList<StageSheet> Stages { get; }
        public string FairingId { get; }
    }

    /// <summary>The points of a flight to orbit, in order. A failure names the one it happened at.</summary>
    public enum FlightBeat
    {
        Liftoff = 0,
        MaxQ = 1,
        Staging = 2,
        UpperBurn = 3,
        Orbit = 4,
    }
}
