using Spatium.Core.Contact;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <inheritdoc cref="ILegPoses"/>
    /// <remarks>Deployment from <see cref="ILandingGearReader.Extension"/>; compression from the last step's loaded contact points.</remarks>
    public sealed class LegPoses : ILegPoses
    {
        readonly ILandingGearReader _gear;
        readonly ITouchdownReader _contact;

        public LegPoses(ILandingGearReader gear, ITouchdownReader contact)
        {
            _gear = gear;
            _contact = contact;
        }

        public bool TryGet(IVehicleReader vehicle, IPartReader part, double time, out float deployment, out float compression)
        {
            compression = 0f;
            if (!_gear.TryGetLeg(part, out LandingLegModuleDefinition leg, out ILandingLegModuleReader state))
            {
                deployment = 0f;
                return false;
            }

            deployment = (float)_gear.Extension(leg, state, time);
            if (_contact.TryGetContact(vehicle.Id, out IGroundContactReader contact))
            {
                for (int i = 0; i < contact.Count; i++)
                {
                    ContactPointLoad point = contact[i];
                    if (point.PartInstanceId == part.InstanceId && point.Element == ContactElement.Leg)
                    {
                        compression = (float)point.Compression;
                        break;
                    }
                }
            }

            return true;
        }
    }
}
