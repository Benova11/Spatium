namespace Spatium.Core.Contact
{
    /// <summary>
    /// The full-thrust stop in any regime (UX return-and-entry §16, review N12; S6 UX gate blocker 1): from now, full thrust steered so the
    /// <b>net</b> acceleration (thrust plus gravity) points against the velocity relative to the ground — the thrust carries the vehicle's
    /// weight and brakes with the rest, so the stop runs down the straight line of the current velocity (<see cref="Steer"/>; where full
    /// thrust cannot both hold the weight and brake, it is held plain retrograde). The mass falls as it burns and the thrust ramps up
    /// linearly over the spool time, in the local gravity less the centrifugal relief v_h²/r on a spherical body of the vehicle's radius r
    /// (the radial equation of motion: the height is the height over that sphere, so the ground's curvature is in the relief and nowhere
    /// else; the Coriolis term and the turn of the vertical are left out) —
    /// integrated forward (midpoint, a fixed <see cref="Steps"/> steps over the first-order stop time — the speed over the steered
    /// deceleration at full thrust after the spool-up, <see cref="Steer"/>, so a near-level stop at T/W ≈ 1 is sized by its √(a_T² − g²), not
    /// by a_T — at most <see cref="MaxSteps"/>: bounded cost, ~10 µs) until the surface speed is gone. A budget spent before the stop or the
    /// dry tank is no answer either way: <see cref="Known"/> false, never a "cannot stop" (S6 fix-batch gate-4 S4). In vertical flight it
    /// reduces to <see cref="StopBurn"/>'s closed form.
    /// <para>
    /// Why not plain retrograde: braking from orbital speed nearly level, thrust held against the velocity has almost no vertical share, so
    /// the stop sinks under the Moon's gravity — 21 km from the reference descent's braking state (13.9 km, VS −33 m/s, HS 954 m/s, 3.6 m/s²),
    /// a false "cannot stop" in a nominal descent. A pilot (and DESCENT) holds the weight; this stop is what full thrust can do.
    /// </para>
    /// When a ground height is given, the trajectory also reports where it would reach the ground still moving (<see cref="ReachesGround"/>,
    /// <see cref="GroundTime"/>, <see cref="GroundSpeed"/>). A pure value.
    /// </summary>
    public readonly struct StopTrajectory
    {
        /// <summary>Steps per first-order stop time.</summary>
        public const int Steps = 200;

        /// <summary>The integration's hard cap (a stop whose estimate was far too short).</summary>
        public const int MaxSteps = 1000;

        /// <summary>The surface speed that counts as stopped, m/s.</summary>
        const double Stopped = 0.01;

        StopTrajectory(bool canStop, double heightLost, double downrange, double time, double deltaV, double groundTime, double groundSpeed, bool known = true)
        {
            Known = known;
            DeltaV = deltaV;
            CanStop = canStop;
            HeightLost = heightLost;
            Downrange = downrange;
            Time = time;
            GroundTime = groundTime;
            GroundSpeed = groundSpeed;
        }

        static StopTrajectory Never(double groundTime = double.NaN, double groundSpeed = double.NaN) =>
            new StopTrajectory(false, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, 0.0, groundTime, groundSpeed);

        /// <summary>The step budget ran out before the stop or the dry tank: no answer (every figure NaN).</summary>
        static StopTrajectory Unknown() =>
            new StopTrajectory(false, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, false);

        /// <summary>Full thrust brings the surface speed to zero.</summary>
        public bool CanStop { get; }

        /// <summary>
        /// The integration reached an answer — the stop, or that full thrust cannot make it (too little thrust, the tank dry first). False when
        /// it ran out of steps first: then <see cref="CanStop"/> is false but means nothing, and every figure is NaN.
        /// </summary>
        public bool Known { get; }

        /// <summary>Height lost from now to the stop, m (negative when the stop ends higher).</summary>
        public double HeightLost { get; }

        /// <summary>Distance travelled over the ground to the stop along the current heading, m.</summary>
        public double Downrange { get; }

        /// <summary>Seconds from now to the stop.</summary>
        public double Time { get; }

        /// <summary>The Δv the stop expends, ∫F/m dt (gravity loss included in what it takes), m/s.</summary>
        public double DeltaV { get; }

        /// <summary>The stop reaches the given ground height still moving (NaN times when it stops above, or no ground was given).</summary>
        public bool ReachesGround => !double.IsNaN(GroundTime);

        /// <summary>Seconds from now until the full-thrust path reaches the ground height still moving; NaN when it does not (within the integrated span).</summary>
        public double GroundTime { get; }

        /// <summary>The surface speed there, m/s; NaN when it does not reach the ground.</summary>
        public double GroundSpeed { get; }

        /// <summary>
        /// The stop from vertical speed <paramref name="vertical"/> (m/s, + up) and horizontal speed <paramref name="horizontal"/> (m/s ≥ 0)
        /// with full thrust <paramref name="thrust"/> (N), mass flow <paramref name="massFlow"/> (kg/s), mass <paramref name="mass"/> (kg),
        /// gravity <paramref name="gravity"/> (m/s²), spool-up <paramref name="spoolTime"/> (s), the body radius under the vehicle
        /// <paramref name="radius"/> (m; ∞: flat), the propellant's burn time at full thrust <paramref name="burnTime"/> (s; past it: cannot stop)
        /// and the height over the ground <paramref name="ground"/> (m; ∞: no ground crossing is looked for).
        /// </summary>
        public static StopTrajectory Integrate(double vertical, double horizontal, double thrust, double massFlow, double mass, double gravity, double spoolTime,
            double radius = double.PositiveInfinity, double burnTime = double.PositiveInfinity, double ground = double.PositiveInfinity)
        {
            double speed = System.Math.Sqrt(vertical * vertical + horizontal * horizontal);
            if (!(thrust > 0) || !(mass > 0) || !(massFlow >= 0))
            {
                return Never();
            }

            if (speed <= Stopped)
            {
                return new StopTrajectory(true, 0.0, 0.0, 0.0, 0.0, double.NaN, double.NaN);
            }

            double net = thrust / mass - gravity;
            if (!(net > 0) && vertical <= 0)
            {
                return Never();
            }

            // The first-order stop time: the spool-up, then the speed over the deceleration full thrust gives along the line (Steer; plain
            // retrograde's a_T − g·max(0, −v̂_z) where it cannot hold the weight off the line).
            double aT = thrust / mass;
            double deceleration = Steer(vertical, horizontal, aT, gravity - horizontal * horizontal / radius, out double steered)
                ? steered
                : aT - gravity * System.Math.Max(0.0, -vertical / speed);
            double estimate = spoolTime + speed / System.Math.Max(deceleration, 1e-3);
            double dt = estimate / Steps;
            double z = 0, x = 0, vz = vertical, vx = horizontal, t = 0, spent = 0;
            double groundTime = double.NaN, groundSpeed = double.NaN;
            for (int i = 0; i < MaxSteps; i++)
            {
                double s = System.Math.Sqrt(vz * vz + vx * vx);
                if (t > burnTime)
                {
                    // The stage runs dry before the stop.
                    return Never(groundTime, groundSpeed);
                }

                if (s <= Stopped)
                {
                    return new StopTrajectory(true, -z, x, t, spent, groundTime, groundSpeed);
                }

                // Midpoint: the acceleration at the start, then at the half step.
                Accelerate(vz, vx, t, thrust, massFlow, mass, gravity, radius, spoolTime, out double az, out double ax);
                if ((vz + dt * az) * vz + (vx + dt * ax) * vx <= 0)
                {
                    // The stop falls inside this step (on the start's acceleration): at f = −v·a / (|a|² dt) of it. Taking it here keeps
                    // the midpoint from sampling the thrust after the velocity has turned (it would point the other way).
                    double f = System.Math.Min(1.0, System.Math.Max(0.0, -(vz * az + vx * ax) / System.Math.Max((az * az + ax * ax) * dt, 1e-24)));
                    double ez = z + f * dt * (vz + 0.5 * f * dt * az);
                    Cross(z, ez, s, 0.0, t, f * dt, ground, ref groundTime, ref groundSpeed);
                    x += f * dt * (vx + 0.5 * f * dt * ax);
                    return new StopTrajectory(true, -ez, x, t + f * dt, spent + f * dt * Thrust(t + 0.5 * f * dt, thrust, massFlow, mass, spoolTime),
                        groundTime, groundSpeed);
                }

                double hz = vz + 0.5 * dt * az, hx = vx + 0.5 * dt * ax;
                Accelerate(hz, hx, t + 0.5 * dt, thrust, massFlow, mass, gravity, radius, spoolTime, out az, out ax);
                double nz = vz + dt * az, nx = vx + dt * ax;
                if (nz * vz + nx * vx <= 0)
                {
                    // The thrust would reverse the velocity inside the step: the stop is in it — at the fraction f of the step where the
                    // (linearly changing) velocity is least, f = −v·Δv / |Δv|², the distance covered f·dt·(v + f·Δv/2).
                    double dz = nz - vz, dx = nx - vx;
                    double f = System.Math.Min(1.0, System.Math.Max(0.0, -(vz * dz + vx * dx) / System.Math.Max(dz * dz + dx * dx, 1e-24)));
                    double ez = z + f * dt * (vz + 0.5 * f * dz);
                    Cross(z, ez, s, 0.0, t, f * dt, ground, ref groundTime, ref groundSpeed);
                    x += f * dt * (vx + 0.5 * f * dx);
                    return new StopTrajectory(true, -ez, x, t + f * dt, spent + f * dt * Thrust(t + 0.5 * f * dt, thrust, massFlow, mass, spoolTime),
                        groundTime, groundSpeed);
                }

                spent += dt * Thrust(t + 0.5 * dt, thrust, massFlow, mass, spoolTime);
                double next = z + dt * hz;
                Cross(z, next, s, System.Math.Sqrt(nz * nz + nx * nx), t, dt, ground, ref groundTime, ref groundSpeed);
                z = next;
                x += dt * hx;
                vz = nz;
                vx = nx;
                t += dt;
            }

            // Out of steps with speed left and propellant to go: not a "cannot stop" — no answer.
            return Unknown();
        }

        /// <summary>
        /// The first time the path's height (from <paramref name="from"/> to <paramref name="to"/> over <paramref name="span"/> s) falls through
        /// −<paramref name="ground"/>; the speed there interpolated between the step's ends.
        /// </summary>
        static void Cross(double from, double to, double speed, double endSpeed, double t, double span, double ground, ref double groundTime, ref double groundSpeed)
        {
            if (!double.IsNaN(groundTime) || !(to <= -ground) || from <= -ground)
            {
                return;
            }

            double f = (from + ground) / System.Math.Max(from - to, 1e-12);
            groundTime = t + f * span;
            groundSpeed = speed + f * (endSpeed - speed);
        }

        /// <summary>
        /// The stop's steering (the one home of the rule): with the thrust acceleration <paramref name="thrustAcceleration"/> (m/s²) and the
        /// effective gravity <paramref name="effectiveGravity"/> (m/s², down; gravity less v_h²/r), the net deceleration a along −v̂ for which
        /// |a·(−v̂) + g_eff·ẑ| = a_T: a = g_eff·v̂_z + √(a_T² − g_eff²(1 − v̂_z²)) — in a vertical fall a_T − g, level √(a_T² − g_eff²). Returns
        /// false (hold plain retrograde) when full thrust cannot hold the weight off the line. The thrust's direction is then
        /// (−a·v̂_x, −a·v̂_z + g_eff) / a_T.
        /// </summary>
        public static bool Steer(double vertical, double horizontal, double thrustAcceleration, double effectiveGravity, out double deceleration)
        {
            double s = System.Math.Sqrt(vertical * vertical + horizontal * horizontal);
            deceleration = 0.0;
            if (!(s > 0) || !(thrustAcceleration > 0))
            {
                return false;
            }

            double uz = vertical / s;
            double discriminant = thrustAcceleration * thrustAcceleration - effectiveGravity * effectiveGravity * (1.0 - uz * uz);
            if (discriminant < 0)
            {
                return false;
            }

            deceleration = effectiveGravity * uz + System.Math.Sqrt(discriminant);
            return deceleration > 0;
        }

        /// <summary>The thrust acceleration at <paramref name="t"/> (ramping over the spool, the mass falling), m/s².</summary>
        static double Thrust(double t, double thrust, double massFlow, double mass, double spool)
        {
            double ramp = spool > 0 ? System.Math.Min(1.0, t / spool) : 1.0;
            double burnt = spool > 0 && t < spool ? massFlow * t * t / (2.0 * spool) : massFlow * (t - 0.5 * System.Math.Max(0.0, spool));
            return ramp * thrust / System.Math.Max(1e-6 * mass, mass - burnt);
        }

        /// <summary>Full thrust (ramping over the spool, the mass at <paramref name="t"/>) steered by <see cref="Steer"/>, gravity down.</summary>
        static void Accelerate(double vz, double vx, double t, double thrust, double massFlow, double mass, double gravity, double radius, double spool,
            out double az, out double ax)
        {
            double s = System.Math.Sqrt(vz * vz + vx * vx);
            double aT = Thrust(t, thrust, massFlow, mass, spool);
            double g = gravity - vx * vx / radius;
            if (s > 0 && Steer(vz, vx, aT, g, out double a))
            {
                az = -vz / s * a;
                ax = -vx / s * a;
                return;
            }

            double k = s > 0 ? aT / s : 0.0;
            az = -vz * k - g;
            ax = -vx * k;
        }
    }
}
