using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// The reference <see cref="IHeatShieldWake"/>. A heat shield is <b>active</b> when its end (<see cref="AeroEnd.ShieldWakeAngle"/>
    /// &gt; 0) is the windward one — the face the flow meets, by which way the part faces, as <c>AerodynamicsPhase</c> picks it —
    /// with exposed area left by <see cref="IStackShadowing"/> (a stage still attached in front of it covers it: no wake), and the
    /// total angle of attack, between the vehicle axis and the air-relative velocity, is at most its wake angle (40°, M5 brief
    /// §E). Its wake covers every other part behind it in the flow whose disc lies within the shield's disc (allowing
    /// <see cref="RadiusAllowance"/>: the capsule's measured 1.276 m backshell on its 1.25 m shield). Stated simplifications: the
    /// wake is a cylinder of the shield's radius, not a cone; at most one shield (the first in part order) is active.
    /// Allocation-free.
    /// </summary>
    public sealed class HeatShieldWake : IHeatShieldWake
    {
        /// <summary>How much wider than the shield (fraction of its radius) a part in its wake may be: art-measured radii (5 %).</summary>
        public const double RadiusAllowance = 0.05;

        readonly IPartCatalog _parts;

        public HeatShieldWake(IPartCatalog parts)
        {
            _parts = parts;
        }

        public int Compute(VehicleState vehicle, PartExposure[] exposures, Vector3d air, bool[] inWake)
        {
            int n = vehicle.Parts.Count;
            if (inWake == null || inWake.Length < n || exposures == null || exposures.Length < n)
            {
                throw new ArgumentException("The buffers must hold every part.");
            }

            Array.Clear(inWake, 0, n);
            double speed = air.Magnitude;
            if (!(speed > 0))
            {
                return -1;
            }

            bool noseFirst = air.Z >= 0;
            double totalAngle = System.Math.Acos(MathD.Clamp(System.Math.Abs(air.Z) / speed, 0, 1));
            int shield = -1;
            for (int i = 0; i < n && shield < 0; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                bool facesUp = part.Rotation.Rotate(Vector3d.UnitZ).Z >= 0;
                AeroEnd end = noseFirst == facesUp ? definition.Aero.Top : definition.Aero.Bottom;
                double windward = noseFirst ? exposures[i].UpperArea : exposures[i].LowerArea;
                if (end.ShieldWakeAngle > 0 && windward > 0 && totalAngle <= end.ShieldWakeAngle)
                {
                    shield = i;
                }
            }

            if (shield < 0)
            {
                return -1;
            }

            PartState shieldPart = vehicle.Parts[shield];
            double reach = _parts.Get(shieldPart.DefinitionId).Radius * (1 + RadiusAllowance);
            for (int j = 0; j < n; j++)
            {
                if (j == shield)
                {
                    continue;
                }

                PartState part = vehicle.Parts[j];
                double dz = part.Position.Z - shieldPart.Position.Z;
                bool behind = noseFirst ? dz < 0 : dz > 0;
                double dx = part.Position.X - shieldPart.Position.X, dy = part.Position.Y - shieldPart.Position.Y;
                inWake[j] = behind && System.Math.Sqrt(dx * dx + dy * dy) + _parts.Get(part.DefinitionId).StackRadius <= reach;
            }

            return shield;
        }
    }
}
