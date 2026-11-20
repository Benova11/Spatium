namespace Spatium.Services.Flow
{
    /// <summary>A state in a state machine. Orchestration only — no gameplay math (rules Sec.4).</summary>
    public interface IState
    {
        void OnEnter();

        void OnExit();

        void Tick(float deltaTime);
    }
}
