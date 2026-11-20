namespace Spatium.Core.Assembly
{
    /// <summary>The part of a leg one stage flies: its index and the Δv it gives that leg, m/s.</summary>
    public readonly struct StageShare
    {
        public StageShare(int stageIndex, double deltaV)
        {
            StageIndex = stageIndex;
            DeltaV = deltaV;
        }

        public int StageIndex { get; }
        public double DeltaV { get; }
    }
}
