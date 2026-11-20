namespace Spatium.Core.Simulation
{
    /// <summary>The step being taken: it starts at <see cref="Time"/> and lasts <see cref="DeltaTime"/> seconds.</summary>
    public readonly struct StepContext
    {
        public StepContext(double time, double deltaTime, long stepIndex)
        {
            Time = time;
            DeltaTime = deltaTime;
            StepIndex = stepIndex;
        }

        /// <summary>Simulation time at the start of the step, s.</summary>
        public double Time { get; }

        /// <summary>Step length, s.</summary>
        public double DeltaTime { get; }

        /// <summary>The universe's step counter at the start of the step (deterministic, saved).</summary>
        public long StepIndex { get; }
    }
}
