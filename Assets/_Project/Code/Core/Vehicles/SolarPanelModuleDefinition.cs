using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A solar wing with a one-axis tracker (M6 brief §1): P = S(r)·A·η·sin ψ, ψ the angle between the Sun and the boom
    /// (<see cref="TrackingAxis"/>); nothing unless fully deployed, and nothing in shadow. No degradation, temperature or
    /// self-shadowing; with the bus dead the tracker is taken as frozen at its last (tracked) angle, which on rails — attitude
    /// inertial, the Sun moving ≤ 0.04°/h — is the same (stated simplification).
    /// </summary>
    public sealed class SolarPanelModuleDefinition : IDeployableModule
    {
        /// <param name="area">Cell area, m².</param>
        /// <param name="efficiency">Cells × packing, 0..1 (30 % × 0.85 = 0.255).</param>
        /// <param name="trackingAxis">The boom (tracking) axis, part frame.</param>
        /// <param name="deployTime">Deploy (and retract) time, s.</param>
        /// <param name="loadLimit">Deployed load limit, m/s² (0.5 g); ≤ 0 for none.</param>
        public SolarPanelModuleDefinition(double area, double efficiency, Vector3d trackingAxis, double deployTime, double loadLimit)
        {
            Area = System.Math.Max(0, area);
            Efficiency = MathD.Clamp01(efficiency);
            TrackingAxis = trackingAxis.SqrMagnitude > 0 ? trackingAxis.Normalized : Vector3d.UnitX;
            DeployTime = System.Math.Max(0, deployTime);
            LoadLimit = loadLimit > 0 ? loadLimit : double.PositiveInfinity;
        }

        /// <summary>Cell area, m².</summary>
        public double Area { get; }

        /// <summary>Cell efficiency × packing factor.</summary>
        public double Efficiency { get; }

        /// <summary>The boom axis, part frame (unit).</summary>
        public Vector3d TrackingAxis { get; }

        public double DeployTime { get; }

        public double LoadLimit { get; }

        /// <summary>Output, W, at solar flux <paramref name="flux"/> (W/m²) with sin ψ = <paramref name="sinPsi"/>.</summary>
        public double Output(double flux, double sinPsi) => flux * Area * Efficiency * System.Math.Abs(sinPsi);

        public IPartModuleState CreateState() => new DeployableModuleState(DeployTime > 0 ? DeployTarget.Stowed : DeployTarget.Deployed);
    }
}
