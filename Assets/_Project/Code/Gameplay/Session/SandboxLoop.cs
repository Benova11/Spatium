using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The sandbox session's one per-frame driver: advances the simulation by the frame's time (the coordinator
    /// turns it into fixed steps, rules §11.2), then runs the presenters in their written-out order.
    /// Idle until the session's startup commands have finished.
    /// </summary>
    public sealed class SandboxLoop : ITickable
    {
        readonly ISimulationCoordinator _coordinator;
        readonly ITimeProvider _time;
        readonly ISessionGate _gate;
        readonly IReadOnlyList<IFramePresenter> _presenters;

        public SandboxLoop(ISimulationCoordinator coordinator, ITimeProvider time, ISessionGate gate, IReadOnlyList<IFramePresenter> presenters)
        {
            _coordinator = coordinator;
            _time = time;
            _gate = gate;
            _presenters = presenters;
        }

        public void Tick()
        {
            if (!_gate.IsOpen)
            {
                return;
            }

            float frameSeconds = _time.DeltaTime;
            _coordinator.Advance(frameSeconds);
            for (int i = 0; i < _presenters.Count; i++)
            {
                _presenters[i].Present(frameSeconds);
            }
        }
    }
}
