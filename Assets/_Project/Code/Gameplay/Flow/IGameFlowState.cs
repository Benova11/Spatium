using Spatium.Services.Flow;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// Marker for the game-flow machine's states, so "every IState in the container" can never
    /// enrol a UI screen into the game flow (rules Sec.4).
    /// </summary>
    public interface IGameFlowState : IState
    {
    }
}
