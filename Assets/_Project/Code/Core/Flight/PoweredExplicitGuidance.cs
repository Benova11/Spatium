using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IPoweredGuidance"/>: Unified Powered Flight Guidance in standard-ascent form (Brand, Brown
    /// &amp; Higgins, "Space Shuttle GN&amp;C Equation Document No. 24: Unified Powered Flight Guidance", NASA JSC 1973,
    /// NTRS 19740004402; McHenry et al., J. Astronaut. Sci. 27(1), 1979), transcribed after the open PEGAS
    /// <c>upfg.m</c>, as the flight-dynamics brief §A states it:
    /// <list type="number">
    /// <item>v_go ← v_go − Δv_sensed since the last cycle.</item>
    /// <item>t_go and the thrust integrals L, J, S, Q, P, H over the stages (<see cref="BurnPlan"/>, <see cref="ThrustIntegrals"/>).</item>
    /// <item>λ = unit(v_go); r_grav scaled by (t_go/t_go,prev)² (−½·μ/r²·r̂·t_go² to start); r_go = r_d − (r + v t_go + r_grav),
    /// its downrange component replaced so that λ·r_go = S (free downrange), plus r_bias; λ̇ = (r_go − Sλ)/(Q − SJ/L);
    /// î_F = unit(λ − λ̇J/L); t_λ = t + J/L.</item>
    /// <item>The turning corrections, with φ = ∠(î_F, λ) and φ̇ = −φL/J (PEGAS's sign: the angle closes at t_λ, so the
    /// cross-term vanishes): v_thrust = (L − ½Lφ² − Jφφ̇ − ½Hφ̇²)λ − (Lφ + Jφ̇)·unit(λ̇); r_thrust likewise with S, Q, P;
    /// v_bias = v_go − v_thrust, r_bias = r_go − r_thrust.</item>
    /// <item>Gravity over the burn by the gravity model's own coast (n-body inherits it): r_c1 = r − r_thrust/10 − v_thrust t_go/30,
    /// v_c1 = v + 1.2 r_thrust/t_go − v_thrust/10; v_grav = v_c2 − v_c1, r_grav = r_c2 − r_c1 − v_c1 t_go.</item>
    /// <item>Target: r_p = r + v t_go + r_grav + r_thrust in the target plane (frozen r × v, or the target's own); Direct: r_d =
    /// r_t·r̂_p, v_d = the target's cut-off velocity in (r̂_d, î_z, î_h) — √(μ/r_t) downrange (î_z = î_h × r̂_d) for an orbit; ViaApoapsis: r_d = max(|r_p|, r_safe)·r̂_p, v_d = √(2μ r_t/(r_d(r_d + r_t))) (apoapsis at r_t).
    /// v_go = v_d − v − v_grav + v_bias.</item>
    /// <item>Converged when |Δt_go|/t_go is under the tolerance for the given cycles in a row; frozen once converged with
    /// t_go under the freeze time.</item>
    /// </list>
    /// <see cref="InsertionMode.Auto"/> latches <see cref="InsertionMode.ViaApoapsis"/> when the solution has not converged
    /// <see cref="GuidanceTuning.UnconvergedTimeout"/> after it started afresh, the stages cannot supply |v_go|, or t_go has grown
    /// for more than <see cref="GuidanceTuning.MaxGrowingCycles"/> cycles (the brief's turn trigger (b), |λ̇|·t_go &gt; 0.5 rad, is
    /// dropped: astrodynamics review). Guards: |λ·î_z| &lt; 0.1 (the downrange replacement) or a vanishing q − s·j/l make the cycle
    /// unconverged instead of dividing by ~0.
    /// </summary>
    public sealed class PoweredExplicitGuidance : IPoweredGuidance
    {
        /// <summary>|λ·î_z| under this makes the downrange replacement r_go,z = (S − λ·r_go,xy)/(λ·î_z) ill-conditioned: the cycle is unconverged.</summary>
        const double MinimumDownrangeShare = 0.1;

        /// <summary>A relative size under which a denominator (q − s·j/l) counts as zero: the cycle is unconverged.</summary>
        const double DegenerateRelative = 1e-12;

        readonly IGravityModel _gravity;

        public PoweredExplicitGuidance(IGravityModel gravity)
        {
            _gravity = gravity;
        }

        public PoweredGuidanceMemory Start(in NavigationState navigation, in PoweredTarget target, BurnStage[] stages, int count, int stageIndex)
        {
            Vector3d r = navigation.Position;
            Vector3d v = navigation.Velocity;
            Vector3d normal = target.HasPlane ? target.PlaneNormal : Vector3d.Cross(r, v).Normalized;
            Vector3d up = r.Normalized;
            Vector3d downrange = Vector3d.Cross(normal, up).Normalized;

            // The first r_d: over the point the burn ends, the range flown at the mean of the horizontal and target speeds
            // over a first t_go (PEGAS starts 20° downrange instead).
            Vector3d initialVgo = CutOffVelocity(in target, up, downrange, normal) - v;
            double firstTgo = BurnPlan.Integrate(stages, count, initialVgo.Magnitude, target.MaxAcceleration).Duration;
            double range = 0.5 * (Vector3d.Dot(v, downrange) + target.DownrangeSpeed) * firstTgo / r.Magnitude;
            Vector3d endUp = up * System.Math.Cos(range) + downrange * System.Math.Sin(range);
            Vector3d endDownrange = Vector3d.Cross(normal, endUp).Normalized;
            var memory = new PoweredGuidanceMemory
            {
                Status = PoweredGuidanceStatus.Active,
                Mode = target.Mode == InsertionMode.ViaApoapsis ? InsertionMode.ViaApoapsis : InsertionMode.Direct,
                PlaneNormal = normal,
                DesiredPosition = endUp * target.Radius,
                // v_go less gravity's share (−g·t_go along the mid-burn vertical), so the first λ is nearly right.
                VelocityToGo = CutOffVelocity(in target, endUp, endDownrange, normal) - v
                               + (up + endUp).Normalized * (target.GravitationalParameter / r.SqrMagnitude * firstTgo),
                SensedAtCycle = navigation.SensedDeltaV,
                CycleTime = navigation.Time,
                ConvergingSince = navigation.Time,
                StageIndex = stageIndex,
            };
            return Cycle(in memory, in navigation, in target, stages, count);
        }

        public PoweredGuidanceMemory Sense(in PoweredGuidanceMemory memory, in NavigationState navigation)
        {
            PoweredGuidanceMemory next = memory;
            next.VelocityToGo = memory.VelocityToGo - (navigation.SensedDeltaV - memory.SensedAtCycle);
            next.SensedAtCycle = navigation.SensedDeltaV;
            next.TimeToGo = memory.TimeToGo - (navigation.Time - memory.CycleTime);
            next.CycleTime = navigation.Time;
            return next;
        }

        public PoweredGuidanceMemory Ignited(in PoweredGuidanceMemory memory, in PoweredTarget target, double time, int stageIndex)
        {
            PoweredGuidanceMemory next = memory;
            next.ConvergedCycles = System.Math.Max(0, System.Math.Min(memory.ConvergedCycles, target.ConvergedCycles - target.Tuning.PostIgnitionCycles));
            next.ConvergingSince = time;
            next.StageIndex = stageIndex;
            return next;
        }

        public bool IsConverged(in PoweredGuidanceMemory memory, in PoweredTarget target) =>
            memory.Status == PoweredGuidanceStatus.Frozen
            || (memory.Status == PoweredGuidanceStatus.Active && memory.ConvergedCycles >= target.ConvergedCycles);

        public Vector3d Steering(in PoweredGuidanceMemory memory, double time) =>
            (memory.Lambda + memory.LambdaRate * (time - memory.LambdaTime)).Normalized;

        public PoweredGuidanceMemory Cycle(in PoweredGuidanceMemory memory, in NavigationState navigation, in PoweredTarget target, BurnStage[] stages, int count)
        {
            // 1. v_go from what the accelerometers sensed since the last cycle.
            PoweredGuidanceMemory next = Sense(in memory, in navigation);
            double time = navigation.Time;
            Vector3d r = navigation.Position;
            Vector3d v = navigation.Velocity;
            Vector3d vgo = next.VelocityToGo;
            double mu = target.GravitationalParameter;

            // 2–3. t_go and the thrust integrals.
            ThrustIntegrals burn = BurnPlan.Integrate(stages, count, vgo.Magnitude, target.MaxAcceleration);
            double tgo = burn.Duration;
            double l = burn.L, j = burn.J, s = burn.S, q = burn.Q, p = burn.P, h = burn.H;
            if (!(tgo > 0) || double.IsInfinity(tgo) || !(l > 0) || !(j > 0))
            {
                return Unconverged(next, time, in target);
            }

            // 4. Steering.
            Vector3d lambda = vgo.Normalized;
            double previousTgo = memory.TimeToGo;
            Vector3d rgrav = previousTgo > 0
                ? memory.GravityPosition * (tgo / previousTgo * (tgo / previousTgo))
                : r * (-0.5 * mu / (r.SqrMagnitude * r.Magnitude) * tgo * tgo);
            Vector3d rd = memory.DesiredPosition;
            Vector3d rgo = rd - (r + v * tgo + rgrav) + memory.PositionBias;
            Vector3d plane = target.HasPlane ? target.PlaneNormal : memory.PlaneNormal;
            Vector3d iz = Vector3d.Cross(plane, rd.Normalized).Normalized;
            Vector3d rgoxy = rgo - iz * Vector3d.Dot(iz, rgo);
            double downrangeShare = Vector3d.Dot(lambda, iz);
            double lambdaDenominator = q - s * j / l;
            if (System.Math.Abs(downrangeShare) < MinimumDownrangeShare || !(System.Math.Abs(lambdaDenominator) > DegenerateRelative * System.Math.Abs(q)))
            {
                return Unconverged(next, time, in target);
            }

            double rgoz = (s - Vector3d.Dot(lambda, rgoxy)) / downrangeShare;
            rgo = rgoxy + iz * rgoz;
            Vector3d lambdaRate = (rgo - lambda * s) / lambdaDenominator;
            Vector3d thrustDirection = (lambda - lambdaRate * (j / l)).Normalized;

            // 5. Thrust-turning corrections.
            double phi = System.Math.Acos(MathD.Clamp(Vector3d.Dot(thrustDirection, lambda), -1, 1));
            double phiRate = -phi * l / j;
            Vector3d across = lambdaRate.Normalized;
            Vector3d vthrust = lambda * (l - 0.5 * l * phi * phi - j * phi * phiRate - 0.5 * h * phiRate * phiRate)
                               - across * (l * phi + j * phiRate);
            Vector3d rthrust = lambda * (s - 0.5 * s * phi * phi - q * phi * phiRate - 0.5 * p * phiRate * phiRate)
                               - across * (s * phi + q * phiRate);
            Vector3d vbias = vgo - vthrust;
            Vector3d rbias = rgo - rthrust;

            // 6. Gravity over the remaining burn, through the model's own coast.
            Vector3d rc1 = r - rthrust * 0.1 - vthrust * (tgo / 30.0);
            Vector3d vc1 = v + rthrust * (1.2 / tgo) - vthrust * 0.1;
            StateVector coasted = _gravity.Coast(navigation.Body, new StateVector(rc1, vc1), time, tgo);
            Vector3d vgrav = coasted.Velocity - vc1;
            rgrav = coasted.Position - rc1 - vc1 * tgo;

            // 7. Target update.
            InsertionMode mode = next.Mode;
            Vector3d rp = r + v * tgo + rgrav + rthrust;
            rp -= plane * Vector3d.Dot(rp, plane);
            double radius = mode == InsertionMode.ViaApoapsis ? System.Math.Max(rp.Magnitude, target.SafeRadius) : target.Radius;
            Vector3d up = rp.Normalized;
            rd = up * radius;
            Vector3d downrange = Vector3d.Cross(plane, up).Normalized;
            Vector3d vd = mode == InsertionMode.ViaApoapsis
                ? downrange * System.Math.Sqrt(2.0 * mu * target.Radius / (radius * (radius + target.Radius)))
                : CutOffVelocity(in target, up, downrange, plane);
            Vector3d newVgo = vd - v - vgrav + vbias;

            if (!Finite(newVgo) || !Finite(lambdaRate) || !Finite(rgrav) || !Finite(rbias))
            {
                return Unconverged(next, time, in target);
            }

            // 8. Convergence.
            double predicted = previousTgo - (time - memory.CycleTime);
            bool converged = previousTgo > 0 && System.Math.Abs(tgo - predicted) < target.ConvergenceTolerance * tgo;
            next.ConvergedCycles = converged ? memory.ConvergedCycles + 1 : 0;
            next.GrowingCycles = previousTgo > 0 && tgo > previousTgo ? memory.GrowingCycles + 1 : 0;
            next.VelocityToGo = newVgo;
            next.GravityPosition = rgrav;
            next.PositionBias = rbias;
            next.DesiredPosition = rd;
            next.PlaneNormal = plane;
            next.TimeToGo = tgo;
            next.Lambda = lambda;
            next.LambdaRate = lambdaRate;
            next.LambdaTime = time + j / l;

            if (target.Mode == InsertionMode.Auto && next.Mode == InsertionMode.Direct
                && (BurnPlan.Capacity(stages, count) < vgo.Magnitude || next.GrowingCycles > target.Tuning.MaxGrowingCycles
                    || (next.ConvergedCycles < target.ConvergedCycles && time - next.ConvergingSince > target.Tuning.UnconvergedTimeout)))
            {
                return Latched(next, time);
            }

            if (next.ConvergedCycles >= target.ConvergedCycles && tgo < target.FreezeTime)
            {
                next.Status = PoweredGuidanceStatus.Frozen;
            }

            return next;
        }

        /// <summary>The cycle did not produce a solution: steering waits; Auto may latch the free-radius mode on the timeout.</summary>
        static PoweredGuidanceMemory Unconverged(PoweredGuidanceMemory next, double time, in PoweredTarget target)
        {
            next.ConvergedCycles = 0;
            return target.Mode == InsertionMode.Auto && next.Mode == InsertionMode.Direct && time - next.ConvergingSince > target.Tuning.UnconvergedTimeout
                ? Latched(next, time)
                : next;
        }

        /// <summary>Switches to <see cref="InsertionMode.ViaApoapsis"/> once; the solution converges afresh.</summary>
        static PoweredGuidanceMemory Latched(PoweredGuidanceMemory next, double time)
        {
            next.Mode = InsertionMode.ViaApoapsis;
            next.ConvergedCycles = 0;
            next.GrowingCycles = 0;
            next.ConvergingSince = time;
            return next;
        }

        /// <summary>The target's cut-off velocity at a point of unit up <paramref name="up"/>, in the frame (up, downrange, normal).</summary>
        static Vector3d CutOffVelocity(in PoweredTarget target, Vector3d up, Vector3d downrange, Vector3d normal) =>
            up * target.RadialSpeed + downrange * target.DownrangeSpeed + normal * target.NormalSpeed;

        static bool Finite(Vector3d a) => !double.IsNaN(a.X + a.Y + a.Z) && !double.IsInfinity(a.X + a.Y + a.Z);
    }
}
