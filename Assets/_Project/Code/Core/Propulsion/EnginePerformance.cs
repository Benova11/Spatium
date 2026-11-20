using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// The engine model's formulas (pure functions, the one home for them). Mass flow is set by the vacuum rating and
    /// does not change with pressure; back-pressure only removes thrust:
    /// F = F_vac·θ − F_vac·(1 − Isp_sl/Isp_vac)·θ·(p / p_sl), ṁ = F_vac·θ / (Isp_vac·g0).
    /// </summary>
    public static class EnginePerformance
    {
        /// <summary>Thrust, N, at throttle <paramref name="throttle"/> against ambient pressure <paramref name="ambientPressure"/> (Pa); never negative.</summary>
        public static double Thrust(EngineModuleDefinition engine, double throttle, double ambientPressure)
        {
            double vacuum = engine.VacuumThrust * throttle;
            double loss = engine.VacuumThrust * (1 - engine.SeaLevelIsp / engine.VacuumIsp) * throttle
                          * (ambientPressure / PhysicalConstants.StandardSeaLevelPressure);
            return System.Math.Max(0, vacuum - loss);
        }

        /// <summary>Propellant mass flow, kg/s, at throttle <paramref name="throttle"/>.</summary>
        public static double MassFlow(EngineModuleDefinition engine, double throttle) =>
            engine.VacuumThrust * throttle / (engine.VacuumIsp * PhysicalConstants.StandardGravity);
    }
}
