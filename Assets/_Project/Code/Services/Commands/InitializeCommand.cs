using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Commands
{
    /// <summary>
    /// Runs the boot sub-commands in the order it was given and stops at the first failure. It is
    /// handed an explicit list rather than resolving every <see cref="IAsyncCommand"/> in the
    /// container: the order is the list in the composition root, literally, and a command registered
    /// elsewhere cannot join the boot by accident.
    /// </summary>
    public sealed class InitializeCommand : IInitializeCommand
    {
        readonly IReadOnlyList<IAsyncCommand> _steps;

        public InitializeCommand(IReadOnlyList<IAsyncCommand> steps)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (var i = 0; i < _steps.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _steps[i].ExecuteAsync(cancellationToken);
            }
        }
    }
}
