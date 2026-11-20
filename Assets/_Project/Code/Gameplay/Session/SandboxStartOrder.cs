using System;
using System.Collections.Generic;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The sandbox session's startup steps in order (rules §3), written out in the sandbox scope. A named type rather than
    /// a raw <c>IReadOnlyList&lt;IAsyncCommand&gt;</c>, so it can never collide with the container's collection resolution.
    /// </summary>
    public sealed class SandboxStartOrder
    {
        readonly IAsyncCommand[] _steps;

        public SandboxStartOrder(params IAsyncCommand[] steps)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        /// <summary>The steps, first to last.</summary>
        public IReadOnlyList<IAsyncCommand> Steps => _steps;
    }
}
