using System;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// One end of a part's bounding cylinder as the flow sees it when that end is windward (immutable data; part of
    /// <see cref="AeroCoefficients"/>): the axial-force coefficient on its exposed face, the nose the section grows over,
    /// where the slender-body normal force of that growth acts, and — for a spherical-segment heat shield — where the
    /// shield's resultant acts.
    /// </summary>
    public sealed class AeroEnd
    {
        /// <param name="faceDrag">C_d(Mach) (axial-force coefficient) on the exposed windward face.</param>
        /// <param name="noseLength">Length over which the section grows from the tip to the full section, calibres (diameters of the part); 0 for a flat face.</param>
        /// <param name="noseCentreOfPressure">Where the nose's slender-body normal force acts, as a fraction of the nose length from its tip (shape data, Barrowman 1967).</param>
        /// <param name="shieldSphereDepth">
        /// 0 for an ordinary end. For a spherical-segment heat shield: the sphere's radius in calibres — its centre lies this
        /// far behind the face on the axis, and the shield's resultant acts through it (<see cref="AeroCoefficients"/>).
        /// </param>
        /// <param name="shieldWakeAngle">
        /// For a heat shield: the total angle of attack up to which its wake covers the parts behind it, rad (0 for an ordinary end).
        /// </param>
        public AeroEnd(MachTable faceDrag, double noseLength = 0, double noseCentreOfPressure = AeroCoefficients.ConeCentreOfPressure, double shieldSphereDepth = 0,
            double shieldWakeAngle = 0)
        {
            if (!(shieldWakeAngle >= 0 && shieldWakeAngle < 0.5 * System.Math.PI) || (shieldWakeAngle > 0 && !(shieldSphereDepth > 0)))
            {
                throw new ArgumentOutOfRangeException(nameof(shieldWakeAngle), "A wake angle (0..90°) belongs to a heat shield.");
            }

            ShieldWakeAngle = shieldWakeAngle;
            FaceDrag = faceDrag ?? throw new ArgumentNullException(nameof(faceDrag));
            if (!(noseLength >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(noseLength), "Nose lengths are non-negative.");
            }

            if (!(noseCentreOfPressure >= 0 && noseCentreOfPressure <= 1))
            {
                throw new ArgumentOutOfRangeException(nameof(noseCentreOfPressure), "The nose's centre of pressure lies on the nose (0..1 of its length).");
            }

            if (!(shieldSphereDepth == 0 || shieldSphereDepth > 0.5))
            {
                throw new ArgumentOutOfRangeException(nameof(shieldSphereDepth), "A heat shield's sphere is wider than the part (radius > 0.5 calibres), or 0.");
            }

            NoseLength = noseLength;
            NoseCentreOfPressure = noseCentreOfPressure;
            ShieldSphereDepth = shieldSphereDepth;
            if (shieldSphereDepth > 0)
            {
                // Newtonian pressure on a spherical cap of half-angle θc (sin θc = r / R): integrating C_p = 2 cos²η over the
                // cap gives C_A ∝ 2cos²α·I₁ + sin²α·I₂ and C_N ∝ 4 sinα cosα·I₂ with I₁ = (1 − cos⁴θc)/4, I₂ = sin⁴θc/4;
                // the normal force per axial force at small α is therefore sin α cos α · I₂/I₁.
                double sin = 0.5 / shieldSphereDepth;
                double cos2 = 1 - sin * sin;
                ShieldNormalRatio = (sin * sin * sin * sin) / (1 - cos2 * cos2);
            }
        }

        /// <summary>C_d(Mach) of the face when it is windward, on its exposed area.</summary>
        public MachTable FaceDrag { get; }

        /// <summary>Length over which the section grows from the tip to the full section, calibres; 0 for a flat face.</summary>
        public double NoseLength { get; }

        /// <summary>The nose's slender-body centre of pressure, as a fraction of <see cref="NoseLength"/> from the tip.</summary>
        public double NoseCentreOfPressure { get; }

        /// <summary>A heat shield's sphere radius, calibres (its centre this far behind the face); 0 for an ordinary end.</summary>
        public double ShieldSphereDepth { get; }

        /// <summary>The total angle of attack up to which a heat shield's wake covers the parts behind it, rad; 0 otherwise.</summary>
        public double ShieldWakeAngle { get; }

        /// <summary>
        /// A heat shield's nose (sphere) radius on a part of radius <paramref name="partRadius"/>, m: <see cref="ShieldSphereDepth"/>
        /// × the diameter (the one home of R_n for the stagnation heating, M5 brief §E); 0 for an ordinary end.
        /// </summary>
        public double ShieldNoseRadius(double partRadius) => ShieldSphereDepth * 2 * partRadius;

        /// <summary>A heat shield's Newtonian I₂/I₁ (normal force = axial coefficient × I₂/I₁ × q·A·sin α cos α); 0 otherwise.</summary>
        public double ShieldNormalRatio { get; }
    }
}
