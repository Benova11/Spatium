using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// Brief §B "Formulas" and §G B: burn time and the half-Δv ignition lead against the rocket equation; the TLI reference
    /// (LV-9 S3: 930 kN, I_sp 363 s, 258.5 t, Δv 3,131.4 → t_b 578.9 s, t½ 352.1 s, Robbins 61.2 m/s at n = 1.1834e-3 s⁻¹).
    /// </summary>
    public sealed class BurnArithmeticTests
    {
        const double Ve = 363.0 * PhysicalConstants.StandardGravity;
        const double Thrust = 930_000.0;
        const double Mass = 258_500.0;

        readonly BurnStageSegment[] _segments = new BurnStageSegment[8];
        INodeBurnCalculator _calculator;

        [SetUp]
        public void SetUp() => _calculator = new NodeBurnCalculator(new FixedStageStack(), PlanningSettings.Default);

        static StageSummary Stage(int activation, double mass, double deltaV, double thrust = Thrust, StageEngineCondition condition = StageEngineCondition.Ready, int restarts = 2) =>
            new StageSummary(activation, "engine", condition == StageEngineCondition.Running, 1.0, deltaV, mass * Ve / thrust * (1 - System.Math.Exp(-deltaV / Ve)), Ve,
                condition, restarts, thrust, thrust / Ve, mass, mass * System.Math.Exp(-deltaV / Ve), 0.0);

        BurnEstimate Estimate(double deltaV, BurnConditions conditions, params StageSummary[] stages) =>
            _calculator.Estimate(stages, stages.Length, deltaV, in conditions, _segments);

        static BurnConditions Free(double angularRate = 0.0, double before = 0.0) =>
            new BurnConditions(1.0, double.PositiveInfinity, before, angularRate, double.PositiveInfinity);

        [Test]
        public void TLI_reference_burn_time_ignition_lead_and_Robbins_loss()
        {
            const double n = 1.1834e-3;
            BurnEstimate tli = Estimate(3_131.4, Free(n), Stage(4, Mass, 4_061.0));

            Assert.That(tli.BurnTime, Is.EqualTo(578.9).Within(0.1), "t_b (brief §B)");
            Assert.That(tli.IgnitionLead, Is.EqualTo(352.1).Within(0.1), "t½ — not the naive t_b/2 = 289 s");
            Assert.That(tli.FiniteBurnLoss, Is.EqualTo(61.2).Within(0.1), "Robbins ΔV(n t_b)²/24");
            Assert.That(tli.IsShort, Is.False);
            Assert.That(tli.DeltaVAvailable, Is.EqualTo(4_061.0).Within(1e-9));
            Assert.That(tli.IgnitionsLeft, Is.EqualTo(3), "a fresh engine with two restarts: three ignitions");
            Assert.That(tli.NeedsIgnition, Is.True);

            // The lead is where the rocket equation reaches half the Δv.
            Assert.That(BurnFormulas.DeltaVAfter(Mass, Thrust, Ve, tli.IgnitionLead), Is.EqualTo(0.5 * 3_131.4).Within(1e-9 * 3_131.4));
            Assert.That(BurnFormulas.DeltaVAfter(Mass, Thrust, Ve, tli.BurnTime), Is.EqualTo(3_131.4).Within(1e-9 * 3_131.4));
        }

        [Test]
        public void Throttle_scales_the_burn_time_not_the_delta_v()
        {
            var half = new BurnConditions(0.5, double.PositiveInfinity, 0.0, 0.0, double.PositiveInfinity);
            BurnEstimate full = Estimate(1_000.0, Free(), Stage(0, Mass, 4_000.0));
            BurnEstimate halved = Estimate(1_000.0, half, Stage(0, Mass, 4_000.0));
            Assert.That(halved.BurnTime, Is.EqualTo(2 * full.BurnTime).Within(1e-9));
            Assert.That(halved.IgnitionLead, Is.EqualTo(2 * full.IgnitionLead).Within(1e-9));
        }

        [Test]
        public void A_burn_across_two_stages_walks_them_with_the_staging_gap()
        {
            double gap = PlanningSettings.Default.StagingGap;
            StageSummary lower = Stage(2, 100_000.0, 1_000.0, 400_000.0);
            StageSummary upper = Stage(3, 30_000.0, 2_000.0, 100_000.0);
            double tLower = BurnFormulas.BurnTime(100_000.0, 400_000.0, Ve, 1_000.0);

            BurnEstimate burn = Estimate(2_400.0, Free(), lower, upper);
            Assert.That(burn.SegmentCount, Is.EqualTo(2));
            Assert.That(_segments[0].DeltaV, Is.EqualTo(1_000.0).Within(1e-9));
            Assert.That(_segments[1].DeltaV, Is.EqualTo(1_400.0).Within(1e-9));
            Assert.That(_segments[1].GapBefore, Is.EqualTo(gap));
            Assert.That(_segments[1].StartOffset, Is.EqualTo(tLower + gap).Within(1e-9));
            Assert.That(burn.BurnTime, Is.EqualTo(tLower + gap + BurnFormulas.BurnTime(30_000.0, 100_000.0, Ve, 1_400.0)).Within(1e-9));
            Assert.That(burn.IgnitionLead, Is.EqualTo(tLower + gap + BurnFormulas.BurnTime(30_000.0, 100_000.0, Ve, 200.0)).Within(1e-9),
                "half (1,200 m/s) falls 200 m/s into the upper stage, gap included");

            BurnEstimate early = Estimate(1_500.0, Free(), lower, upper);
            Assert.That(early.IgnitionLead, Is.EqualTo(BurnFormulas.BurnTime(100_000.0, 400_000.0, Ve, 750.0)).Within(1e-9));

            BurnEstimate tooMuch = Estimate(3_500.0, Free(), lower, upper);
            Assert.That(tooMuch.Shortfall, Is.EqualTo(500.0).Within(1e-9));
        }

        [Test]
        public void A_g_limited_burn_holds_the_limit_once_reached()
        {
            // 100 t at 400 kN: 4 m/s² rising; limit 10 m/s² reached at m* = F/a = 40 t, after v_e ln(100/40).
            const double limit = 10.0;
            StageSummary stage = Stage(0, 100_000.0, 4_000.0, 400_000.0);
            double toLimit = Ve * System.Math.Log(100_000.0 / 40_000.0);
            var conditions = new BurnConditions(1.0, limit, 0.0, 0.0, double.PositiveInfinity);
            BurnEstimate burn = Estimate(toLimit + 500.0, conditions, stage);
            Assert.That(burn.BurnTime, Is.EqualTo(BurnFormulas.BurnTime(100_000.0, 400_000.0, Ve, toLimit) + 500.0 / limit).Within(1e-9));
        }

        [Test]
        public void Earlier_nodes_spend_their_delta_v_first()
        {
            StageSummary stage = Stage(0, Mass, 4_061.0);
            BurnEstimate second = Estimate(1_000.0, Free(before: 2_000.0), stage);
            double massThen = Mass * System.Math.Exp(-2_000.0 / Ve);
            Assert.That(second.BurnTime, Is.EqualTo(BurnFormulas.BurnTime(massThen, Thrust, Ve, 1_000.0)).Within(1e-9));
            Assert.That(second.DeltaVAvailable, Is.EqualTo(2_061.0).Within(1e-9));
        }

        [Test]
        public void Ignitions_left_count_the_ignition_the_burn_needs()
        {
            Assert.That(Estimate(10, Free(), Stage(0, Mass, 100, condition: StageEngineCondition.ShutDown, restarts: 1)).IgnitionsLeft, Is.EqualTo(1));
            BurnEstimate running = Estimate(10, Free(), Stage(0, Mass, 100, condition: StageEngineCondition.Running, restarts: 1));
            Assert.That(running.NeedsIgnition, Is.False);
            Assert.That(Estimate(10, Free(), Stage(0, Mass, 100, restarts: -1)).IgnitionsLeft, Is.EqualTo(-1));
            BurnEstimate spent = Estimate(10, Free(), Stage(0, Mass, 100, condition: StageEngineCondition.OutOfRestarts, restarts: 0), Stage(1, Mass / 2, 500));
            Assert.That(spent.SegmentCount, Is.EqualTo(1));
            Assert.That(_segments[0].Activation, Is.EqualTo(1), "a stage that cannot fire is skipped");
        }
    }
}
