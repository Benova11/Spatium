using System;
using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Gameplay.Vehicles.Data;

namespace Spatium.Tests.EditMode.Gameplay.Vehicles
{
    /// <summary>
    /// The part asset's aero data reaches Core through one table (rules §7): an override replaces only its own coefficient
    /// and an unknown shape fails at load. (Which shipping part flies which shape is checked part by part against the
    /// fast loop's copy in <c>Lv1AssetMirrorTests</c>.)
    /// </summary>
    public sealed class AeroShapeTableTests
    {
        [Test]
        public void Overrides_replace_only_their_coefficient_and_unknown_shapes_fail_at_load()
        {
            AeroCoefficients aero = AeroShapeTable.Resolve(new PartAeroData { shape = AeroShapeTable.OgiveNose, skinFriction = 0.005 }, "test");
            Assert.That(aero.SkinFriction, Is.EqualTo(0.005));
            Assert.That(aero.NormalForce, Is.EqualTo(AeroCoefficients.DefaultNormalForce));
            Assert.That(aero.TopFaceDrag, Is.SameAs(AeroCoefficients.OgiveFace));

            Assert.Throws<ArgumentException>(() => AeroShapeTable.Resolve(new PartAeroData { shape = "parachute" }, "test"), "unknown ids fail at load");
        }
    }
}
