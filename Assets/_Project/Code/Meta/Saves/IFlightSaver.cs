using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Writes the flight in progress to disk (living-vehicle UX §11.2; M6 brief §7). Allowed at any moment of a flight — warp, burn,
    /// entry, under canopy — between frames. The state is snapshotted synchronously by the state copier (the only main-thread cost:
    /// a few milliseconds mid-mission); encoding and the atomic write (temporary file, then replace) run on the thread pool, and the
    /// result comes back on the caller's context. The flight never waits for the disk. Saves to one slot are written in call order.
    /// </summary>
    public interface IFlightSaver
    {
        /// <summary>Why a save would be refused now (<see cref="SaveRefusal.None"/> when it is allowed): the indicator words it.</summary>
        SaveRefusal CanSave { get; }

        /// <summary><c>F5</c>: a quicksave of this flight (the newest and the previous are kept).</summary>
        UniTask<FlightSaveResult> QuicksaveAsync(CancellationToken cancellationToken);

        /// <summary>A named save; an existing save of that name is replaced (the screen asks first: <see cref="ISaveCatalogue.TryGetNamed"/>).</summary>
        UniTask<FlightSaveResult> SaveNamedAsync(string name, CancellationToken cancellationToken);

        /// <summary>
        /// An autosave at an engine-side moment (<see cref="AutosaveMoment.Periodic"/>, <see cref="AutosaveMoment.LeavingFlight"/>); the
        /// checkpoint moments are taken by the simulation itself.
        /// </summary>
        UniTask<FlightSaveResult> AutosaveAsync(AutosaveMoment moment, CancellationToken cancellationToken);
    }
}
