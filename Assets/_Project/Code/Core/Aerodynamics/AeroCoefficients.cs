using System;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// A part's aerodynamic data (immutable; spec §5, design §8 — a per-part reference-area model, no CFD). The part is its
    /// bounding cylinder; <c>AerodynamicsPhase</c> applies, on the areas <c>StackShadowing</c> leaves exposed:
    /// <list type="bullet">
    /// <item>pressure drag on the windward end face: <see cref="Top"/> (the +Z end, flying nose-first) or
    /// <see cref="Bottom"/> (the −Z end, flying tail-first), each a C_d(Mach) on that face's exposed area
    /// (<see cref="AeroEnd.FaceDrag"/>);</item>
    /// <item>base drag <see cref="BaseDrag"/> C_d(Mach) on the exposed leeward end face, unless an engine on the part, or
    /// hanging from it, fires its plume through that base;</item>
    /// <item>skin friction <see cref="SkinFrictionAt"/> × the exposed wetted side area 2πrL;</item>
    /// <item>cross-flow normal force <see cref="NormalForce"/> (η·C_dc) on the exposed side (planform) area 2rL;</item>
    /// <item>slender-body normal force (slope <see cref="NormalForceSlope"/>) on the windward end's exposed area (where the
    /// stack's cross-section grows in the flow direction), acting at the end's nose centre of pressure
    /// (<see cref="AeroEnd.NoseLength"/>, <see cref="AeroEnd.NoseCentreOfPressure"/>);</item>
    /// <item>for a heat-shield end (<see cref="AeroEnd.ShieldSphereDepth"/> &gt; 0), the Newtonian normal force of the
    /// spherical segment, through the sphere's centre.</item>
    /// </list>
    /// The presets are starting data by shape; content picks one (<c>AeroShapeTable</c>) or a part-specific one is built
    /// (<see cref="ConicalTransition"/>). Sources: Hoerner, <i>Fluid-Dynamic Drag</i> ch. 3/16 and 18 (flat-faced and ogive
    /// forebodies, base pressure); Barrowman 1967 (nose and frustum centres of pressure); Allen &amp; Perkins NACA TR 1048
    /// and Jorgensen NASA TR R-474 (cross-flow); Niskanen 2009 (skin friction).
    /// </summary>
    public sealed class AeroCoefficients
    {
        static readonly double[] FaceMach = { 0.0, 0.6, 0.9, 1.1, 1.5, 2.0, 3.0, 5.0 };

        /// <summary>A flat end face: ≈ 0.8 subsonic (a flat-faced cylinder forebody), rising to ≈ 1.6–1.7 supersonic (near the stagnation pressure coefficient).</summary>
        public static readonly MachTable FlatFace = new MachTable(FaceMach, new[] { 0.80, 0.85, 1.00, 1.35, 1.55, 1.60, 1.65, 1.70 });

        /// <summary>
        /// A tangent-ogive nose (fineness ≈ 1.5), pressure drag only (skin friction is counted on the side): 0.04 subsonic
        /// to Mach 0.6, a smooth transonic rise to 0.36 at Mach 1.1, 0.25 at Mach 2, falling to 0.17 by Mach 5 (Hoerner ch. 16;
        /// uncertain ±25 %).
        /// </summary>
        public static readonly MachTable OgiveFace = new MachTable(
            new[] { 0.0, 0.6, 0.8, 0.95, 1.1, 1.3, 1.5, 2.0, 3.0, 5.0 }, new[] { 0.04, 0.04, 0.06, 0.20, 0.36, 0.34, 0.31, 0.25, 0.20, 0.17 });

        /// <summary>A blunt capsule nose (a cone-capsule apex flying apex-first): 0.5 subsonic, ≈ 0.95 supersonic.</summary>
        public static readonly MachTable BluntFace = new MachTable(FaceMach, new[] { 0.50, 0.52, 0.65, 0.90, 0.95, 0.92, 0.88, 0.85 });

        /// <summary>
        /// A spherical-segment heat shield flying shield-first: axial-force coefficient ≈ 1.0 subsonic, rising through the
        /// transonic to ≈ 1.45 at Mach 1.5, 1.55 hypersonic from Mach 5 (M5 brief finding 4: the Newtonian 1.68 of this cap at
        /// C_p,max 1.84, less real-gas and shoulder effects, so that C_D at the 20° trim is C_A·cos²α·(cos α + k·tan α·sin α) =
        /// 0.840·C_A ≈ 1.30 and the as-built capsule's ballistic coefficient ≈ 610 kg/m², the reference mission's 611; reference
        /// catalogue #22 for the low-speed shape; uncertain ±10 %).
        /// </summary>
        public static readonly MachTable HeatShieldFace = new MachTable(
            new[] { 0.0, 0.6, 0.9, 1.1, 1.5, 2.0, 3.0, 5.0, 10.0 }, new[] { 1.00, 1.00, 1.10, 1.30, 1.45, 1.48, 1.52, 1.55, 1.55 });

        /// <summary>Base drag of a blunt base: 0.12 subsonic, peaking at 0.25 near Mach 1.2, falling roughly as 1/M² beyond.</summary>
        public static readonly MachTable BluntBase = new MachTable(
            new[] { 0.0, 0.8, 1.0, 1.2, 1.5, 2.0, 3.0, 5.0, 10.0 }, new[] { 0.12, 0.15, 0.22, 0.25, 0.20, 0.15, 0.09, 0.04, 0.01 });

        /// <summary>
        /// Incompressible turbulent skin-friction coefficient of a launcher-sized body: Prandtl–Schlichting
        /// 0.455/(log₁₀ Re)^2.58 at Re ≈ 10⁸ (<see cref="SkinFrictionAt"/> applies compressibility).
        /// </summary>
        public const double DefaultSkinFriction = 0.0021;

        /// <summary>Compressibility of turbulent skin friction, C_f = C_f0·(1 + a·M²)^b (Niskanen 2009, after Van Driest): a.</summary>
        public const double SkinFrictionMachFactor = 0.15;

        /// <summary>The same: the exponent b.</summary>
        public const double SkinFrictionMachExponent = -0.58;

        /// <summary>
        /// Cross-flow normal-force coefficient η·C_dc of a cylinder at launcher fineness (η ≈ 0.67 × C_dc ≈ 1.2: Allen &amp;
        /// Perkins NACA TR 1048, Jorgensen NASA TR R-474).
        /// </summary>
        public const double DefaultNormalForce = 0.8;

        /// <summary>Slender-body theory's normal-force slope on an area change, per radian (Munk: C_Nα = 2 on the area grown).</summary>
        public const double SlenderBodyNormalForceSlope = 2.0;

        /// <summary>Centre of pressure of a conical nose, fraction of its length from the tip (2/3; Barrowman).</summary>
        public const double ConeCentreOfPressure = 2.0 / 3.0;

        /// <summary>Centre of pressure of a tangent-ogive nose, fraction of its length from the tip (0.466; Barrowman).</summary>
        public const double OgiveCentreOfPressure = 0.466;

        /// <summary>Centre of pressure of a parabolic nose, fraction of its length from the tip (0.5; Barrowman).</summary>
        public const double ParabolaCentreOfPressure = 0.5;

        /// <summary>Nose length of the ogive preset, calibres (a payload fairing's tangent ogive, ≈ 1.5 diameters).</summary>
        public const double OgiveNoseLength = 1.5;

        /// <summary>Nose length of the blunt-capsule preset, calibres (a capsule's cone, ≈ 0.85 diameters apex to base).</summary>
        public const double BluntNoseLength = 0.85;

        /// <summary>A heat shield's sphere radius, calibres (Apollo-class: R ≈ 1.2 D; the sphere's centre is that far behind the shield).</summary>
        public const double HeatShieldSphereRadius = 1.2;

        /// <summary>
        /// The total angle of attack up to which a windward heat shield's wake covers the parts behind it, rad (40°, M5 brief §E,
        /// (U): the Apollo afterbody cone's half-angle is 33°). Beyond it the backshell meets the flow (<c>HeatShieldWake</c>).
        /// </summary>
        public const double HeatShieldWakeAngle = 40.0 * System.Math.PI / 180.0;

        /// <summary>The default: a cylinder with flat ends (tanks, interstages, engines, structure).</summary>
        public static readonly AeroCoefficients Cylinder = new AeroCoefficients(new AeroEnd(FlatFace), new AeroEnd(FlatFace), BluntBase,
            DefaultSkinFriction, DefaultNormalForce);

        /// <summary>A cylinder whose +Z end is a tangent-ogive nose (a payload fairing), flat −Z end.</summary>
        public static readonly AeroCoefficients OgiveNose = new AeroCoefficients(new AeroEnd(OgiveFace, OgiveNoseLength, OgiveCentreOfPressure),
            new AeroEnd(FlatFace), BluntBase, DefaultSkinFriction, DefaultNormalForce);

        /// <summary>A cylinder whose +Z end is a blunt capsule nose (a cone), flat −Z end.</summary>
        public static readonly AeroCoefficients BluntNose = new AeroCoefficients(new AeroEnd(BluntFace, BluntNoseLength, ConeCentreOfPressure),
            new AeroEnd(FlatFace), BluntBase, DefaultSkinFriction, DefaultNormalForce);

        /// <summary>
        /// A capsule's heat shield on its −Z end (a spherical segment of radius <see cref="HeatShieldSphereRadius"/> D whose
        /// resultant acts through the sphere's centre, so the capsule flies statically stable shield-first and its tilted axial
        /// force gives L/D ≈ tan α), its +Z end the blunt cone. No slender-body or cross-flow term: a blunt body is not
        /// slender, and the capsule's side sits in the shield's wake (up to <see cref="HeatShieldWakeAngle"/>, <c>HeatShieldWake</c>).
        /// </summary>
        public static readonly AeroCoefficients HeatShield = new AeroCoefficients(new AeroEnd(BluntFace, BluntNoseLength, ConeCentreOfPressure),
            new AeroEnd(HeatShieldFace, 0, ConeCentreOfPressure, HeatShieldSphereRadius, HeatShieldWakeAngle), BluntBase, DefaultSkinFriction, 0, 0);

        static readonly MachTable NoDrag = new MachTable(new[] { 0.0, 10.0 }, new[] { 0.0, 0.0 });

        /// <summary>
        /// A stowed appendage (a folded landing leg, solar wing or antenna dish, packed against its host or inside a shroud for
        /// the ascent): aerodynamically part of its host — no drag or normal force of its own, and it neither shadows nor
        /// encloses another part (<see cref="IsStowed"/>, read by <c>StackShadowing</c>). Its art is authored deployed, so its
        /// bounding cylinder (a wing's 6.7 m reach) says nothing about the stowed envelope; the deployed drag joins with the
        /// deploy module that knows which state the part is in.
        /// </summary>
        public static readonly AeroCoefficients Stowed = new AeroCoefficients(new AeroEnd(NoDrag), new AeroEnd(NoDrag), NoDrag, 0, 0, 0);

        /// <summary>True for <see cref="Stowed"/>: the part takes no part in the stack's shadowing.</summary>
        public bool IsStowed => ReferenceEquals(this, Stowed);

        public AeroCoefficients(AeroEnd top, AeroEnd bottom, MachTable baseDrag, double skinFriction, double normalForce,
            double normalForceSlope = SlenderBodyNormalForceSlope)
        {
            Top = top ?? throw new ArgumentNullException(nameof(top));
            Bottom = bottom ?? throw new ArgumentNullException(nameof(bottom));
            BaseDrag = baseDrag ?? throw new ArgumentNullException(nameof(baseDrag));
            if (!(skinFriction >= 0) || !(normalForce >= 0) || !(normalForceSlope >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(skinFriction), "Coefficients are non-negative.");
            }

            SkinFriction = skinFriction;
            NormalForce = normalForce;
            NormalForceSlope = normalForceSlope;
        }

        /// <summary>
        /// A conical transition (an adapter or flare) whose narrow end, of radius <paramref name="narrowRadius"/>, is its +Z
        /// end and whose wide end, of radius <paramref name="wideRadius"/> (the part's bounding radius), is −Z; length
        /// <paramref name="length"/>, m. Flying narrow end first, the flow meets the annulus the section grows by:
        /// <list type="bullet">
        /// <item>its wave drag from the cone half-angle θ = atan((r₂ − r₁)/L) (<see cref="ConeWaveDrag"/>);</item>
        /// <item>its slender-body normal force C_Nα = 2·(d₂² − d₁²)/d_ref² (the area grown, as everywhere) acting at
        /// x̄ = (L/3)·[1 + (1 − d₁/d₂)/(1 − (d₁/d₂)²)] from the narrow end (Barrowman 1967; 0.57 L for 3.7 → 9 m).</item>
        /// </list>
        /// The wide end is flat; the side's friction and cross-flow use the bounding cylinder (a stated over-estimate).
        /// </summary>
        public static AeroCoefficients ConicalTransition(double narrowRadius, double wideRadius, double length)
        {
            if (!(narrowRadius > 0) || !(wideRadius > narrowRadius) || !(length > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(narrowRadius), "A conical transition widens (0 < r₁ < r₂) over a positive length.");
            }

            double ratio = narrowRadius / wideRadius;
            double centre = (1 + (1 - ratio) / (1 - ratio * ratio)) / 3;
            double halfAngle = System.Math.Atan((wideRadius - narrowRadius) / length);
            var top = new AeroEnd(ConeWaveDrag.Table(halfAngle), length / (2 * wideRadius), centre);
            return new AeroCoefficients(top, new AeroEnd(FlatFace), BluntBase, DefaultSkinFriction, DefaultNormalForce);
        }

        /// <summary>The +Z end's data (windward flying nose-first).</summary>
        public AeroEnd Top { get; }

        /// <summary>The −Z end's data (windward flying tail-first).</summary>
        public AeroEnd Bottom { get; }

        /// <summary>C_d(Mach) of the +Z end face when windward (<see cref="Top"/>'s face drag).</summary>
        public MachTable TopFaceDrag => Top.FaceDrag;

        /// <summary>C_d(Mach) of the −Z end face when windward (<see cref="Bottom"/>'s face drag).</summary>
        public MachTable BottomFaceDrag => Bottom.FaceDrag;

        /// <summary>The +Z end's nose length, calibres (<see cref="Top"/>).</summary>
        public double TopNoseLength => Top.NoseLength;

        /// <summary>The −Z end's nose length, calibres (<see cref="Bottom"/>).</summary>
        public double BottomNoseLength => Bottom.NoseLength;

        /// <summary>C_d(Mach) of the leeward end face (base drag), on its exposed area, while no plume fills that base.</summary>
        public MachTable BaseDrag { get; }

        /// <summary>Incompressible skin-friction coefficient C_f0 on the exposed wetted side area (see <see cref="SkinFrictionAt"/>).</summary>
        public double SkinFriction { get; }

        /// <summary>Cross-flow normal-force coefficient η·C_dc on the exposed planform side area.</summary>
        public double NormalForce { get; }

        /// <summary>
        /// C_Nα per radian of the slender-body normal force on the windward end's area growth
        /// (<see cref="SlenderBodyNormalForceSlope"/> for every slender body of revolution; 0 for a part the theory does not
        /// describe, such as a flat plate face-on or a blunt capsule).
        /// </summary>
        public double NormalForceSlope { get; }

        /// <summary>The skin-friction coefficient at <paramref name="mach"/>: C_f0·(1 + 0.15 M²)^−0.58.</summary>
        public double SkinFrictionAt(double mach) =>
            SkinFriction * System.Math.Pow(1 + SkinFrictionMachFactor * mach * mach, SkinFrictionMachExponent);

        /// <summary>These coefficients with skin friction C_f0 = <paramref name="skinFriction"/>.</summary>
        public AeroCoefficients WithSkinFriction(double skinFriction) =>
            new AeroCoefficients(Top, Bottom, BaseDrag, skinFriction, NormalForce, NormalForceSlope);

        /// <summary>These coefficients with cross-flow coefficient <paramref name="normalForce"/>.</summary>
        public AeroCoefficients WithNormalForce(double normalForce) =>
            new AeroCoefficients(Top, Bottom, BaseDrag, SkinFriction, normalForce, NormalForceSlope);
    }
}
