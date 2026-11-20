using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;
using Spatium.Services.Flow;

namespace Spatium.Gameplay.Flow
{
    /// <summary>Boot step: register the flow states, hand the machine to the manager, enter Boot.</summary>
    public sealed class BuildGameFlowCommand : IAsyncCommand
    {
        readonly IGameFlowStateMachineSetup _setup;
        readonly IGameFlowStateMachine _machine;
        readonly IReadOnlyList<IGameFlowState> _states;
        readonly IStateMachineManager _manager;

        public BuildGameFlowCommand(
            IGameFlowStateMachineSetup setup,
            IGameFlowStateMachine machine,
            IReadOnlyList<IGameFlowState> states,
            IStateMachineManager manager)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _states = states ?? throw new ArgumentNullException(nameof(states));
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (var i = 0; i < _states.Count; i++)
            {
                _setup.Register(_states[i]);
            }

            _manager.Add(_setup);
            _machine.ChangeTo<BootFlowState>();
            return UniTask.CompletedTask;
        }
    }
}
