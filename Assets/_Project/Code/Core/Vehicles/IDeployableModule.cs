namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// An appendage that deploys and stows (solar wings, a high-gain antenna; M6 brief §1, §3): extension is analytic in time,
    /// e(t) = clamp(e₀ ± (t − t₀)/T, 0, 1) (<see cref="DeployableRule"/>), so it is exact at any warp. It works only fully deployed;
    /// above <see cref="LoadLimit"/> while not stowed it is torn off (UX living-vehicle §17.4).
    /// </summary>
    public interface IDeployableModule : IPartModuleDefinition
    {
        /// <summary>Time to go from stowed to deployed (and back), s; 0 for a fixed appendage (always deployed).</summary>
        double DeployTime { get; }

        /// <summary>The largest sensed acceleration it survives while not stowed, m/s² (+∞: no limit).</summary>
        double LoadLimit { get; }
    }
}
