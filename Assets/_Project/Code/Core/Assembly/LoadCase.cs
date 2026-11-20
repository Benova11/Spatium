namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One evaluated load case: its kind, for <see cref="LoadCaseKind.StageBurnout"/> the stage (else −1), the sensed
    /// acceleration it was evaluated at (thrust / mass, m/s²; 0 on the pad) and whether that is the ascent program's limit
    /// rather than full thrust.
    /// </summary>
    public readonly struct LoadCase
    {
        public LoadCase(LoadCaseKind kind, int stageIndex, double acceleration, bool isAccelerationLimited)
        {
            Kind = kind;
            StageIndex = stageIndex;
            Acceleration = acceleration;
            IsAccelerationLimited = isAccelerationLimited;
        }

        public LoadCaseKind Kind { get; }
        public int StageIndex { get; }
        /// <summary>The case's sensed acceleration, thrust / mass, m/s².</summary>
        public double Acceleration { get; }
        /// <summary>True when the engines were throttled to <see cref="ReferenceLoadCases.AscentAccelerationLimit"/> (a burnout above it at full thrust).</summary>
        public bool IsAccelerationLimited { get; }
    }
}
