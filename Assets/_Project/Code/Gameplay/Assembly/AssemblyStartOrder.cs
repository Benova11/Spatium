using System;
using System.Collections.Generic;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>The hall's startup steps in order (rules §3), written out in the hall's scope. A named type, so it never collides with collection resolution.</summary>
    public sealed class AssemblyStartOrder
    {
        readonly IAsyncCommand[] _steps;

        public AssemblyStartOrder(params IAsyncCommand[] steps)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        /// <summary>The steps, first to last.</summary>
        public IReadOnlyList<IAsyncCommand> Steps => _steps;
    }
}
