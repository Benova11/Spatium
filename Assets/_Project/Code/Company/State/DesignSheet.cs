using System;

namespace Spatium.Company.State
{
    /// <summary>One stage on a design sheet: engine type and count, and tank length in steps (the flight side says what a step holds).</summary>
    [Serializable]
    public sealed class StageDesign
    {
        public string EngineId = string.Empty;
        public int EngineCount;
        public int TankSteps;

        public StageDesign()
        {
        }

        public StageDesign(string engineId, int engineCount, int tankSteps)
        {
            EngineId = engineId;
            EngineCount = engineCount;
            TankSteps = tankSteps;
        }

        public StageDesign Copy() => new StageDesign(EngineId, EngineCount, TankSteps);

        public bool SameAs(StageDesign other) => other != null && EngineId == other.EngineId && EngineCount == other.EngineCount && TankSteps == other.TankSteps;
    }

    /// <summary>
    /// A rocket as a sheet (paper game <c>spec</c>): a booster and an upper stage, and a nose cover. Recovery is not in year one
    /// (UX spec decision (d)): every stage is thrown away, so the sheet has no recovery field yet.
    /// </summary>
    [Serializable]
    public sealed class DesignSheet
    {
        public StageDesign Booster = new StageDesign();
        public StageDesign Upper = new StageDesign();
        public string FairingId = string.Empty;

        public DesignSheet()
        {
        }

        public DesignSheet(StageDesign booster, StageDesign upper, string fairingId)
        {
            Booster = booster;
            Upper = upper;
            FairingId = fairingId;
        }

        public DesignSheet Copy() => new DesignSheet(Booster.Copy(), Upper.Copy(), FairingId);

        public bool SameAs(DesignSheet other) => other != null && Booster.SameAs(other.Booster) && Upper.SameAs(other.Upper) && FairingId == other.FairingId;

        /// <summary>True when either stage uses the engine.</summary>
        public bool Uses(string engineId) => Booster.EngineId == engineId || Upper.EngineId == engineId;
    }
}
