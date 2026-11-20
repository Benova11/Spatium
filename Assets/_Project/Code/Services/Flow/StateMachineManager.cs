using System;
using System.Collections.Generic;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Services.Flow
{
    /// <inheritdoc cref="IStateMachineManager"/>
    /// <remarks>
    /// Adds and removes requested during a tick (a state starting a sub-machine, say) are deferred to
    /// the end of the tick, so the loop never skips or double-ticks a machine.
    /// </remarks>
    public sealed class StateMachineManager : IStateMachineManager, ITickable
    {
        readonly List<ITickableStateMachine> _machines = new();
        readonly List<ITickableStateMachine> _pendingAdd = new();
        readonly List<ITickableStateMachine> _pendingRemove = new();
        readonly ITimeProvider _time;
        bool _ticking;

        public StateMachineManager(ITimeProvider time)
        {
            _time = time ?? throw new ArgumentNullException(nameof(time));
        }

        public void Add(ITickableStateMachine machine)
        {
            if (machine is null)
            {
                throw new ArgumentNullException(nameof(machine));
            }

            if (_ticking)
            {
                _pendingRemove.Remove(machine);
                _pendingAdd.Add(machine);
                return;
            }

            if (!_machines.Contains(machine))
            {
                _machines.Add(machine);
            }
        }

        public void Remove(ITickableStateMachine machine)
        {
            if (_ticking)
            {
                _pendingAdd.Remove(machine);
                _pendingRemove.Add(machine);
                return;
            }

            _machines.Remove(machine);
        }

        public void Tick()
        {
            var deltaTime = _time.DeltaTime;
            _ticking = true;
            try
            {
                for (var i = 0; i < _machines.Count; i++)
                {
                    _machines[i].Tick(deltaTime);
                }
            }
            finally
            {
                _ticking = false;
                ApplyPending();
            }
        }

        void ApplyPending()
        {
            for (var i = 0; i < _pendingRemove.Count; i++)
            {
                _machines.Remove(_pendingRemove[i]);
            }

            for (var i = 0; i < _pendingAdd.Count; i++)
            {
                if (!_machines.Contains(_pendingAdd[i]))
                {
                    _machines.Add(_pendingAdd[i]);
                }
            }

            _pendingRemove.Clear();
            _pendingAdd.Clear();
        }
    }
}
