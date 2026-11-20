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

        /// <summary>Propellant mass flow, kg/s, at throttle <paramref name="throttle"/>.</summary>
        public static double MassFlow(EngineModuleDefinition engine, double throttle) =>
            engine.VacuumThrust * throttle / (engine.VacuumIsp * PhysicalConstants.StandardGravity);
    }
}
