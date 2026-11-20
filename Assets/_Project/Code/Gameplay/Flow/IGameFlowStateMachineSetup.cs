using Spatium.Services.Flow;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// The build-time role of the game-flow machine: enrol its states and hand it to the manager.
    /// Held only by <see cref="BuildGameFlowCommand"/>.
    /// </summary>
    public interface IGameFlowStateMachineSetup : IStateRegistry<IGameFlowState>, ITickableStateMachine
    {
    }
}
