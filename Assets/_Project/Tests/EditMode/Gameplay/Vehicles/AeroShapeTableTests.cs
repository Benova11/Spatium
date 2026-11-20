using System;
using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;

namespace Spatium.Tests.EditMode.Gameplay.Vehicles
{
    /// <summary>The part asset's aero data reaches Core through one table (rules §7) and the shipping parts carry it.</summary>
    public sealed class AeroShapeTableTests
    {
        [Test]
        public void Every_shape_id_maps_to_a_Core_preset()
        {
            AeroCoefficients[] presets = { AeroCoefficients.Cylinder, AeroCoefficients.OgiveNose, AeroCoefficients.BluntNose };
            Assert.That(AeroShapeTable.Ids, Is.Not.Empty);
            foreach (string id in AeroShapeTable.Ids)
            {
                Assert.That(AeroShapeTable.TryGetPreset(id, out AeroCoefficients preset), Is.True, id);
                Assert.That(Array.IndexOf(presets, preset), Is.GreaterThanOrEqualTo(0), id + " is one of Core's presets");
            }

            foreach (AeroCoefficients preset in presets)
            {
                bool reached = false;
                foreach (string id in AeroShapeTable.Ids)
                {
                    reached |= AeroShapeTable.TryGetPreset(id, out AeroCoefficients mapped) && mapped == preset;
                }

                Assert.That(reached, Is.True, "every Core preset has an id");
            }

            Assert.Throws<ArgumentException>(() => AeroShapeTable.Resolve(new PartAeroData { shape = "parachute" }, "test"), "unknown ids fail at load");
        }

        [Test]
        public void Overrides_replace_only_their_coefficient()
        {
            AeroCoefficients aero = AeroShapeTable.Resolve(new PartAeroData { shape = AeroShapeTable.OgiveNose, skinFriction = 0.005 }, "test");
            Assert.That(aero.SkinFriction, Is.EqualTo(0.005));
            Assert.That(aero.NormalForce, Is.EqualTo(AeroCoefficients.DefaultNormalForce));
            Assert.That(aero.TopFaceDrag, Is.SameAs(AeroCoefficients.OgiveFace));
        }

        [Test]
        public void The_shipping_fairing_is_an_ogive_and_the_rest_flat_ended_cylinders()
        {
            var library = AssetDatabase.LoadAssetAtPath<PartLibraryAsset>("Assets/_Project/ScriptableObjects/Parts/PartLibrary.asset");
            Assert.That(library, Is.Not.Null);
            PartCatalog catalog = VehicleDefinitionMapper.ToCatalog(library);
            foreach (PartAsset part in library.Parts)
            {
                MachTable expected = part.Id == "fairing_3m7" ? AeroCoefficients.OgiveFace : AeroCoefficients.FlatFace;
                Assert.That(catalog.Get(part.Id).Aero.TopFaceDrag, Is.SameAs(expected), part.Id);
            }
        }
    }
}
