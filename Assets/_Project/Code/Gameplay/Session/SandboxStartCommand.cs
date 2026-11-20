using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Gameplay.Session
{
    /// <inheritdoc cref="ISandboxStartCommand" />
    public sealed class SandboxStartCommand : ISandboxStartCommand
    {
        readonly SandboxStartOrder _order;

        public SandboxStartCommand(SandboxStartOrder order)
        {
            _order = order;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _order.Steps.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _order.Steps[i].ExecuteAsync(cancellationToken);
            }
        }
    }
}
