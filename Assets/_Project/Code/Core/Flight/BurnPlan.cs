namespace Spatium.Core.Flight
{
    /// <summary>
    /// The time-to-go and thrust integrals of a burn that gains a velocity |v_go| over a list of stages, in firing order
    /// (UPFG step 2–3: Brand, Brown &amp; Higgins 1973, NTRS 19740004402; PEGAS <c>upfg.m</c>). Each stage burns at full
    /// thrust until its acceleration reaches the limit a_max, then at a_max (the throttle law's g-limit): the stage is split
    /// at t* = τ(1 − a₀/a_max), τ = v_e/a₀. Constant thrust gains L = −v_e ln(1 − t_b/τ), so a part-burn of ΔV takes
    /// t_b = τ(1 − e^(−ΔV/v_e)); at the limit L = a_max·t_b. Stages are used up in turn until |v_go| is spent, with each
    /// later stage's gap before it; the last stage that can burn takes whatever is left, even beyond its propellant, so
    /// the corrector stays continuous when the stages run short (<see cref="Capacity"/> says by how much). Pure,
    /// allocation-free.
    /// </summary>
    public static class BurnPlan
    {
        /// <summary>
        /// The integrals over the burn that gains <paramref name="velocityToGo"/> on the first <paramref name="count"/> of
        /// <paramref name="stages"/> (its <see cref="ThrustIntegrals.Duration"/> is t_go), with the acceleration held at or
        /// under <paramref name="maxAcceleration"/>. Zero duration when no stage can burn.
        /// </summary>
        public static ThrustIntegrals Integrate(BurnStage[] stages, int count, double velocityToGo, double maxAcceleration)
        {
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                if (stages[i].CanBurn)
                {
                    last = i;
                }
            }

            ThrustIntegrals total = default;
            double need = velocityToGo;
            bool first = true;
            for (int i = 0; i <= last && need > 0; i++)
            {
                BurnStage stage = stages[i];
                if (!stage.CanBurn)
                {
                    continue;
                }

                if (!first && stage.Gap > 0)
                {
                    total = total.Then(ThrustIntegrals.Coast(stage.Gap));
                }

                first = false;
                bool isLast = i == last;
                double ve = stage.ExhaustVelocity;
                double a0 = stage.Thrust / stage.StartMass;
                double tau = ve / a0;
                double endMass = stage.StartMass - stage.Propellant;
                bool limited = maxAcceleration > 0 && !double.IsInfinity(maxAcceleration);
                if (limited && a0 >= maxAcceleration)
                {
                    total = total.Then(Limited(ref need, ve * System.Math.Log(stage.StartMass / endMass), maxAcceleration, isLast));
                    continue;
                }

                // Constant thrust to burnout or to the limit, whichever comes first; then at the limit.
                double limitMass = limited ? stage.StartMass * a0 / maxAcceleration : 0.0;
                bool reachesLimit = limitMass > endMass;
                double constantCapacity = ve * System.Math.Log(stage.StartMass / (reachesLimit ? limitMass : endMass));
                double take = isLast && !reachesLimit ? need : System.Math.Min(need, constantCapacity);
                total = total.Then(ThrustIntegrals.ConstantThrust(ve, tau, tau * (1.0 - System.Math.Exp(-take / ve))));
                need -= take;
                if (reachesLimit && need > 0)
                {
                    total = total.Then(Limited(ref need, ve * System.Math.Log(limitMass / endMass), maxAcceleration, isLast));
                }
            }

            return total;
        }

        /// <summary>The whole Δv the stages can give (rocket equation per stage), m/s: what the plan has before it runs short.</summary>
        public static double Capacity(BurnStage[] stages, int count) => Capacity(stages, count, 0.0, 0.0);

        /// <summary>
        /// <see cref="Capacity(BurnStage[], int)"/> when <paramref name="shedMass"/> kg is still to be jettisoned inside the plan (a fairing):
        /// the first stage that can burn carries it for <paramref name="carriedFor"/> s at full thrust (ṁ = F/v_e), then it and every later
        /// stage go without it. With <paramref name="carriedFor"/> 0 this is the most the plan can give — an upper bound, reached only if the
        /// mass goes at once; each second it is carried gives less, down to <see cref="Capacity(BurnStage[], int)"/> when it is carried to
        /// that stage's burnout. A stage the shed mass would leave without dry mass gives nothing for its lightened part.
        /// </summary>
        public static double Capacity(BurnStage[] stages, int count, double shedMass, double carriedFor)
        {
            double capacity = 0;
            bool first = true;
            for (int i = 0; i < count; i++)
            {
                BurnStage stage = stages[i];
                if (!stage.CanBurn)
                {
                    continue;
                }

                double ve = stage.ExhaustVelocity;
                double end = stage.StartMass - stage.Propellant;
                double carried = first && carriedFor > 0 ? System.Math.Min(stage.Propellant, stage.Thrust / ve * carriedFor) : 0.0;
                first = false;
                double atJettison = stage.StartMass - carried;
                capacity += ve * System.Math.Log(stage.StartMass / atJettison);
                if (atJettison > end && end > shedMass)
                {
                    capacity += ve * System.Math.Log((atJettison - shedMass) / (end - shedMass));
                }
            }

            return capacity;
        }

        static ThrustIntegrals Limited(ref double need, double capacity, double maxAcceleration, bool isLast)
        {
            double take = isLast ? need : System.Math.Min(need, capacity);
            need -= take;
            return ThrustIntegrals.ConstantAcceleration(maxAcceleration, take / maxAcceleration);
        }
    }
}
