namespace Spatium.Services.Flow
{
    /// <summary>Owns and ticks the app's state machines; nothing else ticks a machine.</summary>
    public interface IStateMachineManager
    {
        void Add(ITickableStateMachine machine);

        void Remove(ITickableStateMachine machine);
    }
}
