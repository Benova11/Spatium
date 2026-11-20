using Spatium.Services.Flow;

namespace Spatium.Gameplay.Flow
{
    /// <summary>The app-level flow machine, as its consumers see it: Boot → Sandbox (→ menus as they appear).</summary>
    public interface IGameFlowStateMachine : IStateMachine<IGameFlowState>
    {
    }
}
