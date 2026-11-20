using System;
using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Gameplay.Vehicles.Data;

namespace Spatium.Tests.EditMode.Gameplay.Vehicles
{
    /// <summary>
    /// The part asset's aero data reaches Core through one table (rules §7): every id resolves, an override replaces only
    /// its own coefficient, a conical transition is built from the part's size, and unknown or ill-fitting shapes fail at
    /// load. (Which shipping part flies which shape is checked against the fast loop's copy in <c>Lv1AssetMirrorTests</c>.)
    /// </summary>
    public sealed class AeroShapeTableTests
    {
        [Test]
        public void Shapes_resolve_overrides_replace_only_their_coefficient_and_bad_shapes_fail_at_load()
        {
            foreach (string id in AeroShapeTable.Ids)
            {
                Assert.That(AeroShapeTable.Resolve(new PartAeroData { shape = id, narrowDiameter = 3.7 }, "test", 4.5, 7.0), Is.Not.Null, id);
            }

            AeroCoefficients aero = AeroShapeTable.Resolve(new PartAeroData { shape = AeroShapeTable.OgiveNose, skinFriction = 0.005 }, "test", 1.85, 9.0);
            Assert.That(aero.SkinFriction, Is.EqualTo(0.005));
            Assert.That(aero.NormalForce, Is.EqualTo(AeroCoefficients.DefaultNormalForce));
            Assert.That(aero.TopFaceDrag, Is.SameAs(AeroCoefficients.OgiveFace));

            AeroCoefficients adapter = AeroShapeTable.Resolve(new PartAeroData { shape = AeroShapeTable.ConicalTransition, narrowDiameter = 3.7 }, "test", 4.5, 7.0);
            Assert.That(adapter.TopNoseLength, Is.EqualTo(7.0 / 9.0).Within(1e-12), "the frustum's length in calibres of its wide end");

            Assert.Throws<ArgumentException>(() => AeroShapeTable.Resolve(new PartAeroData { shape = "parachute" }, "test", 1, 1), "unknown ids fail at load");
            Assert.Throws<ArgumentException>(() => AeroShapeTable.Resolve(new PartAeroData { shape = AeroShapeTable.ConicalTransition }, "test", 4.5, 7.0),
                "a conical transition without its narrow diameter fails at load");
        }
    }
}
