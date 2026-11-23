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
    }
}
