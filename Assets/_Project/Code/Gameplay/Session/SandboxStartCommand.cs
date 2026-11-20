using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <inheritdoc cref="ISandboxStartCommand" />
    public sealed class SandboxStartCommand : ISandboxStartCommand
    {
        readonly IReadOnlyList<IAsyncCommand> _steps;

        public SandboxStartCommand(IReadOnlyList<IAsyncCommand> steps)
        {
            _steps = steps;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _steps[i].ExecuteAsync(cancellationToken);
            }
        }
    }
}
