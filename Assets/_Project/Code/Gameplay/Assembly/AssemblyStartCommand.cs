using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblyStartCommand" />
    public sealed class AssemblyStartCommand : IAssemblyStartCommand
    {
        readonly AssemblyStartOrder _order;

        public AssemblyStartCommand(AssemblyStartOrder order)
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
