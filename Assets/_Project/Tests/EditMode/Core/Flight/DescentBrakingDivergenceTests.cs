using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// S4 T11 item 5: BRAKING with a diverged solution (t_go NaN, as UPFG gives for a gate it cannot reach) never steers or throttles
    /// on it, holds the last command, and lets go with <see cref="ProgramOutcome.SiteUnreachable"/> after exactly
    /// <see cref="BrakingGuidanceSettings.DivergedCycles"/> cycles in a row — it used to stay in BRAKING forever with NaN flowing into
    /// the gate and the steering.
    /// </summary>
    public sealed class DescentBrakingDivergenceTests
    {
        static readonly BodyId Moon = TestBodies.Moon;
        static readonly GeodeticCoordinate Site = new GeodeticCoordinate(0.0, 0.4, 0.0);

        [Test]
        public void A_diverged_braking_solution_releases_SiteUnreachable_after_the_set_cycles()
        {
            TestSimulation sim = TestSimulation.OverTerrain(new PlaneTerrain(Moon, TestBodies.MoonRadius, Site, 0.0), TestLander.Catalog());
            VehicleState lander = TestLander.Place(sim, TestLander.Powered(0), Moon, Site, QuaternionD.Identity, 3000.0, Vector3d.Zero);
            sim.Input(lander, 0.5, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            var phase = new DescentBrakingPhase(new DivergingGuidance(sim.BrakingGuidance), sim.DescentGeometry, sim.DescentThrust, sim.Readouts, sim.DescentSettings);
            FlightProgramState program = lander.Program;
            program.Engage(FlightProgramId.Descent, null);
            var memory = new DescentMemory
            {
                Phase = ProgramPhase.DescentBraking, Body = Moon, SiteLatitude = Site.Latitude, SiteLongitude = Site.Longitude, Downrange = Vector3d.UnitY,
                SaturatedSince = double.NaN, BrakingThrottle = 0.9,
            };
            program.Guidance = new PoweredGuidanceMemory { Status = PoweredGuidanceStatus.Active, TimeToGo = 200.0, HasConverged = true, Lambda = Vector3d.UnitX };

            int limit = sim.DescentSettings.Braking.DivergedCycles;
            int cycles = 0;
            for (; cycles < 10 * limit && program.Engaged; cycles++)
            {
                var step = new DescentStep(sim.Reader(lander), default(ControlInput), program, new StepContext(sim.Universe.Time, 0.02, 0), 1e5);
                phase.Step(in step, ref memory, out ControlInput command);
                Assert.That(double.IsNaN(command.Throttle) || double.IsNaN(command.HoldDirection.X), Is.False, "never a NaN command");
                Assert.That(command.Throttle, Is.GreaterThan(0.0), "the throttle held while it waits");
            }

            Assert.That(cycles, Is.EqualTo(limit), "let go after exactly the set cycles");
            Assert.That(program.Outcome, Is.EqualTo(ProgramOutcome.SiteUnreachable));
        }

        /// <summary>The real braking guidance, its in-flight cycle diverging (t_go NaN).</summary>
        sealed class DivergingGuidance : IBrakingGuidance
        {
            readonly IBrakingGuidance _real;

            public DivergingGuidance(IBrakingGuidance real) => _real = real;

            public PoweredGuidanceMemory Solve(in PoweredGuidanceMemory warm, in NavigationState navigation, in BrakingGate gate, in BurnStage stage) =>
                _real.Solve(in warm, in navigation, in gate, in stage);

            public PoweredGuidanceMemory Cycle(in PoweredGuidanceMemory memory, in NavigationState navigation, in BrakingGate gate, in BurnStage stage)
            {
                PoweredGuidanceMemory next = memory;
                next.TimeToGo = double.NaN;
                next.Lambda = new Vector3d(double.NaN, 0, 0);
                next.HasConverged = false;
                return next;
            }

            public bool IsConverged(in PoweredGuidanceMemory memory) => _real.IsConverged(in memory);
            public bool IsUsable(in PoweredGuidanceMemory memory) => _real.IsUsable(in memory);
            public Vector3d Steering(in PoweredGuidanceMemory memory, double time) => _real.Steering(in memory, time);
            public double Miss(in PoweredGuidanceMemory memory, in BrakingGate gate) => _real.Miss(in memory, in gate);

            public double TrimmedThrottle(double throttle, double miss, in PoweredGuidanceMemory memory, in NavigationState navigation, in BrakingGate gate) =>
                _real.TrimmedThrottle(throttle, miss, in memory, in navigation, in gate);
        }
    }
}
