using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Meta.Saves;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The save format around a <see cref="TestSimulation"/> as the game's saver and loader use it (S6 T5): a snapshot of the roots through
    /// the one restore path, the content manifest of the session's parts, bodies and settings, the coordinator's carry; and the load — decode
    /// into fresh objects, check, then restore through <see cref="SimulationRestore"/> and resume the carry.
    /// </summary>
    public sealed class SaveTestKit
    {
        /// <summary>A fixed save time: the same inputs give the same bytes.</summary>
        public static readonly DateTime SavedUtc = new DateTime(2031, 3, 20, 12, 0, 0, DateTimeKind.Utc);

        public SaveTestKit(TestSimulation sim, IPartCatalog parts = null, SaveSectionTypes sections = null)
        {
            Sim = sim;
            Shape = new StateShape();
            Codec = new FlightSaveCodec(Shape, SaveMigrationTable.Default, sections ?? SaveSectionTypes.None);
            Content = new SaveContent(new SaveContentSources(parts ?? sim.Parts, sim.Catalog,
                new[] { new KeyValuePair<string, object>("simulation", sim.Settings) }), new ContentHasher(new StateHasher(Shape)));
        }

        public TestSimulation Sim { get; }
        public StateShape Shape { get; }
        public FlightSaveCodec Codec { get; }
        public SaveContent Content { get; }

        /// <summary>The save document of the simulation now (between frames: with the coordinator's carry).</summary>
        public FlightSaveDocument Document(SaveSlotKind kind = SaveSlotKind.Quick, string name = "quicksave")
        {
            object[] roots = Sim.Restore.Snapshot();
            var universe = (UniverseState)roots[0];
            var header = new SaveHeader(SaveFormat.Version, "test-build", "test-platform", string.Empty, kind, name, "f-test", AutosaveMoment.None, SavedUtc);
            Sim.Universe.TryGetVehicle(Sim.Universe.ActiveVehicleId, out VehicleState active);
            var summary = new SaveSummary(active?.Name, active?.ReferenceBody ?? default, active?.Situation ?? Situation.Prelaunch, double.NaN, double.NaN,
                universe.Mission.CrewSeats, universe.Time - universe.Mission.LaunchTime, universe.Time);
            return new FlightSaveDocument(header, summary, Content.Build(universe), Sim.Coordinator.Carry, roots, null);
        }

        /// <summary>The simulation saved now, as text.</summary>
        public string Save() => Codec.Encode(Document()).Text;

        /// <summary>Decodes <paramref name="text"/> into fresh objects (the roots in the restore path's order).</summary>
        public SaveDecodeResult Decode(string text) => Codec.Decode(text, Sim.Restore.RootTypes);

        /// <summary>The loader's swap: the decoded roots restored into the live ones (listeners told), the carry resumed. Throws on a failed decode.</summary>
        public void Load(string text)
        {
            SaveDecodeResult decoded = Decode(text);
            if (!decoded.Succeeded)
            {
                throw new InvalidOperationException($"load failed: {decoded.Failure} {decoded.ErrorField} at {decoded.Line}:{decoded.Position}");
            }

            Sim.Restore.Restore(decoded.Document.Roots);
            Sim.Coordinator.Resume(decoded.Document.Carry);
        }

        /// <summary>Saves, loads the save into the live simulation, and returns the text (a round trip at this instant).</summary>
        public string RoundTrip()
        {
            string text = Save();
            Load(text);
            return text;
        }
    }
}
