using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>A command module (authoring form): reaction-wheel torque per axis, N·m, crew seats and control priority.</summary>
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
}
