using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Services.Storage;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Puts a decoded, checked save into the live flight (S6 T5), between frames on the main thread — the only place a load changes
    /// anything: the state roots through the one restore path (<see cref="ISimulationRestore"/>: deep copy into the live objects, every
    /// restore listener told, <c>RestoreCount</c> moved so every presenter re-seeds), the coordinator's carry, each engine-side section by
    /// key (owners the save does not mention reset to their defaults), the flight's id, and the clock paused (UX §11.2: a load arrives
    /// paused at 1×).
    /// </summary>
    public interface IFlightSwap
    {
        /// <summary>The roots a save's state must decode into, in order.</summary>
        IReadOnlyList<Type> RootTypes { get; }

        void Apply(FlightSaveDocument document);
    }

    /// <inheritdoc cref="IFlightSwap"/>
    public sealed class FlightSwap : IFlightSwap
    {
        readonly ISimulationRestore _restore;
        readonly ISimulationCoordinatorCarry _coordinator;
        readonly ISimulationClockControl _clock;
        readonly IFlightSaveSections _sections;
        readonly IFlightIdentity _flight;

        public FlightSwap(ISimulationRestore restore, ISimulationCoordinatorCarry coordinator, ISimulationClockControl clock, IFlightSaveSections sections,
            IFlightIdentity flight)
        {
            _restore = restore;
            _coordinator = coordinator;
            _clock = clock;
            _sections = sections;
            _flight = flight;
        }

        public IReadOnlyList<Type> RootTypes => _restore.RootTypes;

        public void Apply(FlightSaveDocument document)
        {
            _restore.Restore(document.Roots);
            _coordinator.Resume(document.Carry);
            foreach (IFlightSaveSection section in _sections.All)
            {
                if (TryFind(document.Sections, section.Key, out object value))
                {
                    section.Restore(value);
                }
                else
                {
                    section.ResetToDefault();
                }
            }

            _flight.Adopt(document.Header.FlightId);
            _clock.RequestWarpRate(0);
        }

        static bool TryFind(IReadOnlyList<KeyValuePair<string, object>> sections, string key, out object value)
        {
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i].Key == key)
                {
                    value = sections[i].Value;
                    return true;
                }
            }

            value = null;
            return false;
        }
    }
}
