using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Saves
{
    /// <summary>No saves (scenes without a flight; tests of screens that list none).</summary>
    public sealed class NullSaveCatalogue : ISaveCatalogue
    {
        public IReadOnlyList<SaveEntry> Entries => Array.Empty<SaveEntry>();

        public int Revision => 0;

        public UniTask RefreshAsync(CancellationToken cancellationToken) => UniTask.CompletedTask;

        public UniTask<bool> DeleteAsync(string slotId, CancellationToken cancellationToken) => UniTask.FromResult(false);

        public bool TryGetNewest(string flightId, out SaveEntry entry)
        {
            entry = null;
            return false;
        }

        public bool TryGetNewestLoadable(string flightId, out SaveEntry entry)
        {
            entry = null;
            return false;
        }

        public bool TryGetNamed(string name, out SaveEntry entry)
        {
            entry = null;
            return false;
        }
    }

    /// <summary>Saves nothing: every save is refused as <see cref="SaveRefusal.NoFlight"/>.</summary>
    public sealed class NullFlightSaver : IFlightSaver
    {
        public SaveRefusal CanSave => SaveRefusal.NoFlight;

        public UniTask<FlightSaveResult> QuicksaveAsync(CancellationToken cancellationToken) => Refused();

        public UniTask<FlightSaveResult> SaveNamedAsync(string name, CancellationToken cancellationToken) => Refused();

        public UniTask<FlightSaveResult> AutosaveAsync(AutosaveMoment moment, CancellationToken cancellationToken) => Refused();

        static UniTask<FlightSaveResult> Refused() => UniTask.FromResult(FlightSaveResult.Refused(SaveRefusal.NoFlight));
    }

    /// <summary>Loads nothing: every load is <see cref="LoadFailure.NotFound"/>.</summary>
    public sealed class NullFlightLoader : IFlightLoader
    {
        public UniTask<FlightLoadResult> LoadAsync(string slotId, ContentPolicy policy, CancellationToken cancellationToken) =>
            UniTask.FromResult(FlightLoadResult.Failed(LoadFailure.NotFound));

        public FlightLoadResult LastLoaded => null;

        public int LoadCount => 0;

        public LoadRoute LastRoute => LoadRoute.Player;
    }
}
