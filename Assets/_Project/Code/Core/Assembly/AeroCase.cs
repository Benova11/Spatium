namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A reference flight condition for the aerodynamic model: Mach, angle of attack (rad, in the vehicle's X–Z plane) and
    /// dynamic pressure (Pa). The air's static pressure follows as p = 2q / (γ M²) with γ = 1.4; the forces of the per-part
    /// model depend on q, M and α only.
    /// </summary>
    public readonly struct AeroCase
    {
        public AeroCase(double mach, double angleOfAttack, double dynamicPressure)
        {
            Mach = mach;
            AngleOfAttack = angleOfAttack;
            DynamicPressure = dynamicPressure;
        }

        public double Mach { get; }
        /// <summary>rad.</summary>
        public double AngleOfAttack { get; }
        /// <summary>Pa.</summary>
        public double DynamicPressure { get; }
    }
}
