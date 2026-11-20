using System;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A part's aerodynamic data (authoring form; the part asset is its one home). <see cref="shape"/> names a preset of
    /// Core's per-part reference-area model — resolved by <see cref="AeroShapeTable"/>, the one table of shape ids — and the
    /// scalar overrides replace the preset's skin friction or cross-flow coefficient when they are 0 or more.
    /// </summary>
    [Serializable]
    public sealed class PartAeroData
    {
        /// <summary>The value of an override that keeps the preset's coefficient.</summary>
        public const double UsePreset = -1.0;

        [Tooltip("Shape preset id: cylinder (flat ends), ogive-nose (a fairing), blunt-nose (a capsule). See AeroShapeTable.")]
        public string shape = AeroShapeTable.Cylinder;

        [Tooltip("Skin-friction coefficient on the exposed wetted side; negative keeps the preset's (0.003).")]
        public double skinFriction = UsePreset;

        [Tooltip("Cross-flow normal-force coefficient on the exposed side; negative keeps the preset's (1.2).")]
        public double normalForce = UsePreset;
    }
}
