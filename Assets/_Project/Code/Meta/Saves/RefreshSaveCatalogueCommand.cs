using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A scene's startup step (S6 T6b): lists the saves on disk before the scene shows, so <c>F9</c>, the reverts and CONTINUE see the saves
    /// earlier sessions wrote (the launch autosave of a flight resumed from the entry screen among them).
    /// </summary>
    public sealed class RefreshSaveCatalogueCommand : IAsyncCommand
    {
        readonly ISaveCatalogue _catalogue;

        public RefreshSaveCatalogueCommand(ISaveCatalogue catalogue)
        {
            _catalogue = catalogue;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default) => _catalogue.RefreshAsync(cancellationToken);
    }
}
