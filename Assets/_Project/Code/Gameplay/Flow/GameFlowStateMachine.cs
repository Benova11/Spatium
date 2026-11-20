using Spatium.Services.Flow;

namespace Spatium.Gameplay.Flow
{
    /// <summary>The game-flow machine: a <see cref="StateMachine{TState}"/> that only holds flow states.</summary>
    public sealed class GameFlowStateMachine : StateMachine<IGameFlowState>, IGameFlowStateMachine, IGameFlowStateMachineSetup
    {
    }
}
