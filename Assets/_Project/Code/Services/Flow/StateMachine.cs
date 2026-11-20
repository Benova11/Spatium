using System;
using System.Collections.Generic;

namespace Spatium.Services.Flow
{
    /// <summary>
    /// A flat state machine over one kind of state. Reusable for every machine (game flow, UI, …):
    /// each derives its own named type and contract from this.
    /// </summary>
    public class StateMachine<TState> : IStateMachine<TState>, IStateRegistry<TState>, ITickableStateMachine
        where TState : class, IState
    {
        readonly Dictionary<Type, TState> _states = new();

        public TState Current { get; private set; }

        public void Register(TState state)
        {
            if (state is null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var type = state.GetType();
            if (!_states.TryAdd(type, state))
            {
                throw new InvalidOperationException($"A state of type {type.Name} is already registered on this machine.");
            }
        }

        public void ChangeTo<T>() where T : TState
        {
            if (!_states.TryGetValue(typeof(T), out var next))
            {
                throw new InvalidOperationException(
                    $"No state of type {typeof(T).Name} is registered on this machine. Register it before transitioning to it.");
            }

            if (ReferenceEquals(next, Current))
            {
                return;
            }

            Current?.OnExit();
            Current = next;
            Current.OnEnter();
        }

        public void Tick(float deltaTime) => Current?.Tick(deltaTime);
    }
}
