namespace Spatium.Services.Flow
{
    /// <summary>
    /// What a consumer of a machine may do: read the current state and transition. Registering
    /// states and ticking are separate roles (ISP), so a consumer can neither enrol a state nor tick.
    /// Each machine exposes its own contract deriving from this (rules Sec.4).
    /// </summary>
    public interface IStateMachine<TState> where TState : class, IState
    {
        TState Current { get; }

        void ChangeTo<T>() where T : TState;
    }
}
