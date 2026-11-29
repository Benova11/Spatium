using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// A commanded loss of one engine (an engine out, S7 T1: a proof's engine-out check), applied between steps. The engine stops as a flame-out
    /// stops it — no new state: <see cref="EngineModuleState.Ignited"/> off and <see cref="EngineModuleState.FlamedOut"/> on, so
    /// <see cref="PropulsionPhase"/> spools it down from where it is and never relights it, and the stage stack, the cut-off forecast and the
    /// attitude authority count it out (as they count a starved engine).
    /// </summary>
    public interface IEngineShutdown
    {
        /// <summary>Shuts the engine of part <paramref name="partInstanceId"/> down at <paramref name="time"/>; false when it is not a running engine.</summary>
        bool ShutDown(VehicleState vehicle, int partInstanceId, double time);
    }

    /// <inheritdoc cref="IEngineShutdown"/>
    public sealed class EngineShutdown : IEngineShutdown
    {
        readonly IPartCatalog _parts;
        readonly ISimulationEventSink _events;

        public EngineShutdown(IPartCatalog parts, ISimulationEventSink events)
        {
            _parts = parts;
            _events = events;
        }

        public bool ShutDown(VehicleState vehicle, int partInstanceId, double time)
        {
            foreach (PartState part in vehicle.Parts)
            {
                if (part.InstanceId != partInstanceId)
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition && part.Modules[m] is EngineModuleState state && state.Ignited && !state.FlamedOut)
                    {
                        state.Ignited = false;
                        state.FlamedOut = true;
                        _events.Publish(new EngineStateChanged(time, vehicle.Id, part.InstanceId, EngineEvent.FlamedOut));
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
