using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>Whether a vehicle's heat shield meets the air (UX return-and-entry §8.2 "the heat shield is covered").</summary>
    public enum ShieldCoverState
    {
        /// <summary>No heat shield aboard.</summary>
        NoShield,

        /// <summary>A shield whose face is behind another part (the return stage still attached).</summary>
        Covered,

        /// <summary>A shield face meets the air.</summary>
        Uncovered,
    }

    /// <summary>
    /// The one home of "is the heat shield covered" (the parachutes' automatic arming, the entry column's stage-attached warning): a part
    /// with a shield end whose face has exposed area (<see cref="IStackShadowing"/>: nothing attached in front of it). Pure.
    /// </summary>
    public static class ShieldCover
    {
        public static ShieldCoverState Read(VehicleState vehicle, IPartCatalog parts, IStackShadowing shadowing)
        {
            PartExposure[] exposures = null;
            ShieldCoverState state = ShieldCoverState.NoShield;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = parts.Get(part.DefinitionId);
                bool shieldBelow = definition.Aero.Bottom.ShieldSphereDepth > 0;
                if (!shieldBelow && !(definition.Aero.Top.ShieldSphereDepth > 0))
                {
                    continue;
                }

                exposures = exposures ?? shadowing.Exposure(vehicle);
                bool facesUp = part.Rotation.Rotate(Vector3d.UnitZ).Z >= 0;
                double area = shieldBelow == facesUp ? exposures[i].LowerArea : exposures[i].UpperArea;
                if (area > 0)
                {
                    return ShieldCoverState.Uncovered;
                }

                state = ShieldCoverState.Covered;
            }

            return state;
        }
    }

    /// <summary>The shield-cover read-out for the HUD (a pure query over the current state).</summary>
    public interface IShieldCoverReadout
    {
        /// <summary><see cref="ShieldCoverState.NoShield"/> also when no such vehicle exists.</summary>
        ShieldCoverState Read(VehicleId vehicle);
    }

    /// <summary>The reference <see cref="IShieldCoverReadout"/>.</summary>
    public sealed class ShieldCoverReadout : IShieldCoverReadout
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IStackShadowing _shadowing;

        public ShieldCoverReadout(UniverseState universe, IPartCatalog parts, IStackShadowing shadowing)
        {
            _universe = universe;
            _parts = parts;
            _shadowing = shadowing;
        }

        public ShieldCoverState Read(VehicleId vehicle) =>
            _universe.TryGetVehicle(vehicle, out VehicleState state) ? ShieldCover.Read(state, _parts, _shadowing) : ShieldCoverState.NoShield;
    }
}
