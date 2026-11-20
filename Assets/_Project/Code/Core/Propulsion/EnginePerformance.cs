using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// The engine model's formulas (pure functions, the one home for them). Mass flow is set by the vacuum rating and
    /// does not change with pressure; back-pressure only removes thrust, p·A_e over the nozzle exit area, which does not
    /// change with throttle: F = θ·F_vac − p·A_e with A_e = F_vac·(1 − Isp_sl/Isp_vac) / p_sl (so F = F_vac·Isp_sl/Isp_vac
    /// at full throttle and sea level), clamped at 0; ṁ = F_vac·θ / (Isp_vac·g0).
    /// </summary>
    public static class EnginePerformance
    {
        /// <summary>Thrust, N, at throttle <paramref name="throttle"/> against ambient pressure <paramref name="ambientPressure"/> (Pa); never negative.</summary>
        public static double Thrust(EngineModuleDefinition engine, double throttle, double ambientPressure)
        {
            double vacuum = engine.VacuumThrust * throttle;
            return System.Math.Max(0, vacuum - ambientPressure * ExitArea(engine));
        }

        /// <summary>Effective nozzle exit area, m²: the back-pressure loss at sea level over the sea-level pressure.</summary>
        public static double ExitArea(EngineModuleDefinition engine) =>
            engine.VacuumThrust * (1 - engine.SeaLevelIsp / engine.VacuumIsp) / PhysicalConstants.StandardSeaLevelPressure;

        /// <summary>
        /// The throttle an engine runs at for a command above 0: the command raised to the engine's minimum, capped by its
        /// thrust limit (a limit below the minimum throttle caps at the minimum). The one home of the limiter rule.
        /// </summary>
        public static double LimitedThrottle(EngineModuleDefinition engine, double command, double thrustLimit) =>
            System.Math.Min(MathD.Clamp(command, engine.MinThrottle, 1), System.Math.Max(MathD.Clamp01(thrustLimit), engine.MinThrottle));

        /// <summary>
        /// The engine's thrust direction: the part's +Z deflected by the gimbal commands <paramref name="gimbalX"/>,
        /// <paramref name="gimbalY"/> (each −1..1 of the range) about the part's X and Y axes, in the frame of
        /// <paramref name="partRotation"/>.
        /// </summary>
        public static Vector3d ThrustDirection(QuaternionD partRotation, EngineModuleDefinition engine, double gimbalX, double gimbalY)
        {
            QuaternionD gimbal = QuaternionD.AxisAngle(Vector3d.UnitX, MathD.Clamp(gimbalX, -1, 1) * engine.GimbalRange)
                                 * QuaternionD.AxisAngle(Vector3d.UnitY, MathD.Clamp(gimbalY, -1, 1) * engine.GimbalRange);
            return partRotation.Rotate(gimbal.Rotate(Vector3d.UnitZ));
        }

        /// <summary>
        /// The spool rule, one home: the engine's throttle after one step of <paramref name="dt"/> from <paramref name="current"/>
        /// toward <paramref name="target"/>, moving at 1/<see cref="EngineModuleDefinition.SpoolTime"/> per second (at once when
        /// the spool time is 0).
        /// </summary>
        public static double Spooled(EngineModuleDefinition engine, double current, double target, double dt) =>
            engine.SpoolTime > 0 ? MathD.MoveTowards(current, target, dt / engine.SpoolTime) : target;

        /// <summary>
        /// The share of a step of <paramref name="dt"/> starting at <paramref name="time"/> the engines run before a commanded cut-off
        /// at <paramref name="shutdownTime"/> (NaN for none): 1 without a cut in the step, 0 when the cut is at or before its start,
        /// (shutdownTime − time)/dt in between (brief §B "cut-off within the step").
        /// </summary>
        public static double RunFraction(double shutdownTime, double time, double dt)
        {
            if (double.IsNaN(shutdownTime) || !(dt > 0))
            {
                return 1.0;
            }

            double fraction = (shutdownTime - time) / dt;
            return fraction >= 1.0 ? 1.0 : fraction <= 0.0 ? 0.0 : fraction;
        }

        /// <summary>
        /// The step in which an engine is cut <paramref name="fraction"/> of the way through a step of <paramref name="dt"/> (brief §B
        /// "cut-off within the step"), one home for Propulsion and the cut-off forecast: it runs at <paramref name="running"/> until
        /// the cut, then spools down at 1/T_spool, so the step's mean throttle is (f·θ·dt + ∫ramp)/dt and it ends the step at
        /// <paramref name="end"/> = max(0, θ − (1 − f)·dt/T_spool) — the whole spool-down shifts with the cut instant. Without spool
        /// it simply runs f of the step.
        /// </summary>
        public static double CutStepMeanThrottle(EngineModuleDefinition engine, double running, double fraction, double dt, out double end)
        {
            double f = MathD.Clamp01(fraction);
            if (!(engine.SpoolTime > 0))
            {
                end = 0;
                return f * running;
            }

            double ramp = (1 - f) * dt;
            double drop = ramp / engine.SpoolTime;
            if (running >= drop)
            {
                end = running - drop;
                return (f * running * dt + 0.5 * (running + end) * ramp) / dt;
            }

            end = 0;
            return (f * running * dt + 0.5 * running * running * engine.SpoolTime) / dt;
        }

        /// <summary>Propellant mass flow, kg/s, at throttle <paramref name="throttle"/>.</summary>
        public static double MassFlow(EngineModuleDefinition engine, double throttle) =>
            engine.VacuumThrust * throttle / (engine.VacuumIsp * PhysicalConstants.StandardGravity);
    }
}
