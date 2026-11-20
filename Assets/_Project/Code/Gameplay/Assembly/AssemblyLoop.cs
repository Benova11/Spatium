using Spatium.Gameplay.Session;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's one per-frame driver: runs the presenters in their written-out order (the hall scope's
    /// <see cref="FramePresenterOrder"/>). Idle until the hall's startup commands have finished. No simulation runs here.
    /// </summary>
    public sealed class AssemblyLoop : ITickable
    {
        readonly ITimeProvider _time;
        readonly ISessionGate _gate;
        readonly FramePresenterOrder _presenters;

        public AssemblyLoop(ITimeProvider time, ISessionGate gate, FramePresenterOrder presenters)
        {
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
            for (int i = 0; i < _presenters.Count; i++)
            {
                _presenters[i].Present(frameSeconds);
            }
        }
    }
}
