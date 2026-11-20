using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Writes a reference case's external forces onto a detached vehicle (identity attitude: vehicle frame = BCI axes) as
    /// the force phases would: the records for step <paramref name="step"/>, their sum as the net force, their moment about
    /// the centre of mass as the torque, and the gravity sample (pure function).
    /// </summary>
    public static class CaseForces
    {
        public static void Write(VehicleState vehicle, IReadOnlyList<PartForceRecord> records, Vector3d centreOfMass, Vector3d gravity, long step)
        {
            ForceAccumulator forces = vehicle.Forces;
            forces.Clear();
            forces.Parts.Restart(step);
            Vector3d force = Vector3d.Zero, torque = Vector3d.Zero;
            for (int k = 0; k < records.Count; k++)
            {
                PartForceRecord record = records[k];
                forces.Parts.Add(step, record);
                force += record.Force;
                torque += Vector3d.Cross(record.Point - centreOfMass, record.Force);
            }

            forces.Force = force;
            forces.Torque = torque;
            forces.GravityAcceleration = gravity;
        }
    }
}
