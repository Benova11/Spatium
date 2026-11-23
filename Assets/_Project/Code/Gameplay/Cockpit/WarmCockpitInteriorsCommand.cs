using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// Session start, after the interiors are loaded: makes each interior's one instance now (hidden), so the first <c>V</c> into the
    /// cockpit does not hitch on instantiating it (rules §7: warmed by the start order).
    /// </summary>
    public sealed class WarmCockpitInteriorsCommand : IAsyncCommand
    {
        readonly CockpitSettings _settings;
        readonly ICockpitInteriorLibrary _library;
        readonly ICockpitInteriorFactory _factory;

        public WarmCockpitInteriorsCommand(CockpitSettings settings, ICockpitInteriorLibrary library, ICockpitInteriorFactory factory)
        {
            _settings = settings;
            _library = library;
            _factory = factory;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CockpitInteriorEntry> entries = _settings.Interiors;
            for (int i = 0; i < entries.Count; i++)
            {
                if (_library.TryGet(entries[i].partId, out CockpitInteriorView prefab))
                {
                    _factory.Get(entries[i].partId, prefab);
                }
            }

            return UniTask.CompletedTask;
        }
    }
}
