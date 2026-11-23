using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Services.Storage;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Takes the flight as a save document, synchronously, on the main thread (S6 T5): a private snapshot of the state roots through the one
    /// restore path (the copier), the engine-side sections, the coordinator's carry, the list summary, the content manifest and the
    /// header's facts. Everything after (encoding, the write) works on the document alone, off the main thread.
    /// </summary>
    public interface IFlightSnapshots
    {
        /// <summary>Why a capture would be refused now (no flight, the flight has ended); <see cref="SaveRefusal.None"/> when allowed.</summary>
        SaveRefusal Refusal { get; }

        /// <param name="carry">The coordinator's carry: its own between frames (a player's save), <see cref="CoordinatorCarry.None"/> inside a step (the checkpoint autosaves).</param>
        FlightSaveDocument Capture(SaveSlotKind kind, string name, AutosaveMoment moment, CoordinatorCarry carry);
    }

    /// <inheritdoc cref="IFlightSnapshots"/>
    public sealed class FlightSnapshots : IFlightSnapshots
    {
        readonly UniverseState _universe;
        readonly ISimulationRestore _restore;
        readonly IFlightSaveSections _sections;
        readonly IOrbitReader _orbits;
        readonly SaveContent _content;
        readonly SaveEnvironment _environment;

        public FlightSnapshots(UniverseState universe, ISimulationRestore restore, IFlightSaveSections sections, IOrbitReader orbits, SaveContent content, SaveEnvironment environment)
        {
            _universe = universe;
            _restore = restore;
            _sections = sections;
            _orbits = orbits;
            _content = content;
            _environment = environment;
        }

        public SaveRefusal Refusal
        {
            get
            {
                if (!_universe.TryGetVehicle(_universe.ActiveVehicleId, out VehicleState active))
                {
                    return SaveRefusal.NoFlight;
                }

                return active.Situation == Situation.Destroyed || _universe.Mission.Progress == Spatium.Core.Mission.MissionProgress.Ended
                    ? SaveRefusal.FlightEnded
                    : SaveRefusal.None;
            }
        }

        public FlightSaveDocument Capture(SaveSlotKind kind, string name, AutosaveMoment moment, CoordinatorCarry carry)
        {
            object[] roots = _restore.Snapshot();
            var universe = (UniverseState)Array.Find(roots, r => r is UniverseState);
            var sections = new List<KeyValuePair<string, object>>();
            foreach (IFlightSaveSection section in _sections.All)
            {
                sections.Add(new KeyValuePair<string, object>(section.Key, section.Capture()));
            }

            var header = new SaveHeader(SaveFormat.Version, _environment.Build.Build, _environment.Build.Platform, string.Empty, kind, name,
                _environment.Flight.FlightId, moment, _environment.Clock.UtcNow);
            return new FlightSaveDocument(header, Summary(universe), _content.Build(universe), carry, roots, sections);
        }

        SaveSummary Summary(UniverseState universe)
        {
            if (!universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState active))
            {
                return SaveSummary.Empty;
            }

            double periapsis = double.NaN, apoapsis = double.NaN;
            if ((active.Situation == Situation.Coasting || active.Situation == Situation.Flying) && _orbits.TryGet(active.Id, out OrbitReadout readout))
            {
                periapsis = readout.Orbit.PeriapsisAltitude;
                apoapsis = readout.Orbit.ApoapsisAltitude;
            }

            return new SaveSummary(active.Name, active.ReferenceBody, active.Situation, periapsis, apoapsis, universe.Mission.CrewSeats,
                universe.Time - universe.Mission.LaunchTime, universe.Time);
        }
    }
}
