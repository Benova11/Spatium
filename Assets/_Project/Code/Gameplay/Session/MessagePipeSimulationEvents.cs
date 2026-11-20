using MessagePipe;
using Spatium.Core.Simulation;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Forwards the simulation's domain events to MessagePipe channels (rules §5): the simulation knows only
    /// <see cref="ISimulationEventSink"/>. One publisher per event type — this class is the forwarding table,
    /// which is why it takes one dependency per event.
    /// </summary>
    public sealed class MessagePipeSimulationEvents : ISimulationEventSink
    {
        readonly IPublisher<VehicleCreated> _vehicleCreated;
        readonly IPublisher<VehicleDestroyed> _vehicleDestroyed;
        readonly IPublisher<StageSeparated> _stageSeparated;
        readonly IPublisher<EngineStateChanged> _engineStateChanged;
        readonly IPublisher<SituationChanged> _situationChanged;
        readonly IPublisher<WarpRateChanged> _warpRateChanged;
        readonly IPublisher<ReferenceBodyChanged> _referenceBodyChanged;
        readonly IPublisher<PartBroken> _partBroken;
        readonly IPublisher<TouchedDown> _touchedDown;

        public MessagePipeSimulationEvents(
            IPublisher<VehicleCreated> vehicleCreated,
            IPublisher<VehicleDestroyed> vehicleDestroyed,
            IPublisher<StageSeparated> stageSeparated,
            IPublisher<EngineStateChanged> engineStateChanged,
            IPublisher<SituationChanged> situationChanged,
            IPublisher<WarpRateChanged> warpRateChanged,
            IPublisher<ReferenceBodyChanged> referenceBodyChanged,
            IPublisher<PartBroken> partBroken,
            IPublisher<TouchedDown> touchedDown)
        {
            _vehicleCreated = vehicleCreated;
            _vehicleDestroyed = vehicleDestroyed;
            _stageSeparated = stageSeparated;
            _engineStateChanged = engineStateChanged;
            _situationChanged = situationChanged;
            _warpRateChanged = warpRateChanged;
            _referenceBodyChanged = referenceBodyChanged;
            _partBroken = partBroken;
            _touchedDown = touchedDown;
        }

        public void Publish(in VehicleCreated e) => _vehicleCreated.Publish(e);
        public void Publish(in VehicleDestroyed e) => _vehicleDestroyed.Publish(e);
        public void Publish(in StageSeparated e) => _stageSeparated.Publish(e);
        public void Publish(in EngineStateChanged e) => _engineStateChanged.Publish(e);
        public void Publish(in SituationChanged e) => _situationChanged.Publish(e);
        public void Publish(in WarpRateChanged e) => _warpRateChanged.Publish(e);
        public void Publish(in ReferenceBodyChanged e) => _referenceBodyChanged.Publish(e);
        public void Publish(in PartBroken e) => _partBroken.Publish(e);
        public void Publish(in TouchedDown e) => _touchedDown.Publish(e);
    }
}
