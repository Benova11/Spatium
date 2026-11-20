using System;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A part's aerodynamic data (authoring form; the part asset is its one home). <see cref="shape"/> names a shape of
    /// Core's per-part reference-area model — resolved by <see cref="AeroShapeTable"/>, the one table of shape ids — and the
    /// scalar overrides replace the shape's skin friction or cross-flow coefficient when they are 0 or more.
    /// </summary>
    [Serializable]
    public sealed class PartAeroData
    {
        /// <summary>The value of an override that keeps the shape's coefficient.</summary>
        public const double UsePreset = -1.0;

        [Tooltip("Shape id: cylinder (flat ends), ogive-nose (a fairing), blunt-nose (a capsule apex), conical-transition (an adapter, narrow end up), heat-shield (a capsule's shield, -Z end), stowed (a folded appendage: no drag, no shadow). See AeroShapeTable.")]
        public string shape = AeroShapeTable.Cylinder;

        [Tooltip("Incompressible skin-friction coefficient on the exposed wetted side; negative keeps the shape's (0.0021, Mach-corrected in flight).")]
        public double skinFriction = UsePreset;

        [Tooltip("Cross-flow normal-force coefficient on the exposed side; negative keeps the shape's (0.8; 0 for a capsule body in its shield's wake).")]
        public double normalForce = UsePreset;

        [Tooltip("conical-transition only: the narrow (+Z) end's diameter, m; the wide end is the part's bounding diameter.")]
        public double narrowDiameter;
    }
}
