using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Reaction wheels (every command module's <see cref="CommandModuleDefinition.ReactionTorque"/>) and engine gimbals.
    /// A gimbal command g ∈ [−1, 1] about the engine part's X (or Y) axis deflects thrust by g × range; to first order its
    /// torque is r × (T · range · (axis × d)) with r the engine's offset from the centre of mass and d the thrust axis.
    /// The remainder after the wheels is shared over the gimbals by projection onto those torque directions.
    /// </summary>
    public sealed class TorqueActuators : ITorqueActuators
    {
        readonly IPartCatalog _parts;

        public TorqueActuators(IPartCatalog parts)
        {
            _parts = parts;
        }

        public Vector3d AvailableTorque(VehicleState vehicle, in MassProperties massProperties)
        {
            Vector3d wheels = WheelTorque(vehicle);
            double x = wheels.X, y = wheels.Y, z = wheels.Z;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state)
                    {
                        GimbalTorques(part, engine, state, massProperties.CentreOfMass, out Vector3d tx, out Vector3d ty);
                        x += System.Math.Abs(tx.X) + System.Math.Abs(ty.X);
                        y += System.Math.Abs(tx.Y) + System.Math.Abs(ty.Y);
                        z += System.Math.Abs(tx.Z) + System.Math.Abs(ty.Z);
                    }
                }
            }

            return new Vector3d(x, y, z);
        }

        public void Apply(VehicleState vehicle, in MassProperties massProperties, Vector3d torque)
        {
            Vector3d wheels = WheelTorque(vehicle);
            var wheelTorque = new Vector3d(
                MathD.Clamp(torque.X, -wheels.X, wheels.X),
                MathD.Clamp(torque.Y, -wheels.Y, wheels.Y),
                MathD.Clamp(torque.Z, -wheels.Z, wheels.Z));
            vehicle.Forces.Torque += wheelTorque;
            Vector3d remainder = torque - wheelTorque;

            Vector3d com = massProperties.CentreOfMass;
            double authority = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < vehicle.Parts.Count; i++)
                {
                    PartState part = vehicle.Parts[i];
                    PartDefinition definition = _parts.Get(part.DefinitionId);
                    for (int m = 0; m < definition.Modules.Count; m++)
                    {
                        if (!(definition.Modules[m] is EngineModuleDefinition engine) || !(part.Modules[m] is EngineModuleState state))
                        {
                            continue;
                        }

                        GimbalTorques(part, engine, state, com, out Vector3d tx, out Vector3d ty);
                        if (pass == 0)
                        {
                            authority += tx.SqrMagnitude + ty.SqrMagnitude;
                        }
                        else
                        {
                            state.GimbalX = authority > 0 ? MathD.Clamp(Vector3d.Dot(remainder, tx) / authority, -1, 1) : 0;
                            state.GimbalY = authority > 0 ? MathD.Clamp(Vector3d.Dot(remainder, ty) / authority, -1, 1) : 0;
                        }
                    }
                }
            }
        }

        /// <summary>Torque per unit gimbal command about the part's X and Y axes, vehicle frame.</summary>
        static void GimbalTorques(PartState part, EngineModuleDefinition engine, EngineModuleState state, Vector3d com, out Vector3d tx, out Vector3d ty)
        {
            double scale = state.CurrentThrust * engine.GimbalRange;
            if (scale <= 0)
            {
                tx = Vector3d.Zero;
                ty = Vector3d.Zero;
                return;
            }

            Vector3d d = part.Rotation.Rotate(Vector3d.UnitZ);
            Vector3d r = part.Position - com;
            tx = Vector3d.Cross(r, Vector3d.Cross(part.Rotation.Rotate(Vector3d.UnitX), d) * scale);
            ty = Vector3d.Cross(r, Vector3d.Cross(part.Rotation.Rotate(Vector3d.UnitY), d) * scale);
        }

        Vector3d WheelTorque(VehicleState vehicle)
        {
            Vector3d sum = Vector3d.Zero;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartDefinition definition = _parts.Get(vehicle.Parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command)
                    {
                        sum += command.ReactionTorque;
                    }
                }
            }

            return sum;
        }
    }
}
