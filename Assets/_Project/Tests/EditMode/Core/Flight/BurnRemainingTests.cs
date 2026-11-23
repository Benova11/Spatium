using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The burn block's numbers at ignition (UX gate B4; <see cref="BurnRemaining"/>): the remaining Δv along the node equals the plan within
    /// 1 % under an energy cut-off (the review read 3 806 m/s for a 3 164 m/s TLI), and the time left is the full-throttle rocket equation
    /// (the review read 32m 22s against a 9m 33s plan with the engine spooling).
    /// </summary>
    public sealed class BurnRemainingTests
    {
        const double Mu = 3.986004418e14, Radius = 6_571_000.0;

        static NodeExecutionMemory TliMemory(double deltaV, int sign)
        {
            double v = System.Math.Sqrt(Mu / Radius);
            double after = v + sign * deltaV;
            return new NodeExecutionMemory
            {
                Phase = ProgramPhase.ExecWait,
                DeltaV = new Vector3d(0, sign * deltaV, 0),
                EnergyCutOff = true,
                GravitationalParameter = Mu,
                PlannedEnergy = 0.5 * after * after - Mu / Radius,
            };
        }

        [TestCase(3164.0, 1)]
        [TestCase(930.0, 1)]
        [TestCase(898.0, -1)]
        public void Under_an_energy_cut_off_the_remaining_at_ignition_is_the_plan_within_one_percent(double deltaV, int sign)
        {
            NodeExecutionMemory memory = TliMemory(deltaV, sign);
            double v = System.Math.Sqrt(Mu / Radius);
            // At the node, and at ignition half a burn earlier on the circular orbit (the same speed and energy, the velocity turned 20°).
            double atNode = BurnRemaining.Along(in memory, new Vector3d(Radius, 0, 0), new Vector3d(0, v, 0), Vector3d.Zero);
            double turn = 20.0 * System.Math.PI / 180.0;
            var position = new Vector3d(Radius * System.Math.Cos(-turn), Radius * System.Math.Sin(-turn), 0);
            var velocity = new Vector3d(-v * System.Math.Sin(-turn), v * System.Math.Cos(-turn), 0);
            double atIgnition = BurnRemaining.Along(in memory, position, velocity, Vector3d.Zero);
            Assert.That(atNode, Is.EqualTo(deltaV).Within(0.01 * deltaV));
            Assert.That(atIgnition, Is.EqualTo(deltaV).Within(0.01 * deltaV));
        }

        [Test]
        public void The_time_left_is_the_full_throttle_rocket_equation_not_the_spooling_thrust()
        {
            // 100 t, 1 MN at full throttle, v_e 4 400 m/s; the engine at 5 % of its thrust while it spools. Δv = v_e ln 2 burns half the
            // mass: t = 50 000 kg / (F / v_e) = 220 s.
            const double mass = 100_000, thrust = 1e6, ve = 4400;
            var telemetry = new VehicleTelemetrySnapshot(mass, 0.05 * thrust, thrust, 9.8, 0.05, 0.5, 5000, 600, thrust / ve, 0);
            Assert.That(BurnRemaining.TimeLeft(ve * System.Math.Log(2.0), in telemetry), Is.EqualTo(50_000 * ve / thrust).Within(1e-6));
            Assert.That(double.IsNaN(BurnRemaining.TimeLeft(0, in telemetry)), Is.True, "nothing left");
        }
    }
}
