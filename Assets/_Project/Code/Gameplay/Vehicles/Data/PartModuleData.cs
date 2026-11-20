using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// Authoring form of one part module. Each kind maps itself to its Core definition, so a new module kind
    /// is a new data class — no switch anywhere (rules §7). SI units; angles in degrees where named so.
    /// </summary>
    [Serializable]
    public abstract class PartModuleData
    {
        public abstract IPartModuleDefinition ToDefinition();
    }

    [Serializable]
    public sealed class PropellantRatioData
    {
        public string resource;
        public double massFraction;
    }

    [Serializable]
    public sealed class EngineModuleData : PartModuleData
    {
        public double vacuumThrust;
        public double vacuumIsp;
        public double seaLevelIsp;
        public double minThrottle = 0.4;
        public List<PropellantRatioData> propellants = new List<PropellantRatioData>();
        public double gimbalRangeDegrees = 5;
        public int restarts = -1;
        public double spoolTime = 1.5;

        public override IPartModuleDefinition ToDefinition()
        {
            var ratios = new List<PropellantRatio>(propellants.Count);
            for (int i = 0; i < propellants.Count; i++)
            {
                ratios.Add(new PropellantRatio(new ResourceId(propellants[i].resource), propellants[i].massFraction));
            }

            return new EngineModuleDefinition(vacuumThrust, vacuumIsp, seaLevelIsp, minThrottle, ratios,
                gimbalRangeDegrees * MathD.DegreesToRadians, restarts, spoolTime);
        }
    }

    [Serializable]
    public sealed class TankModuleData : PartModuleData
    {
        public string resource;
        public double capacity;

        public override IPartModuleDefinition ToDefinition() => new TankModuleDefinition(new ResourceId(resource), capacity);
    }

    [Serializable]
    public sealed class DecouplerModuleData : PartModuleData
    {
        public double ejectionImpulse;
        public bool staysWithParent;

        public override IPartModuleDefinition ToDefinition() =>
            new DecouplerModuleDefinition(ejectionImpulse, staysWithParent ? DecouplerSide.Parent : DecouplerSide.Child);
    }

    [Serializable]
    public sealed class CommandModuleData : PartModuleData
    {
        public double torquePitch;
        public double torqueYaw;
        public double torqueRoll;
        public int crewSeats;
        public int controlPriority;

        public override IPartModuleDefinition ToDefinition() =>
            new CommandModuleDefinition(new Vector3d(torquePitch, torqueYaw, torqueRoll), crewSeats, controlPriority);
    }

    [Serializable]
    public sealed class LaunchClampModuleData : PartModuleData
    {
        public override IPartModuleDefinition ToDefinition() => new LaunchClampModuleDefinition();
    }
}
