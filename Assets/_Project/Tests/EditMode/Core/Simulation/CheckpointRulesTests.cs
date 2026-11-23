using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// The checkpoint moments (living-vehicle UX §11.2, S6 T6b): the orbit reached and each flown node once, "TEI − 10 min" only for a burn out
    /// of a closed orbit about another body than the launch's (not TLI from the parking orbit, not LOI from the approach hyperbola), and the
    /// bound-orbit test against vis-viva (circular speed bound, escape speed not).
    /// </summary>
    public sealed class CheckpointRulesTests
    {
        static readonly BodyId Earth = new BodyId("Earth"), Moon = new BodyId("Moon");
        static readonly VehicleId Vehicle = new VehicleId(1);

        [Test]
        public void The_orbit_reached_and_each_flown_node_are_taken_once()
        {
            var memory = new CheckpointMemory();
            CheckpointFacts orbit = Idle(new ProgramReport(FlightProgramId.Ascent, 0, 0, 0, Vector3d.Zero));
            Assert.That(Step(memory, orbit).OrbitReached, Is.True, "ASCENT completed: orbit reached");
            Assert.That(Step(memory, orbit).OrbitReached, Is.False, "not again for the same vehicle");

            CheckpointFacts tli = Idle(new ProgramReport(FlightProgramId.Execute, 3, 0, 0.2, Vector3d.Zero));
            Assert.That(Step(memory, tli).BurnDone, Is.True, "EXEC completed node 3: burn done");
            Assert.That(Step(memory, tli).BurnDone, Is.False, "node 3 once");
            Assert.That(Step(memory, Idle(new ProgramReport(FlightProgramId.Execute, 4, 0, 0.1, Vector3d.Zero))).BurnDone, Is.True, "the next node");
        }

        [Test]
        public void Ten_minutes_before_a_burn_only_from_an_orbit_about_another_body_than_the_launch()
        {
            var memory = new CheckpointMemory();
            Step(memory, new CheckpointFacts(Vehicle, Earth, Situation.Prelaunch, FlightProgramId.Ascent, ProgramOutcome.None, default, default, ProgramPhase.None,
                false, false, 0));
            Assert.That(memory.LaunchBody, Is.EqualTo(Earth), "the launch remembers its body");

            Assert.That(Step(memory, Armed(Earth, closed: true)).BeforeBurn, Is.False, "TLI from Earth's parking orbit: no");
            Assert.That(Step(memory, Armed(Moon, closed: false)).BeforeBurn, Is.False, "LOI from the approach hyperbola: no");
            Assert.That(Step(memory, Armed(Moon, closed: true)).BeforeBurn, Is.True, "TEI from lunar orbit: yes");
            Assert.That(Step(memory, Armed(Moon, closed: true)).BeforeBurn, Is.False, "once per node");

            var unlaunched = new CheckpointMemory();
            Assert.That(Step(unlaunched, Armed(Earth, closed: true)).BeforeBurn, Is.True, "no launch seen (a flight started in orbit): any orbit");
        }

        [Test]
        public void A_bound_orbit_is_negative_specific_energy()
        {
            const double mu = 3.986004418e14, r = 6.771e6;
            double circular = System.Math.Sqrt(mu / r), escape = System.Math.Sqrt(2 * mu / r);
            var position = new Vector3d(r, 0, 0);
            Assert.That(CheckpointFacts.IsClosed(position, new Vector3d(0, circular, 0), mu), Is.True, "circular speed: bound");
            Assert.That(CheckpointFacts.IsClosed(position, new Vector3d(0, escape * 0.999, 0), mu), Is.True, "just under escape: bound");
            Assert.That(CheckpointFacts.IsClosed(position, new Vector3d(0, escape * 1.001, 0), mu), Is.False, "over escape speed: not bound");
        }

        static CheckpointMoments Step(CheckpointMemory memory, CheckpointFacts facts)
        {
            CheckpointMoments moments = CheckpointRules.Evaluate(memory, in facts);
            CheckpointRules.Remember(memory, in facts, in moments);
            return moments;
        }

        static CheckpointFacts Idle(ProgramReport report) =>
            new CheckpointFacts(Vehicle, Earth, Situation.Coasting, FlightProgramId.None, ProgramOutcome.Completed, report, default, ProgramPhase.None, false, true, 100);

        /// <summary>EXEC engaged on node 7, ignition in 5 min, not ignited.</summary>
        static CheckpointFacts Armed(BodyId body, bool closed)
        {
            var exec = new NodeExecutionMemory { Phase = ProgramPhase.ExecOrient, NodeId = 7, IgnitionTime = 400 };
            return new CheckpointFacts(Vehicle, body, Situation.Coasting, FlightProgramId.Execute, ProgramOutcome.None, default, exec, ProgramPhase.None, true,
                closed, 100);
        }
    }
}
