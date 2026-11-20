namespace Spatium.Core.Assembly
{
    /// <summary>One evaluated load case: its kind and, for <see cref="LoadCaseKind.StageBurnout"/>, the stage (else −1).</summary>
    public readonly struct LoadCase
    {
        public LoadCase(LoadCaseKind kind, int stageIndex)
        {
            Kind = kind;
            StageIndex = stageIndex;
        }

        public LoadCaseKind Kind { get; }
        public int StageIndex { get; }
    }
}
