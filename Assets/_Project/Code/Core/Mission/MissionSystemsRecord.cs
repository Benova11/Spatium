using System.Collections.Generic;

namespace Spatium.Core.Mission
{
    /// <summary>
    /// The mission's systems figures (saved; UX living-vehicle §10, §15 <c>mission.systems</c>): the lowest state of charge flown and when (0..1, s),
    /// the state of charge at splashdown (NaN before), the cabin CO₂ peak (Pa), the link coverage (0..1), and — kept up to date while the mission
    /// flies, so they read what was left at its end — the life-support pools (kg: O₂, water, food, LiOH) and the RCS hosts (part instance id, kg used,
    /// kg loaded).
    /// </summary>
    public sealed class MissionSystemsRecord
    {
        public double MinimumStateOfCharge { get; set; } = double.NaN;
        public double MinimumStateOfChargeAt { get; set; } = double.NaN;
        public double SplashStateOfCharge { get; set; } = double.NaN;
        public double PeakCarbonDioxide { get; set; }
        public double Coverage { get; set; } = double.NaN;
        public double Oxygen { get; set; } = double.NaN;
        public double Water { get; set; } = double.NaN;
        public double Food { get; set; } = double.NaN;
        public double LithiumHydroxide { get; set; } = double.NaN;
        public List<MissionRcsUse> Rcs { get; set; } = new List<MissionRcsUse>();
    }

    /// <summary>One RCS host's use over the mission (kept while the host rides with the recorded vehicle).</summary>
    public sealed class MissionRcsUse
    {
        public int PartInstanceId { get; set; }
        public double Used { get; set; }
        public double Loaded { get; set; }
    }
}
