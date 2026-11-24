using System;
using Spatium.Gameplay.Flow;
using Spatium.UI.Entry;
using VContainer.Unity;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>The entry screen's commands for the smoke flight: the same <see cref="IEntryCommands"/> its buttons call, and the CONTINUE slot it shows.</summary>
    public sealed class EntrySmokeHandle : IStartable, IDisposable
    {
        readonly ISmokeSceneSink _sink;

        public EntrySmokeHandle(IEntryCommands commands, IEntryContinue continueSlot, ISmokeSceneSink sink)
        {
            Commands = commands;
            Continue = continueSlot;
            _sink = sink;
        }

        public IEntryCommands Commands { get; }

        public IEntryContinue Continue { get; }

        public void Start() => _sink.Attach(this);

        public void Dispose() => _sink.Detach(this);
    }
}
