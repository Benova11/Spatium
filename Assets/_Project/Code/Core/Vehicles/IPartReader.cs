using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>Read-only view of one part instance.</summary>
    public interface IPartReader
    {
        /// <summary>Stable instance id within the vehicle (from the blueprint; kept across separation).</summary>
        int InstanceId { get; }

        /// <summary>The <see cref="PartDefinition"/> id.</summary>
        string DefinitionId { get; }

        /// <summary>The parent part's instance id; −1 for the root.</summary>
        int ParentInstanceId { get; }

        /// <summary>Part origin in the vehicle frame, m.</summary>
        Vector3d Position { get; }

        /// <summary>Part → vehicle rotation.</summary>
        QuaternionD Rotation { get; }

        /// <summary>
        /// The part's lumped temperature, K (<c>Thermal.ThermalPhase</c>); 0 until the thermal phase first meets it. Read-only here: what a
        /// hot part looks like is presentation's (its incandescence during entry).
        /// </summary>
        double Temperature { get; }

        /// <summary>Module states, parallel to the definition's modules.</summary>
        IReadOnlyList<IPartModuleReader> Modules { get; }
    }
}
