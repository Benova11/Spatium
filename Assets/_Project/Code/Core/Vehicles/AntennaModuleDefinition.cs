using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A transceiver's antenna (M6 brief §3): carrier <see cref="Frequency"/>, RF power <see cref="TransmitPower"/>, a dish of
    /// <see cref="ApertureDiameter"/> at <see cref="ApertureEfficiency"/> (gain η(πD/λ)²; 0 m is an omni, 0 dBi) with a field of regard of
    /// half-angle <see cref="FieldOfRegard"/> about <see cref="MountNormal"/> (part frame; π: all round). Its DC draw is the part's load
    /// entry (one home: <see cref="ElectricalLoadModuleDefinition"/>). A dish with a deploy time starts stowed; an omni is fixed. No body
    /// blockage and no lock-on delay (stated simplifications; brief cut order 3).
    /// </summary>
    public sealed class AntennaModuleDefinition : IDeployableModule
    {
        public AntennaModuleDefinition(double frequency, double transmitPower, double apertureDiameter, double apertureEfficiency, double fieldOfRegard,
            Vector3d mountNormal, double deployTime, double loadLimit)
        {
            Frequency = frequency;
            TransmitPower = System.Math.Max(0, transmitPower);
            ApertureDiameter = System.Math.Max(0, apertureDiameter);
            ApertureEfficiency = MathD.Clamp01(apertureEfficiency);
            FieldOfRegard = MathD.Clamp(fieldOfRegard, 0, System.Math.PI);
            MountNormal = mountNormal.SqrMagnitude > 0 ? mountNormal.Normalized : Vector3d.UnitX;
            DeployTime = System.Math.Max(0, deployTime);
            LoadLimit = loadLimit > 0 ? loadLimit : double.PositiveInfinity;
        }

        /// <summary>Carrier frequency, Hz.</summary>
        public double Frequency { get; }

        /// <summary>RF transmit power, W.</summary>
        public double TransmitPower { get; }

        /// <summary>Dish diameter, m (0: omni).</summary>
        public double ApertureDiameter { get; }

        /// <summary>Aperture efficiency, 0..1.</summary>
        public double ApertureEfficiency { get; }

        /// <summary>Half-angle of the field of regard about the mount normal, rad.</summary>
        public double FieldOfRegard { get; }

        /// <summary>The mount normal, part frame (unit).</summary>
        public Vector3d MountNormal { get; }

        public double DeployTime { get; }

        public double LoadLimit { get; }

        /// <summary>The antenna's gain, dBi.</summary>
        public double Gain => Comms.LinkBudget.ApertureGain(ApertureDiameter, ApertureEfficiency, Frequency);

        public IPartModuleState CreateState() => new DeployableModuleState(DeployTime > 0 ? DeployTarget.Stowed : DeployTarget.Deployed);
    }
}
