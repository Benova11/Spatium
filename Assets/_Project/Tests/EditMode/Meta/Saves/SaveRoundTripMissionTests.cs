using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Meta.Saves;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Sim;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The reference mission saved and loaded at the brief's named points (M6 brief §7 round-trip test; S6 T5; category LongRun): the
    /// Earth → Moon → Earth mission is flown once uninterrupted, then again with a quicksave between frames at each point — written to
    /// text, decoded into fresh state objects, checked, and swapped into the live simulation through the one restore path (as the loader
    /// does: listeners told, the coordinator's carry resumed) — and flown on to the splashdown. Every leg's state hash and the final one
    /// must equal the uninterrupted run's bit for bit; each point's save must re-encode to the same bytes. The report gives each point's
    /// size and the main-thread snapshot, encode, decode and restore times; the budget is asserted with margin.
    /// </summary>
    [Category("LongRun")]
    public sealed class SaveRoundTripMissionTests
    {
        /// <summary>Budget, measured on the reference machine (M-series Mac, .NET 6) with margin: the largest mid-mission save, bytes.</summary>
        const int MaxBytes = 1_200_000;

        /// <summary>Budget: the main-thread cost of a save (the copier's snapshot), ms — the flight never waits longer for a quicksave.</summary>
        const double MaxSnapshotMs = 15.0;

        /// <summary>Budget: encoding (off the main thread), ms.</summary>
        const double MaxEncodeMs = 100.0;

        const double Degree = Math.PI / 180;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void The_mission_saved_and_loaded_at_named_points_ends_bit_identical_to_the_uninterrupted_run()
        {
            var watch = Stopwatch.StartNew();
            var plain = new LunarMission();
            plain.FlyThereAndBack();
            ulong plainFinal = StateHash.Of(plain.Sim.Universe);
            TestContext.WriteLine($"uninterrupted run {watch.Elapsed.TotalSeconds:F0} s, {plain.Legs.Count} legs");

            var tripped = new LunarMission();
            var kit = new SaveTestKit(tripped.Sim);
            List<SavePoint> points = Points(tripped);
            tripped.Sim.AfterFrame = () =>
            {
                foreach (SavePoint point in points)
                {
                    if (point.Done == null && point.Due())
                    {
                        point.Done = RoundTrip(kit, tripped);
                        break;
                    }
                }
            };
            tripped.FlyThereAndBack();
            TestContext.WriteLine($"both runs {watch.Elapsed.TotalSeconds:F0} s");

            var table = new StringBuilder("point | MET | leg | bytes | snapshot ms | encode ms | decode ms | restore ms | re-encode identical | next leg hash identical\n");
            foreach (SavePoint point in points)
            {
                Measured m = point.Done;
                if (m == null)
                {
                    table.AppendLine($"{point.Name} | not reached");
                    continue;
                }

                bool next = m.Leg < tripped.Legs.Count && m.Leg < plain.Legs.Count && tripped.Legs[m.Leg].Hash == plain.Legs[m.Leg].Hash;
                table.AppendLine($"{point.Name} | {tripped.Elapsed(m.Time)} | {tripped.Legs[m.Leg].Name} | {m.Bytes:N0} | {m.SnapshotMs:F2} | {m.EncodeMs:F1} | " +
                                 $"{m.DecodeMs:F1} | {m.RestoreMs:F2} | {(m.Identical ? "yes" : "NO")} | {(next ? "yes" : "NO")}");
            }

            TestContext.WriteLine(table.ToString());
            TestContext.WriteLine(tripped.Log.ToString());

            foreach (SavePoint point in points)
            {
                Assert.That(point.Done, Is.Not.Null, $"save point '{point.Name}' reached");
                Assert.That(point.Done.Identical, Is.True, $"'{point.Name}': save → load → save byte-identical");
                Assert.That(point.Done.Bytes, Is.LessThanOrEqualTo(MaxBytes), $"'{point.Name}': size budget");
                Assert.That(point.Done.SnapshotMs, Is.LessThanOrEqualTo(MaxSnapshotMs), $"'{point.Name}': main-thread budget");
                Assert.That(point.Done.EncodeMs, Is.LessThanOrEqualTo(MaxEncodeMs), $"'{point.Name}': encode budget");
            }

            Assert.That(tripped.Legs.Count, Is.EqualTo(plain.Legs.Count), "every leg flown after the loads");
            for (int i = 0; i < plain.Legs.Count; i++)
            {
                Assert.That(tripped.Legs[i].Hash, Is.EqualTo(plain.Legs[i].Hash), $"the universe after '{plain.Legs[i].Name}' bit-identical to the uninterrupted run");
            }

            Assert.That(StateHash.Of(tripped.Sim.Universe), Is.EqualTo(plainFinal), "the final state bit-identical");
        }

        /// <summary>A quicksave now, decoded into fresh objects and swapped in, with its costs.</summary>
        static Measured RoundTrip(SaveTestKit kit, LunarMission mission)
        {
            var m = new Measured { Time = mission.Sim.Universe.Time, Leg = mission.Legs.Count - 1 };
            var clock = Stopwatch.StartNew();
            FlightSaveDocument document = kit.Document();
            m.SnapshotMs = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            string text = kit.Codec.Encode(document).Text;
            m.EncodeMs = clock.Elapsed.TotalMilliseconds;
            m.Bytes = Encoding.UTF8.GetByteCount(text);
            clock.Restart();
            SaveDecodeResult decoded = kit.Decode(text);
            m.DecodeMs = clock.Elapsed.TotalMilliseconds;
            Assert.That(decoded.Succeeded, Is.True, $"{decoded.Failure} {decoded.ErrorField} {decoded.Line}:{decoded.Position}");
            Assert.That(kit.Content.Check(decoded.Document.Content).Failure, Is.EqualTo(LoadFailure.None));
            m.Identical = kit.Codec.Encode(new FlightSaveDocument(decoded.Document.Header, decoded.Document.Summary, decoded.Document.Content,
                decoded.Document.Carry, decoded.Document.Roots, null)).Text == text;
            clock.Restart();
            // The pilot's warp request is the pilot's, not the save's (a game load arrives paused; the harness flies on as it was asked).
            double requested = kit.Sim.Clock.RequestedWarpRate;
            kit.Sim.Restore.Restore(decoded.Document.Roots);
            kit.Sim.Coordinator.Resume(decoded.Document.Carry);
            kit.Sim.Clock.RequestWarpRate(requested);
            m.RestoreMs = clock.Elapsed.TotalMilliseconds;
            mission.Log.AppendLine($"    [save point] T+{mission.Elapsed(m.Time)}: {m.Bytes:N0} bytes, loaded");
            return m;
        }

        /// <summary>The brief's points (§7), each the first frame boundary where its condition holds, in mission order.</summary>
        static List<SavePoint> Points(LunarMission m)
        {
            VehicleState V() => m.Vehicle;
            string Leg() => m.Legs.Count > 0 ? m.Legs[m.Legs.Count - 1].Name : string.Empty;
            double Met() => m.Sim.Universe.Time - m.Sim.Universe.Mission.LaunchTime;
            double Altitude() => V().Position.Magnitude - m.Sim.Catalog.Get(V().ReferenceBody).Radius;
            bool Ignited() => BurnRemaining.IsIgnited(V().Program.Execution);
            bool Shadow() => m.Sim.PowerReadouts.TryGet(V().Id, out PowerReadout power) && power.InShadow;
            return new List<SavePoint>
            {
                new SavePoint("on the pad", () => Leg() == "pad" && V().Situation == Situation.Prelaunch && m.Sim.Universe.Time > m.Window.LaunchTime - 600),
                new SavePoint("mid first-stage burn (max-Q)", () => Leg() == "ascent" && Met() >= 70),
                new SavePoint("parking orbit, TLI planned, EXEC armed", () => Leg() == "TLI" && V().Program.Active == FlightProgramId.Execute && !Ignited()),
                new SavePoint("mid-TLI burn", () => Leg() == "TLI" && Ignited() && m.Sim.Universe.Time - V().Program.Execution.IgnitionTime > 60),
                new SavePoint("translunar coast under warp", () => Leg() == "coast" && m.Sim.Clock.WarpRate >= 1000),
                new SavePoint("lunar orbit in eclipse", () => V().ReferenceBody == TestBodies.Moon && V().Situation == Situation.Coasting && Shadow()),
                new SavePoint("mid powered descent", () => Leg() == "descent" && V().Program.Descent.Phase == ProgramPhase.DescentBraking && Altitude() < 10e3),
                new SavePoint("landed", () => V().Situation == Situation.Landed && V().ReferenceBody == TestBodies.Moon && Leg() == "lunar ascent"),
                new SavePoint("mid lunar ascent", () => Leg() == "lunar ascent" && V().Situation == Situation.Flying && Altitude() > 5e3),
                new SavePoint("after TEI", () => Leg() == "MCC-1"),
                new SavePoint("at ENTRY PREP", () => V().Program.Active == FlightProgramId.Entry && V().Program.Entry.Phase == ProgramPhase.EntryPrep),
                new SavePoint("at peak heating", () => V().Program.Active == FlightProgramId.Entry && V().ReferenceBody == TestBodies.Earth && Altitude() < 70e3),
                new SavePoint("under the drogues", () => V().Program.Active == FlightProgramId.Entry && V().Program.Entry.Phase == ProgramPhase.EntryChutes),
            };
        }

        sealed class SavePoint
        {
            public SavePoint(string name, Func<bool> due)
            {
                Name = name;
                Due = due;
            }

            public string Name { get; }
            public Func<bool> Due { get; }
            public Measured Done { get; set; }
        }

        sealed class Measured
        {
            public double Time;
            public int Leg;
            public int Bytes;
            public double SnapshotMs, EncodeMs, DecodeMs, RestoreMs;
            public bool Identical;
        }
    }
}
