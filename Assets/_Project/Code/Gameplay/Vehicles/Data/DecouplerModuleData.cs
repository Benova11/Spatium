using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>A decoupler module (authoring form): ejection impulse, N·s, and which side keeps the decoupler.</summary>
    [Serializable]
    public sealed class DecouplerModuleData : PartModuleData
    {
        public double ejectionImpulse;
        public bool staysWithParent;

        public override IPartModuleDefinition ToDefinition() =>
            new DecouplerModuleDefinition(ejectionImpulse, staysWithParent ? DecouplerSide.Parent : DecouplerSide.Child);
    }
}
