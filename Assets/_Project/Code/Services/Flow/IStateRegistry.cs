namespace Spatium.Services.Flow
{
    /// <summary>Enrols states on a machine. Typed, so a machine only ever holds its own kind of state.</summary>
    public interface IStateRegistry<in TState> where TState : class, IState
    {
        void Register(TState state);
    }
}
