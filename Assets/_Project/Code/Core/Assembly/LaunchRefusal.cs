namespace Spatium.Core.Assembly
{
    /// <summary>Why Launch did not go (stable values; the UI owns the words).</summary>
    public enum LaunchRefusal
    {
        None = 0,
        /// <summary>The hall has no vehicle (no root part).</summary>
        EmptyHall = 1,
        /// <summary>The checklist has blockers (<see cref="LaunchVerdict.Checklist"/> lists them).</summary>
        Blockers = 2,
        /// <summary>The hall is already being left (a launch or exit is loading).</summary>
        AlreadyLeaving = 3,
        /// <summary>The app was in the middle of another move and refused this one.</summary>
        FlowBusy = 4,
    }
}
