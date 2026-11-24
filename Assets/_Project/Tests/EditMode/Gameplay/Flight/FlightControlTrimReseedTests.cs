using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Planning;
using Spatium.Services.Input;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Flight
{
    /// <summary>
    /// S4 T11 item 3: on taking focus of a vehicle (or after a load) the flight controls reseed the descent-trim counter from Core's
    /// <see cref="FlightProgramState.TrimClicksConsumed"/>. Reset to 0 instead, the pilot's input carried 0 clicks: re-engaged in
    /// TERMINAL, DESCENT read 0 − consumed as N clicks the other way and the descent rate jumped by N × the trim step.
    /// </summary>
    public sealed class FlightControlTrimReseedTests
    {
        [Test]
        public void Taking_focus_carries_the_trim_clicks_Core_has_consumed()
        {
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog());
            VehicleState lander = sim.Factory.Create(TestLander.Powered(0), new VehiclePlacement(TestBodies.Moon,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.MoonRadius + 100.0, 0, 0), Vector3d.Zero), QuaternionD.Identity, Vector3d.Zero,
                Situation.Flying));
            sim.Universe.ActiveVehicleId = lander.Id;
            lander.Program.TrimClicksConsumed = 3;

            var settings = ScriptableObject.CreateInstance<FlightControlSettings>();
            try
            {
                var programs = new FlightProgramControls(sim.Computer, ProgramTakeoverRules.Default, new NoAscent(), new ProgramSelection(), sim.Gear, new NoRestores(), NullSystemsControlInput.Instance);
                var presenter = new FlightControlPresenter(new NoKeys(), sim.Inputs, sim.UniverseReader, settings, programs, new NoNode(),
                    new EntryControls(new Spatium.Core.Recovery.ParachuteReadouts(sim.Universe, sim.Parts, sim.Conditions, sim.Atmosphere, sim.Mass), settings, new EntryProgramReadouts(sim.UniverseReader)));
                presenter.Present(1f / 60f);

                Assert.That(sim.Inputs.TryRead(lander.Id, out ControlInput written), Is.True);
                Assert.That(written.DescentTrimClicks, Is.EqualTo(3), "the count Core has consumed: no clicks pending, none reversed");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        sealed class NoRestores : Spatium.Core.Simulation.ISimulationCheckpoints
        {
            public int RestoreCount { get; set; }

            public System.Collections.Generic.IReadOnlyList<Spatium.Core.Simulation.Checkpoint> Checkpoints { get; } =
                new Spatium.Core.Simulation.Checkpoint[0];

            public void Take(Spatium.Core.Simulation.CheckpointKind kind, Spatium.Core.Bodies.BodyId body, int index) { }

            public bool Restore(int position) => false;

            public bool RestoreLaunch() => false;
        }

        /// <summary>
        /// S5 review (restore safety): a checkpoint restore keeps the vehicle's id and puts its consumed stage count back (5 → 2); the controls
        /// re-seed on the restore, so the next input carries 2 — not the 5 they had, which Core would read as three stage presses nobody made.
        /// </summary>
        [Test]
        public void After_a_restore_the_controls_send_no_stage_request_nobody_pressed()
        {
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog());
            VehicleState lander = sim.Factory.Create(TestLander.Powered(0), new VehiclePlacement(TestBodies.Moon,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.MoonRadius + 100.0, 0, 0), Vector3d.Zero), QuaternionD.Identity, Vector3d.Zero,
                Situation.Flying));
            sim.Universe.ActiveVehicleId = lander.Id;
            lander.Commands.LastStageRequestCount = 5;
            var settings = ScriptableObject.CreateInstance<FlightControlSettings>();
            try
            {
                var restores = new NoRestores();
                var programs = new FlightProgramControls(sim.Computer, ProgramTakeoverRules.Default, new NoAscent(), new ProgramSelection(), sim.Gear, restores, NullSystemsControlInput.Instance);
                var presenter = new FlightControlPresenter(new NoKeys(), sim.Inputs, sim.UniverseReader, settings, programs, new NoNode(),
                    new EntryControls(new Spatium.Core.Recovery.ParachuteReadouts(sim.Universe, sim.Parts, sim.Conditions, sim.Atmosphere, sim.Mass), settings, new EntryProgramReadouts(sim.UniverseReader)));
                presenter.Present(1f / 60f);
                lander.Commands.LastStageRequestCount = 2;
                restores.RestoreCount = 1;
                presenter.Present(1f / 60f);

                Assert.That(sim.Inputs.TryRead(lander.Id, out ControlInput written), Is.True);
                Assert.That(written.StageRequestCount, Is.EqualTo(2), "the restored count: no phantom staging");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        sealed class NoKeys : IFlightInput
        {
            public FlightInputFrame Read() => new FlightInputFrame(0, 0, 0, 0, false, false, false, false, false, -1, false);
        }

        sealed class NoAscent : IAscentProgramSource
        {
            public AscentParameters Program => null;
        }

        sealed class NoNode : IManoeuvreDirection
        {
            public bool TryGetDirection(VehicleId vehicle, out Vector3d direction)
            {
                direction = Vector3d.Zero;
                return false;
            }
        }
    }
}
