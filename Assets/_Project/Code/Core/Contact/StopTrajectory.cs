namespace Spatium.Core.Contact
{
    /// <summary>
    /// The full-thrust stop in any regime (UX return-and-entry §16, review N12): from now, full thrust held surface-retrograde (against
    /// the velocity relative to the ground), the mass falling as it burns, the thrust ramping up linearly over the spool time, in uniform
    /// local gravity on a spherical body of the vehicle's radius r (the centrifugal relief v_h²/r, and the height judged against the ground
    /// below the stop point, which falls x²/2r over the downrange x — a braking stop from orbital speed runs hundreds of km; the Coriolis
    /// term and the turn of the vertical are left out) —
    /// integrated forward (midpoint, a fixed <see cref="Steps"/> steps over the first-order stop time, at most <see cref="MaxSteps"/>:
    /// bounded cost, ~10 µs) until the surface speed is gone. In vertical flight it reduces to <see cref="StopBurn"/>'s closed form. A pure value.
    /// </summary>
    public readonly struct StopTrajectory
    {
        /// <summary>Steps per first-order stop time.</summary>
        public const int Steps = 200;

        /// <summary>The integration's hard cap (a stop whose estimate was far too short).</summary>
        public const int MaxSteps = 1000;

        /// <summary>The surface speed that counts as stopped, m/s.</summary>
        const double Stopped = 0.01;

        StopTrajectory(bool canStop, double heightLost, double downrange, double time, double deltaV = 0.0)
        {
            DeltaV = deltaV;
            CanStop = canStop;
            HeightLost = heightLost;
            Downrange = downrange;
            Time = time;
        }

        /// <summary>Full thrust brings the surface speed to zero.</summary>
        public bool CanStop { get; }

        /// <summary>Height lost from now to the stop, m (negative when the stop ends higher).</summary>
        public double HeightLost { get; }

        /// <summary>Distance travelled over the ground to the stop along the current heading, m.</summary>
        public double Downrange { get; }

        /// <summary>Seconds from now to the stop.</summary>
        public double Time { get; }

        /// <summary>The Δv the stop expends, ∫F/m dt (gravity loss included in what it takes), m/s.</summary>
        public double DeltaV { get; }

        /// <summary>
        /// The stop from vertical speed <paramref name="vertical"/> (m/s, + up) and horizontal speed <paramref name="horizontal"/> (m/s ≥ 0)
        /// with full thrust <paramref name="thrust"/> (N), mass flow <paramref name="massFlow"/> (kg/s), mass <paramref name="mass"/> (kg),
        /// gravity <paramref name="gravity"/> (m/s²), spool-up <paramref name="spoolTime"/> (s), the body radius under the vehicle
        /// <paramref name="radius"/> (m; ∞: flat) and the propellant's burn time at full thrust <paramref name="burnTime"/> (s; past it: cannot stop).
        /// </summary>
        public static StopTrajectory Integrate(double vertical, double horizontal, double thrust, double massFlow, double mass, double gravity, double spoolTime,
            double radius = double.PositiveInfinity, double burnTime = double.PositiveInfinity)
        {
            double speed = System.Math.Sqrt(vertical * vertical + horizontal * horizontal);
            if (!(thrust > 0) || !(mass > 0) || !(massFlow >= 0))
            {
                return new StopTrajectory(false, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
            }

            if (speed <= Stopped)
            {
                return new StopTrajectory(true, 0.0, 0.0, 0.0);
            }

            double net = thrust / mass - gravity;
            if (!(net > 0) && vertical <= 0)
            {
                return new StopTrajectory(false, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
            }

            double estimate = spoolTime + speed / System.Math.Max(thrust / mass - gravity * System.Math.Max(0.0, -vertical / speed), 1e-3);
            double dt = estimate / Steps;
            double z = 0, x = 0, vz = vertical, vx = horizontal, t = 0, spent = 0;
            for (int i = 0; i < MaxSteps; i++)
            {
                double s = System.Math.Sqrt(vz * vz + vx * vx);
                if (t > burnTime)
                {
                    // The stage runs dry before the stop.
                    break;
                }

                if (s <= Stopped)
                {
                    return new StopTrajectory(true, Lost(z, x, radius), x, t, spent);
                }

                // Midpoint: the acceleration at the start, then at the half step.
                Accelerate(vz, vx, t, thrust, massFlow, mass, gravity, radius, spoolTime, out double az, out double ax);
                if ((vz + dt * az) * vz + (vx + dt * ax) * vx <= 0)
                {
                    // The stop falls inside this step (on the start's acceleration): at f = −v·a / (|a|² dt) of it. Taking it here keeps
                    // the midpoint from sampling the thrust after the velocity has turned (it would point the other way).
                    double f = System.Math.Min(1.0, System.Math.Max(0.0, -(vz * az + vx * ax) / System.Math.Max((az * az + ax * ax) * dt, 1e-24)));
                    z += f * dt * (vz + 0.5 * f * dt * az);
                    x += f * dt * (vx + 0.5 * f * dt * ax);
                    return new StopTrajectory(true, Lost(z, x, radius), x, t + f * dt, spent + f * dt * Thrust(t + 0.5 * f * dt, thrust, massFlow, mass, spoolTime));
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
                    z += f * dt * (vz + 0.5 * f * dz);
                    x += f * dt * (vx + 0.5 * f * dx);
                    return new StopTrajectory(true, Lost(z, x, radius), x, t + f * dt, spent + f * dt * Thrust(t + 0.5 * f * dt, thrust, massFlow, mass, spoolTime));
                }

                spent += dt * Thrust(t + 0.5 * dt, thrust, massFlow, mass, spoolTime);
                z += dt * hz;
                x += dt * hx;
                vz = nz;
                vx = nx;
                t += dt;
            }

            return new StopTrajectory(false, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        }

        /// <summary>Height lost relative to the ground below the stop: the drop −z, less the ground's fall x²/2r over the downrange x.</summary>
        static double Lost(double z, double x, double radius) => -z - x * x / (2.0 * radius);

        /// <summary>The thrust acceleration at <paramref name="t"/> (ramping over the spool, the mass falling), m/s².</summary>
        static double Thrust(double t, double thrust, double massFlow, double mass, double spool)
        {
            double ramp = spool > 0 ? System.Math.Min(1.0, t / spool) : 1.0;
            double burnt = spool > 0 && t < spool ? massFlow * t * t / (2.0 * spool) : massFlow * (t - 0.5 * System.Math.Max(0.0, spool));
            return ramp * thrust / System.Math.Max(1e-6 * mass, mass - burnt);
        }

        /// <summary>Full thrust (ramping over the spool) against the velocity, the mass at <paramref name="t"/>, gravity down.</summary>
        static void Accelerate(double vz, double vx, double t, double thrust, double massFlow, double mass, double gravity, double radius, double spool,
            out double az, out double ax)
        {
            double s = System.Math.Sqrt(vz * vz + vx * vx);
            double a = s > 0 ? Thrust(t, thrust, massFlow, mass, spool) / s : 0.0;
            az = -vz * a - gravity + vx * vx / radius;
            ax = -vx * a;
        }
    }
}
