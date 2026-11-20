using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The aerodynamic forces of a reference flow on a detached vehicle, computed by the flight's own aerodynamics phase:
    /// nose first, the air arriving at the case's angle of attack in the vehicle's X–Z plane (air-relative velocity
    /// V·(sin α, 0, cos α), vehicle frame), no rotation, powered (an engine plume fills the base). The records depend only on
    /// the placements, so they are cached per geometry version.
    /// </summary>
    public interface IReferenceAerodynamics
    {
        /// <summary>
        /// The per-part aerodynamic force records (vehicle frame; force and point of application) of <paramref name="flow"/>
        /// on <paramref name="vehicle"/>, whose placements are those of <paramref name="geometryVersion"/>. Leaves the vehicle's forces cleared.
        /// </summary>
        IReadOnlyList<PartForceRecord> Forces(VehicleState vehicle, AeroCase flow, int geometryVersion);
    }
}
