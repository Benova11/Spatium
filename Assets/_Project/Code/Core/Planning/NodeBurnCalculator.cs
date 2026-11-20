using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The reference <see cref="INodeBurnCalculator"/> (the walk is stated on the interface).</summary>
    public sealed class NodeBurnCalculator : INodeBurnCalculator
    {
        const double MinimumThrottle = 1e-6;

        readonly IStageStack _stack;
        readonly PlanningSettings _settings;
        StageSummary[] _stages = new StageSummary[16];

        public NodeBurnCalculator(IStageStack stack, PlanningSettings settings)
        {
            _stack = stack;
            _settings = settings;
        }

        public BurnEstimate Estimate(VehicleId vehicle, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments)
        {
            int count = _stack.Compute(vehicle, _stages);
            while (count == _stages.Length)
            {
                _stages = new StageSummary[_stages.Length * 2];
                count = _stack.Compute(vehicle, _stages);
            }

            return Estimate(_stages, count, deltaV, in conditions, segments);
        }

        public BurnEstimate Estimate(StageSummary[] stages, int stageCount, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments)
        {
            double throttle = System.Math.Min(1.0, System.Math.Max(MinimumThrottle, conditions.Throttle));
            double limit = conditions.AccelerationLimit > 0 ? conditions.AccelerationLimit : double.PositiveInfinity;
            double before = System.Math.Max(0.0, conditions.DeltaVBefore);
            double need = System.Math.Max(0.0, deltaV);
            int capacity = segments?.Length ?? 0;

            double available = 0.0;
            double delivered = 0.0;
            double clock = 0.0;
            double half = need > 0 ? double.NaN : 0.0;
            int written = 0;
            bool started = false;
            int ignitionsLeft = 0;
            bool needsIgnition = false;
            bool firstSeen = false;

            for (int i = 0; i < stageCount; i++)
            {
                StageSummary stage = stages[i];
                double ve = stage.ExhaustVelocity;
                double thrust = stage.Thrust * throttle;
                if (!stage.CanFire || !(stage.DeltaV > 0) || double.IsInfinity(stage.DeltaV) || !(thrust > 0) || !(ve > 0))
                {
                    continue;
                }

                // Earlier nodes burn this stage's propellant first.
                double spent = System.Math.Min(before, stage.DeltaV);
                before -= spent;
                double mass = stage.MassAtIgnition * System.Math.Exp(-spent / ve);
                double left = stage.DeltaV - spent;
                available += left;
                if (!(left > 0) || delivered >= need)
                {
                    continue;
                }

                if (!firstSeen)
                {
                    firstSeen = true;
                    needsIgnition = stage.Condition != StageEngineCondition.Running;
                    ignitionsLeft = IgnitionsLeft(in stage);
                }

                double gap = started ? _settings.StagingGap : 0.0;
                clock += gap;
                double take = System.Math.Min(left, need - delivered);
                if (double.IsNaN(half) && delivered + take >= 0.5 * need)
                {
                    half = clock + TimeFor(mass, thrust, ve, limit, 0.5 * need - delivered);
                }

                double duration = TimeFor(mass, thrust, ve, limit, take);
                if (written < capacity)
                {
                    segments[written++] = new BurnStageSegment(stage.Activation, stage.EngineName, take, duration, clock, gap);
                }

                clock += duration;
                delivered += take;
                started = true;
            }

            if (double.IsNaN(half))
            {
                half = clock;
            }

            double loss = BurnFormulas.RobbinsLoss(delivered, conditions.AngularRate, clock);
            double fraction = conditions.Period > 0 && !double.IsInfinity(conditions.Period) ? clock / conditions.Period : 0.0;
            return new BurnEstimate(need, available, clock, half, loss, fraction, written, ignitionsLeft, needsIgnition);
        }

        /// <summary>
        /// Time to gain <paramref name="deltaV"/> from mass m: constant thrust F until F/m reaches the limit (at m* = F/a_max, after
        /// v_e·ln(m/m*)), then constant acceleration a_max (brief §A step 2 segments).
        /// </summary>
        static double TimeFor(double mass, double thrust, double ve, double limit, double deltaV)
        {
            if (!(deltaV > 0))
            {
                return 0.0;
            }

            if (double.IsInfinity(limit))
            {
                return BurnFormulas.BurnTime(mass, thrust, ve, deltaV);
            }

            if (thrust / mass >= limit)
            {
                return deltaV / limit;
            }

            double toLimit = ve * System.Math.Log(mass * limit / thrust);
            return deltaV <= toLimit
                ? BurnFormulas.BurnTime(mass, thrust, ve, deltaV)
                : BurnFormulas.BurnTime(mass, thrust, ve, toLimit) + (deltaV - toLimit) / limit;
        }

        /// <summary>
        /// Ignitions left on a stage, counting the one this burn uses: not yet lit → restarts + 1 (the first light and every
        /// restart); shut down → its relights left; running → relights left after it shuts down. −1 when unlimited.
        /// </summary>
        static int IgnitionsLeft(in StageSummary stage)
        {
            if (stage.RestartsLeft < 0)
            {
                return -1;
            }

            return stage.Condition == StageEngineCondition.Ready ? stage.RestartsLeft + 1 : stage.RestartsLeft;
        }
    }
}
