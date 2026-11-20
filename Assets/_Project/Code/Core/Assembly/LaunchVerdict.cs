namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Whether a design may launch, and if not why (<see cref="Refusal"/>), with the checklist it was judged by (null when
    /// the hall was empty or the check never ran). Converts to <c>bool</c> (true = launched / may launch), so a caller written
    /// for a <c>bool</c> result still reads it.
    /// </summary>
    public readonly struct LaunchVerdict
    {
        public LaunchVerdict(LaunchRefusal refusal, DesignChecklist checklist)
        {
            Refusal = refusal;
            Checklist = checklist;
        }

        public LaunchRefusal Refusal { get; }
        /// <summary>The checklist the design was judged by (blockers first); null when not evaluated.</summary>
        public DesignChecklist Checklist { get; }
        public bool IsAllowed => Refusal == LaunchRefusal.None;

        /// <summary>This verdict with another refusal (the session's own reasons: already leaving, flow busy).</summary>
        public LaunchVerdict With(LaunchRefusal refusal) => new LaunchVerdict(refusal, Checklist);

        public static implicit operator bool(LaunchVerdict verdict) => verdict.IsAllowed;
    }
}
