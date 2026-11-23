using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Loads a save into the running flight (living-vehicle UX §11.2–§11.4). The file is read, migrated if older, decoded into fresh state
    /// objects and checked (format, content) off the main thread; only a save that passes every check replaces the live state — then, on
    /// the main thread between frames, through the same path a checkpoint restore takes (<c>ISimulationRestore</c>: every restore listener
    /// told, <c>ISimulationCheckpoints.RestoreCount</c> moved so every presenter re-seeds), with the coordinator's carry and the engine-side
    /// sections put back. A load arrives <b>paused</b> (requested warp 0; the effective rate 1× once un-paused). A failure is a typed
    /// result, never an exception, and leaves the flight untouched.
    /// </summary>
    public interface IFlightLoader
    {
        /// <summary>Loads <paramref name="slotId"/>; see <see cref="FlightLoadResult"/> for the outcomes.</summary>
        UniTask<FlightLoadResult> LoadAsync(string slotId, ContentPolicy policy, CancellationToken cancellationToken);

        /// <summary>The last successful load this session (the advisory "Loaded quicksave - T+ 3d 01:49 …"); null before any.</summary>
        FlightLoadResult LastLoaded { get; }

        /// <summary>Successful loads so far this session (presenters poll it to post the advisory once).</summary>
        int LoadCount { get; }

        /// <summary>How <see cref="LastLoaded"/> was asked for: the player's load (<c>F9</c>, the save screens, CONTINUE) or a revert.</summary>
        LoadRoute LastRoute { get; }
    }

    /// <summary>
    /// How a load was asked for (S6 T6b): the advisory after it says <c>Loaded quicksave - T+ 3d 01:49, …</c> for the player's loads and
    /// <c>Restored - entry prep (Earth)</c> for a revert to a checkpoint (return-and-entry UX §12.1, gate S11).
    /// </summary>
    public enum LoadRoute
    {
        /// <summary><c>F9</c>, the save screens or CONTINUE (<see cref="IFlightLoader.LoadAsync"/>).</summary>
        Player = 0,

        /// <summary>A checkpoint revert (<see cref="IFlightLoadNow"/>: the flight menu, <c>F10</c>, the lost panels).</summary>
        Revert = 1,
    }
}
