using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The zero-effort-miss / zero-effort-velocity optimal landing law (Cherry 1964 "E-guidance"; Ebrahimi, Bahrami &amp; Roshanian,
    /// JGCD 31(2), 2008; Guo, Hawkins &amp; Wie, JGCD 36(6), 2013), pure. With the target state (r_T, v_T) to be met in t_go under a
    /// constant gravity g:
    /// <list type="bullet">
    /// <item>ZEM = r_T − (r + v·t_go + ½·g·t_go²), ZEV = v_T − (v + g·t_go): the miss and the velocity error if no more thrust.</item>
    /// <item>The control (thrust) acceleration that minimises ∫|a|²dt: a = 6·ZEM/t_go² − 2·ZEV/t_go (ZEM already carries gravity,
    /// so this is the thrust's share; the brief's "thrust acceleration = a_cmd − g" counts gravity twice and is not used).</item>
    /// <item>Flown open loop, the law is linear in time: a(τ) = a₀ + ȧ·τ with ȧ = −12·ZEM/t_go³ + 6·ZEV/t_go², which reaches
    /// r_T, v_T exactly at τ = t_go (<see cref="Rate"/>); recomputed every step it is the same trajectory (closed-loop consistent).</item>
    /// <item>Over a long braking arc (15° of the Moon) a constant g is a poor model of the free fall; the general form takes the
    /// free-fall state at t_go from the gravity model itself (Guo et al. 2013: ZEM = r_T − r_ff(t_go), ZEV = v_T − v_ff(t_go)),
    /// <see cref="FromFreeFall"/> — identical to the constant-g form when the model is a uniform field.</item>
    /// </list>
    /// </summary>
    public static class ZemZev
    {
        /// <summary>
        /// The thrust acceleration from the free-fall prediction (<paramref name="freeFallPosition"/>, <paramref name="freeFallVelocity"/>:
        /// where the vehicle would be at t_go without thrust), m/s².
        /// </summary>
        public static Vector3d FromFreeFall(Vector3d targetPosition, Vector3d targetVelocity, Vector3d freeFallPosition, Vector3d freeFallVelocity, double timeToGo)
        {
            double t = timeToGo;
            return (targetPosition - freeFallPosition) * (6.0 / (t * t)) - (targetVelocity - freeFallVelocity) * (2.0 / t);
        }

        /// <summary>The free-fall form's rate along its own profile, ȧ = −12·ZEM/t_go³ + 6·ZEV/t_go², m/s³.</summary>
        public static Vector3d RateFromFreeFall(Vector3d targetPosition, Vector3d targetVelocity, Vector3d freeFallPosition, Vector3d freeFallVelocity, double timeToGo)
        {
            double t = timeToGo;
            return (targetPosition - freeFallPosition) * (-12.0 / (t * t * t)) + (targetVelocity - freeFallVelocity) * (6.0 / (t * t));
        }

        /// <summary>The thrust acceleration now, m/s².</summary>
        public static Vector3d Acceleration(Vector3d r, Vector3d v, Vector3d targetPosition, Vector3d targetVelocity, Vector3d gravity, double timeToGo)
        {
            double t = timeToGo;
            Vector3d zem = targetPosition - (r + v * t + gravity * (0.5 * t * t));
            Vector3d zev = targetVelocity - (v + gravity * t);
            return zem * (6.0 / (t * t)) - zev * (2.0 / t);
        }

        /// <summary>The law's rate of change along its own open-loop trajectory, ȧ = −12·ZEM/t_go³ + 6·ZEV/t_go², m/s³.</summary>
        public static Vector3d Rate(Vector3d r, Vector3d v, Vector3d targetPosition, Vector3d targetVelocity, Vector3d gravity, double timeToGo)
        {
            double t = timeToGo;
            Vector3d zem = targetPosition - (r + v * t + gravity * (0.5 * t * t));
            Vector3d zev = targetVelocity - (v + gravity * t);
            return zem * (-12.0 / (t * t * t)) + zev * (6.0 / (t * t));
        }
    }
}
