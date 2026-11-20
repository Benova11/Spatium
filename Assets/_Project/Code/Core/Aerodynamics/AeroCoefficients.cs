using System;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// A part's aerodynamic data (immutable; spec §5, design §8 — a per-part reference-area model, no CFD). The part is its
    /// bounding cylinder; <c>AerodynamicsPhase</c> applies, on the areas <c>StackShadowing</c> leaves exposed:
    /// <list type="bullet">
    /// <item>pressure drag on the windward end face: <see cref="TopFaceDrag"/> (the +Z face, flying nose-first) or
    /// <see cref="BottomFaceDrag"/> (the −Z face, flying tail-first), each a C_d(Mach) on that face's exposed area;</item>
    /// <item>base drag <see cref="BaseDrag"/> C_d(Mach) on the exposed leeward end face, unless an engine fires through it;</item>
    /// <item>skin friction <see cref="SkinFriction"/> × the exposed wetted side area 2πrL;</item>
    /// <item>cross-flow normal force <see cref="NormalForce"/> C_n on the exposed side (planform) area 2rL;</item>
    /// <item>slender-body normal force (slope <see cref="NormalForceSlope"/>) on the windward end's exposed area (where the stack's cross-section grows in the
    /// flow direction), acting 2/3 of the end's nose length from its tip: <see cref="TopNoseLength"/> /
    /// <see cref="BottomNoseLength"/> in calibres (0: a flat face, the section steps at the face).</item>
    /// </list>
    /// The presets are starting data by shape (sources: Hoerner, <i>Fluid-Dynamic Drag</i> ch. 3/16 and 18 — flat-faced
    /// and ogive forebodies, base pressure; Allen &amp; Perkins cross-flow C_dc ≈ 1.2): content picks one, or authors its own.
    /// </summary>
    public sealed class AeroCoefficients
    {
        static readonly double[] FaceMach = { 0.0, 0.6, 0.9, 1.1, 1.5, 2.0, 3.0, 5.0 };

        /// <summary>A flat end face: ≈ 0.8 subsonic (a flat-faced cylinder forebody), rising to ≈ 1.6–1.7 supersonic (near the stagnation pressure coefficient).</summary>
        public static readonly MachTable FlatFace = new MachTable(FaceMach, new[] { 0.80, 0.85, 1.00, 1.35, 1.55, 1.60, 1.65, 1.70 });

        /// <summary>An ogive nose: 0.20 subsonic, the transonic rise to 0.50 near Mach 1.1, falling to 0.25 by Mach 5.</summary>
        public static readonly MachTable OgiveFace = new MachTable(
            new[] { 0.0, 0.6, 0.8, 0.95, 1.1, 1.5, 2.0, 3.0, 5.0 }, new[] { 0.20, 0.20, 0.24, 0.40, 0.50, 0.45, 0.38, 0.30, 0.25 });

        /// <summary>A blunt capsule nose (a spherical-segment heat shield or a cone-capsule apex): 0.5 subsonic, ≈ 0.95 supersonic.</summary>
        public static readonly MachTable BluntFace = new MachTable(FaceMach, new[] { 0.50, 0.52, 0.65, 0.90, 0.95, 0.92, 0.88, 0.85 });

        /// <summary>Base drag of a blunt base: 0.12 subsonic, peaking at 0.25 near Mach 1.2, falling roughly as 1/M² beyond.</summary>
        public static readonly MachTable BluntBase = new MachTable(
            new[] { 0.0, 0.8, 1.0, 1.2, 1.5, 2.0, 3.0, 5.0, 10.0 }, new[] { 0.12, 0.15, 0.22, 0.25, 0.20, 0.15, 0.09, 0.04, 0.01 });

        /// <summary>Turbulent skin-friction coefficient of a launcher-sized body (Re ≈ 10⁸).</summary>
        public const double DefaultSkinFriction = 0.003;

        /// <summary>Cross-flow drag coefficient of a circular cylinder (Allen &amp; Perkins).</summary>
        public const double DefaultNormalForce = 1.2;

        /// <summary>Slender-body theory's normal-force slope on an area change, per radian (Munk: C_Nα = 2 on the area grown).</summary>
        public const double SlenderBodyNormalForceSlope = 2.0;

        /// <summary>Nose length of the ogive preset, calibres (a payload fairing's tangent ogive, ≈ 1.5 diameters).</summary>
        public const double OgiveNoseLength = 1.5;

        /// <summary>Nose length of the blunt-capsule preset, calibres (a capsule's cone, ≈ 0.85 diameters apex to base).</summary>
        public const double BluntNoseLength = 0.85;

        /// <summary>The default: a cylinder with flat ends (tanks, interstages, engines, structure).</summary>
        public static readonly AeroCoefficients Cylinder = new AeroCoefficients(FlatFace, FlatFace, BluntBase, DefaultSkinFriction, DefaultNormalForce);

        /// <summary>A cylinder whose +Z end is an ogive nose (a payload fairing), flat −Z end.</summary>
        public static readonly AeroCoefficients OgiveNose = new AeroCoefficients(OgiveFace, FlatFace, BluntBase, DefaultSkinFriction, DefaultNormalForce, OgiveNoseLength);

        /// <summary>A cylinder whose +Z end is a blunt capsule nose, flat −Z end.</summary>
        public static readonly AeroCoefficients BluntNose = new AeroCoefficients(BluntFace, FlatFace, BluntBase, DefaultSkinFriction, DefaultNormalForce, BluntNoseLength);

        public AeroCoefficients(MachTable topFaceDrag, MachTable bottomFaceDrag, MachTable baseDrag, double skinFriction, double normalForce,
            double topNoseLength = 0, double bottomNoseLength = 0, double normalForceSlope = SlenderBodyNormalForceSlope)
        {
            TopFaceDrag = topFaceDrag ?? throw new ArgumentNullException(nameof(topFaceDrag));
            BottomFaceDrag = bottomFaceDrag ?? throw new ArgumentNullException(nameof(bottomFaceDrag));
            BaseDrag = baseDrag ?? throw new ArgumentNullException(nameof(baseDrag));
            if (!(skinFriction >= 0) || !(normalForce >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(skinFriction), "Coefficients are non-negative.");
            }

            if (!(topNoseLength >= 0) || !(bottomNoseLength >= 0) || !(normalForceSlope >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(topNoseLength), "Nose lengths are non-negative.");
            }

            SkinFriction = skinFriction;
            NormalForce = normalForce;
            TopNoseLength = topNoseLength;
            BottomNoseLength = bottomNoseLength;
            NormalForceSlope = normalForceSlope;
        }

        /// <summary>C_d(Mach) of the +Z end face when it is windward (flying nose-first), on its exposed area.</summary>
        public MachTable TopFaceDrag { get; }

        /// <summary>C_d(Mach) of the −Z end face when it is windward (flying tail-first), on its exposed area.</summary>
        public MachTable BottomFaceDrag { get; }

        /// <summary>C_d(Mach) of the leeward end face (base drag), on its exposed area, while no engine fires through it.</summary>
        public MachTable BaseDrag { get; }

        /// <summary>Skin-friction coefficient on the exposed wetted side area.</summary>
        public double SkinFriction { get; }

        /// <summary>Cross-flow normal-force coefficient on the exposed planform side area.</summary>
        public double NormalForce { get; }

        /// <summary>Length over which the +Z end grows from a point to the full section, calibres (diameters); 0 for a flat face.</summary>
        public double TopNoseLength { get; }

        /// <summary>The same for the −Z end.</summary>
        public double BottomNoseLength { get; }

        /// <summary>
        /// C_Nα per radian of the slender-body normal force on the windward end's area growth
        /// (<see cref="SlenderBodyNormalForceSlope"/> for every body of revolution; 0 for a part the theory does not describe,
        /// such as a flat plate face-on).
        /// </summary>
        public double NormalForceSlope { get; }
    }
}
