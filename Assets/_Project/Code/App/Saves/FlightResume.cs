using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.UI.Saves;

namespace Spatium.App.Saves
{
    /// <summary>
    /// Gameplay's <see cref="IFlightResume"/> on Meta's loader (S6 T6b; the composition root's adapter: Gameplay never references Meta): a
    /// session from a save loads it with the player's route (its advisory says <c>Loaded …</c>) and refuses changed content the first time;
    /// what failed stays for the load screen (<see cref="IResumeOutcome"/>), which offers <c>Load anyway</c> where the spec allows.
    /// </summary>
    public sealed class FlightResume : IFlightResume, IResumeOutcome
    {
        readonly IFlightLoader _loader;
        readonly ISaveCatalogue _catalogue;

        public FlightResume(IFlightLoader loader, ISaveCatalogue catalogue)
        {
            _loader = loader;
            _catalogue = catalogue;
        }

        public string LastFailed { get; private set; } = string.Empty;

        public FlightLoadResult Failure { get; private set; }

        public SaveEntry Entry { get; private set; }

        public async UniTask<bool> ResumeAsync(string slotId, CancellationToken cancellationToken)
        {
            FlightLoadResult result = await _loader.LoadAsync(slotId, ContentPolicy.RefuseChanged, cancellationToken);
            if (result.Succeeded)
            {
                return true;
            }

            LastFailed = slotId;
            Failure = result;
            Entry = result.Entry ?? Listed(slotId);
            return false;
        }

        SaveEntry Listed(string slotId)
        {
            foreach (SaveEntry entry in _catalogue.Entries)
            {
                if (string.Equals(entry.SlotId, slotId, StringComparison.Ordinal))
                {
                    return entry;
                }
            }

            return SaveEntry.Damaged(slotId);
        }
    }
}
