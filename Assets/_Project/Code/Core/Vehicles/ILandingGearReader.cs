namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home of the landing-leg questions (rules §7: category checks behind one query): which parts are legs, and how
    /// far each is deployed at a given time. Contact, read-outs and the leg views ask here. Allocation-free.
    /// </summary>
    public interface ILandingGearReader
    {
        /// <summary>The part's leg module and its state, if the part is a landing leg.</summary>
        bool TryGetLeg(IPartReader part, out LandingLegModuleDefinition leg, out ILandingLegModuleReader state);

        /// <summary>
        /// The leg's extension at <paramref name="time"/>: from the saved extension at <see cref="ILandingLegModuleReader.ChangedAt"/>
        /// toward the target at 1/<see cref="LandingLegModuleDefinition.DeployTime"/> per second, clamped to [0, 1].
        /// </summary>
        double Extension(LandingLegModuleDefinition leg, ILandingLegModuleReader state, double time);

        /// <summary>Is the leg fully deployed at <paramref name="time"/> (the only state in which its pad takes load)?</summary>
        bool IsDown(LandingLegModuleDefinition leg, ILandingLegModuleReader state, double time);
    }
}
