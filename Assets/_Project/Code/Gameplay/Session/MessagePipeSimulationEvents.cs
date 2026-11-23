using System;
using MessagePipe;
using Spatium.Core.Simulation;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Forwards the simulation's domain events to MessagePipe channels (rules §5): the simulation knows only
    /// <see cref="ISimulationEventSink"/>. Events raised during a step are queued in preallocated per-type buffers and
    /// published by <see cref="Flush"/> after the step, in the order they were raised across all types (one ordered list
    /// of type tags), so subscribers never run inside a simulation phase. One publisher per event type — this class is
    /// the forwarding table, which is why it takes one dependency per event.
    /// </summary>
    public sealed class MessagePipeSimulationEvents : ISimulationEventSink, ISimulationEventQueue
    {
        const int InitialCapacity = 16;

        // Type tags of the order list; each indexes its own buffer.
        const byte Created = 0, Destroyed = 1, Separated = 2, Engine = 3, Situation = 4, Warp = 5, Reference = 6, Broken = 7, Touched = 8, Assessed = 9, Systems = 10;
        const int Kinds = 11;

        readonly IPublisher<VehicleCreated> _vehicleCreated;
        readonly IPublisher<VehicleDestroyed> _vehicleDestroyed;
        readonly IPublisher<StageSeparated> _stageSeparated;
        readonly IPublisher<EngineStateChanged> _engineStateChanged;
        readonly IPublisher<SituationChanged> _situationChanged;
        readonly IPublisher<WarpRateChanged> _warpRateChanged;
        readonly IPublisher<ReferenceBodyChanged> _referenceBodyChanged;
        readonly IPublisher<PartBroken> _partBroken;
        readonly IPublisher<TouchedDown> _touchedDown;
        readonly IPublisher<TouchdownAssessed> _touchdownAssessed;
        readonly IPublisher<Spatium.Core.VehicleSystems.VehicleSystemEvent> _vehicleSystems;

        readonly SimulationEventBuffer<VehicleCreated> _created = new SimulationEventBuffer<VehicleCreated>(InitialCapacity);
        readonly SimulationEventBuffer<VehicleDestroyed> _destroyed = new SimulationEventBuffer<VehicleDestroyed>(InitialCapacity);
        readonly SimulationEventBuffer<StageSeparated> _separated = new SimulationEventBuffer<StageSeparated>(InitialCapacity);
        readonly SimulationEventBuffer<EngineStateChanged> _engines = new SimulationEventBuffer<EngineStateChanged>(InitialCapacity);
        readonly SimulationEventBuffer<SituationChanged> _situations = new SimulationEventBuffer<SituationChanged>(InitialCapacity);
        readonly SimulationEventBuffer<WarpRateChanged> _warp = new SimulationEventBuffer<WarpRateChanged>(InitialCapacity);
        readonly SimulationEventBuffer<ReferenceBodyChanged> _references = new SimulationEventBuffer<ReferenceBodyChanged>(InitialCapacity);
        readonly SimulationEventBuffer<PartBroken> _broken = new SimulationEventBuffer<PartBroken>(InitialCapacity);
        readonly SimulationEventBuffer<TouchedDown> _touched = new SimulationEventBuffer<TouchedDown>(InitialCapacity);
        readonly SimulationEventBuffer<TouchdownAssessed> _assessed = new SimulationEventBuffer<TouchdownAssessed>(InitialCapacity);
        readonly SimulationEventBuffer<Spatium.Core.VehicleSystems.VehicleSystemEvent> _systems = new SimulationEventBuffer<Spatium.Core.VehicleSystems.VehicleSystemEvent>(InitialCapacity);

        readonly int[] _cursors = new int[Kinds];
        byte[] _order = new byte[InitialCapacity * 4];
        int _count;

        public MessagePipeSimulationEvents(
            IPublisher<VehicleCreated> vehicleCreated,
            IPublisher<VehicleDestroyed> vehicleDestroyed,
            IPublisher<StageSeparated> stageSeparated,
            IPublisher<EngineStateChanged> engineStateChanged,
            IPublisher<SituationChanged> situationChanged,
            IPublisher<WarpRateChanged> warpRateChanged,
            IPublisher<ReferenceBodyChanged> referenceBodyChanged,
            IPublisher<PartBroken> partBroken,
            IPublisher<TouchedDown> touchedDown,
            IPublisher<TouchdownAssessed> touchdownAssessed,
            IPublisher<Spatium.Core.VehicleSystems.VehicleSystemEvent> vehicleSystems)
        {
            _vehicleSystems = vehicleSystems;
            _vehicleCreated = vehicleCreated;
            _vehicleDestroyed = vehicleDestroyed;
            _stageSeparated = stageSeparated;
            _engineStateChanged = engineStateChanged;
            _situationChanged = situationChanged;
            _warpRateChanged = warpRateChanged;
            _referenceBodyChanged = referenceBodyChanged;
            _partBroken = partBroken;
            _touchedDown = touchedDown;
            _touchdownAssessed = touchdownAssessed;
        }

        public void Publish(in VehicleCreated e) { _created.Add(e); Append(Created); }
        public void Publish(in VehicleDestroyed e) { _destroyed.Add(e); Append(Destroyed); }
        public void Publish(in StageSeparated e) { _separated.Add(e); Append(Separated); }
        public void Publish(in EngineStateChanged e) { _engines.Add(e); Append(Engine); }
        public void Publish(in SituationChanged e) { _situations.Add(e); Append(Situation); }
        public void Publish(in WarpRateChanged e) { _warp.Add(e); Append(Warp); }
        public void Publish(in ReferenceBodyChanged e) { _references.Add(e); Append(Reference); }
        public void Publish(in PartBroken e) { _broken.Add(e); Append(Broken); }
        public void Publish(in TouchedDown e) { _touched.Add(e); Append(Touched); }
        public void Publish(in TouchdownAssessed e) { _assessed.Add(e); Append(Assessed); }
        public void Publish(in Spatium.Core.VehicleSystems.VehicleSystemEvent e) { _systems.Add(e); Append(Systems); }

        public void Flush()
        {
            try
            {
                // Read the count each pass: an event raised by a subscriber during the flush is published in this one too.
                for (int i = 0; i < _count; i++)
                {
                    byte kind = _order[i];
                    int index = _cursors[kind]++;
                    switch (kind)
                    {
                        case Created: _vehicleCreated.Publish(_created[index]); break;
                        case Destroyed: _vehicleDestroyed.Publish(_destroyed[index]); break;
                        case Separated: _stageSeparated.Publish(_separated[index]); break;
                        case Engine: _engineStateChanged.Publish(_engines[index]); break;
                        case Situation: _situationChanged.Publish(_situations[index]); break;
                        case Warp: _warpRateChanged.Publish(_warp[index]); break;
                        case Reference: _referenceBodyChanged.Publish(_references[index]); break;
                        case Broken: _partBroken.Publish(_broken[index]); break;
                        case Touched: _touchedDown.Publish(_touched[index]); break;
                        case Assessed: _touchdownAssessed.Publish(_assessed[index]); break;
                        case Systems: _vehicleSystems.Publish(_systems[index]); break;
                    }
                }
            }
            finally
            {
                // A throwing subscriber must not replay this frame's events next frame.
                _count = 0;
                Array.Clear(_cursors, 0, Kinds);
                _created.Clear();
                _destroyed.Clear();
                _separated.Clear();
                _engines.Clear();
                _situations.Clear();
                _warp.Clear();
                _references.Clear();
                _broken.Clear();
                _touched.Clear();
                _assessed.Clear();
                _systems.Clear();
            }
        }

        void Append(byte kind)
        {
            if (_count == _order.Length)
            {
                Array.Resize(ref _order, _order.Length * 2);
            }

            _order[_count++] = kind;
        }
    }
}
