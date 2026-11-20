namespace Spatium.Services.Flow
{
    /// <summary>The ticking role. Only <see cref="IStateMachineManager"/> holds a machine by this.</summary>
    public interface ITickableStateMachine
    {
        void Tick(float deltaTime);
    }
}
