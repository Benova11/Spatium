using Spatium.Core.Simulation;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The sandbox session's one per-frame driver: advances the simulation by the frame's time (the coordinator
    /// turns it into fixed steps, rules §11.2), publishes the domain events the step raised, then runs the presenters in
    /// their written-out order. Idle until the session's startup commands have finished.
    /// </summary>
    public sealed class SandboxLoop : ITickable
    {
        readonly ISimulationCoordinator _coordinator;
        readonly ISimulationEventQueue _events;
        readonly ITimeProvider _time;
        readonly ISessionGate _gate;
        readonly FramePresenterOrder _presenters;

        public SandboxLoop(ISimulationCoordinator coordinator, ISimulationEventQueue events, ITimeProvider time, ISessionGate gate,
            FramePresenterOrder presenters)
        {
            _coordinator = coordinator;
            _events = events;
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
            // Subscribers run here, between the step and the presenters — never inside a simulation phase.
            _events.Flush();
            for (int i = 0; i < _presenters.Count; i++)
            {
                _presenters[i].Present(frameSeconds);
            }
        }
    }
}
