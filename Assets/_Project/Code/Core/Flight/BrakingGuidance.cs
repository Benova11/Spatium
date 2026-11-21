using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IBrakingGuidance"/>: BRAKING (PDI → high gate) flown at a constant throttle with powered explicit
    /// guidance's linear-tangent steering, the fuel-optimal law for a constant-thrust burn to a terminal altitude and velocity with
    /// the downrange free (Bryson &amp; Ho, "Applied Optimal Control" §2.7; the steering core is <see cref="IPoweredGuidance"/>, UPFG:
    /// Brand, Brown &amp; Higgins 1973, NTRS 19740004402; McHenry et al., J. Astronaut. Sci. 27(1), 1979). The phase structure is
    /// Apollo's (Klumpp, "Apollo Lunar Descent Guidance", Automatica 10(2), 1974, and MIT CSDL R-695, 1971): P63 brakes at a
    /// fixed throttle near the maximum, with a throttle margin for dispersions, and hands the high gate to the approach (P64).
    /// <list type="bullet">
    /// <item><b>Target</b>: the gate's radius |r_gate|, its plane (the body's centre, the gate and the approach direction:
    /// î_h = r̂_gate × î_downrange) and its inertial velocity in (up, downrange, normal) components — surface-relative 50 m/s level and
    /// −30 m/s vertical plus the body's rotation ω × r. No g-limit.</item>
    /// <item><b>Downrange</b> is left free by the steering (UPFG standard mode: the r_go component along î_z is set so that
    /// λ·r_go = S). It is met instead by when the burn starts (PDI: the first instant the predicted cut-off point reaches the gate at
    /// the braking throttle, <see cref="Miss"/> ≤ 0) and by a throttle trim in flight: the braking distance at constant thrust is
    /// D ≈ (v₀² − v_f²)/(2a) ∝ 1/θ, so θ' = θ·D/(D + miss) is a Newton step on the miss (<see cref="TrimmedThrottle"/>).</item>
    /// <item>Why not the ZEM/ZEV (E-guidance) law to the gate: it is the minimum-∫|a|² control, linear in time; flown on a fixed
    /// arrival its thrust falls from 0.90 to ≈ 0.55 of full as the mass drops and it climbs ≈ 4 km first — 1,847 m/s against
    /// ≈ 1,640 ideal (as-built S4 T4). Minimum ∫|a| at a thrust limit with a free arrival time is full-thrust throughout.</item>
    /// </list>
    /// Allocation-free; one thread.
    /// </summary>
    public sealed class BrakingGuidance : IBrakingGuidance
    {
        readonly IPoweredGuidance _guidance;
        readonly IBodyCatalog _bodies;
        readonly BrakingGuidanceSettings _settings;
        readonly BurnStage[] _stages = new BurnStage[1];

        public BrakingGuidance(IPoweredGuidance guidance, IBodyCatalog bodies, DescentSettings settings)
        {
            _guidance = guidance;
            _bodies = bodies;
            _settings = settings.Braking;
        }

        public PoweredGuidanceMemory Solve(in PoweredGuidanceMemory warm, in NavigationState navigation, in BrakingGate gate, in BurnStage stage)
        {
            _stages[0] = stage;
            PoweredTarget target = Target(in navigation, in gate);
            PoweredGuidanceMemory memory = warm.Status == PoweredGuidanceStatus.Active && warm.TimeToGo > 0
                ? _guidance.Cycle(in warm, in navigation, in target, _stages, 1)
                : _guidance.Start(in navigation, in target, _stages, 1, 0);
            for (int i = 1; i < _settings.SolveCycles && memory.ConvergedCycles < _settings.ConvergedCycles; i++)
            {
                memory = _guidance.Cycle(in memory, in navigation, in target, _stages, 1);
            }

            // A solution at one state never freezes: the burn has not started.
            memory.Status = memory.Status == PoweredGuidanceStatus.Frozen ? PoweredGuidanceStatus.Active : memory.Status;
            memory.HasConverged = memory.ConvergedCycles >= _settings.ConvergedCycles;
            return memory;
        }

        public PoweredGuidanceMemory Cycle(in PoweredGuidanceMemory memory, in NavigationState navigation, in BrakingGate gate, in BurnStage stage)
        {
            if (memory.Status == PoweredGuidanceStatus.Frozen)
            {
                return _guidance.Sense(in memory, in navigation);
            }

            _stages[0] = stage;
            PoweredTarget target = Target(in navigation, in gate);
            PoweredGuidanceMemory next = _guidance.Cycle(in memory, in navigation, in target, _stages, 1);
            // Re-checked every cycle: converged now, or converged before and still a usable solution (a cycle or two of the corrector's
            // own test failing in flight does not drop the steering) — never a non-finite or negative time-to-go.
            next.HasConverged = IsUsable(in next) && (_guidance.IsConverged(in next, in target) || memory.HasConverged);
            return next;
        }

        public bool IsConverged(in PoweredGuidanceMemory memory) =>
            memory.HasConverged || memory.Status == PoweredGuidanceStatus.Frozen;

        public bool IsUsable(in PoweredGuidanceMemory memory) =>
            memory.TimeToGo >= 0 && !double.IsInfinity(memory.TimeToGo) && IsFinite(memory.Lambda) && IsFinite(memory.LambdaRate);

        static bool IsFinite(Vector3d v) => !double.IsNaN(v.X + v.Y + v.Z) && !double.IsInfinity(v.X + v.Y + v.Z);

        public Vector3d Steering(in PoweredGuidanceMemory memory, double time) => _guidance.Steering(in memory, time);

        public double Miss(in PoweredGuidanceMemory memory, in BrakingGate gate) =>
            gate.Position.Magnitude * Arc(memory.DesiredPosition, gate.Position, in gate);

        public double TrimmedThrottle(double throttle, double miss, in PoweredGuidanceMemory memory, in NavigationState navigation, in BrakingGate gate)
        {
            double left = gate.Position.Magnitude * Arc(navigation.Position, memory.DesiredPosition, in gate);
            if (!(left > 0))
            {
                return throttle;
            }

            double stretched = left + miss;
            return stretched > 0 ? throttle * left / stretched : double.PositiveInfinity;
        }

        /// <summary>The angle from <paramref name="from"/> to <paramref name="to"/> about the approach plane's normal (+ = downrange), rad, in (−π, π].</summary>
        static double Arc(Vector3d from, Vector3d to, in BrakingGate gate)
        {
            Vector3d normal = Vector3d.Cross(gate.Position, gate.Downrange);
            return System.Math.Atan2(Vector3d.Dot(Vector3d.Cross(from, to), normal.Normalized), Vector3d.Dot(from, to));
        }

        PoweredTarget Target(in NavigationState navigation, in BrakingGate gate)
        {
            double mu = _bodies.Get(navigation.Body).GravitationalParameter;
            double radius = gate.Position.Magnitude;
            Vector3d up = gate.Position / radius;
            Vector3d normal = Vector3d.Cross(up, gate.Downrange).Normalized;
            Vector3d downrange = Vector3d.Cross(normal, up);
            return new PoweredTarget(radius, mu, InsertionMode.Direct, radius, double.PositiveInfinity, _settings.ConvergenceTolerance,
                    _settings.ConvergedCycles, _settings.FreezeTime, _settings.Tuning)
                .InPlane(normal)
                .WithCutOffVelocity(Vector3d.Dot(gate.Velocity, up), Vector3d.Dot(gate.Velocity, downrange), Vector3d.Dot(gate.Velocity, normal));
        }
    }
}
