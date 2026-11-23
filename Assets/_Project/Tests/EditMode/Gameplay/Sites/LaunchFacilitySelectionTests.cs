using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Sites;
using Spatium.Tests.EditMode.Core.Support;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Sites
{
    /// <summary>
    /// The pad rule (<see cref="LaunchFacilitySelection"/>): a vehicle stands on the smallest mount that seats its base — LV-1
    /// (3.7 m base) on the 3.7 m pad, LV-9 (9 m) on the 9 m pad, a 2.5 m design on the 3.7 m pad, a 5.2 m one on the 9 m pad —
    /// and a base wider than every mount takes the widest.
    /// </summary>
    public sealed class LaunchFacilitySelectionTests
    {
        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created)
            {
                Object.DestroyImmediate(o);
            }

            _created.Clear();
        }

        [Test]
        public void Each_vehicle_stands_on_the_smallest_mount_that_seats_its_base()
        {
            LaunchFacilityLibraryAsset library = Library(("pad9", 9.0), ("pad", 3.7));
            PartCatalog catalog = TestLv9.Catalog();
            var lv1 = Selection(library, new PartCatalog(TestVehicles.Lv1Definitions()));
            var lv9 = Selection(library, catalog);

            Assert.That(lv1.BaseDiameter(TestVehicles.Lv1()), Is.EqualTo(3.7).Within(1e-9), "LV-1's base: the 3.7 m mount");
            Assert.That(lv1.For(TestVehicles.Lv1()).Id, Is.EqualTo("pad"));
            Assert.That(lv9.BaseDiameter(TestLv9.Lv9(catalog)), Is.EqualTo(9.0).Within(1e-9), "LV-9's base: the 9 m mount");
            Assert.That(lv9.For(TestLv9.Lv9(catalog)).Id, Is.EqualTo("pad9"));

            Assert.That(Selection(library, 2.5).For(Single()).Id, Is.EqualTo("pad"), "a 2.5 m base seats on the 3.7 m mount");
            Assert.That(Selection(library, 5.2).For(Single()).Id, Is.EqualTo("pad9"), "a 5.2 m base needs the 9 m mount");
            Assert.That(Selection(library, 12.0).For(Single()).Id, Is.EqualTo("pad9"), "wider than every mount: the widest");
        }

        /// <summary>A base part turned upside down stands on its top node: the diameter is the node facing down, not "the bottom" one.</summary>
        [Test]
        public void A_base_part_turned_over_stands_on_the_node_that_faces_down()
        {
            LaunchFacilityLibraryAsset library = Library(("pad9", 9.0), ("pad", 3.7));
            var parts = new PartCatalog(new[]
            {
                new PartDefinition("adapter", "Adapter", 1000, 2.6, 2.0, Vector3d.Zero, new[]
                {
                    new AttachNodeDefinition("stack_top", new Vector3d(0, 0, 1), Vector3d.UnitZ, 5.2),
                    new AttachNodeDefinition("stack_bottom", new Vector3d(0, 0, -1), -Vector3d.UnitZ, 2.5),
                }, null),
            });
            var flipped = new VehicleBlueprint("Flipped",
                new[] { new PartPlacement(1, "adapter", -1, "", "", Vector3d.Zero, QuaternionD.AxisAngle(Vector3d.UnitX, System.Math.PI)) }, new BlueprintStage[0]);

            Assert.That(Selection(library, parts).BaseDiameter(flipped), Is.EqualTo(5.2).Within(1e-9));
            Assert.That(Selection(library, parts).For(flipped).Id, Is.EqualTo("pad9"));
        }

        LaunchFacilityLibraryAsset Library(params (string id, double diameter)[] pads)
        {
            var facilities = new List<LaunchFacilityAsset>();
            foreach ((string id, double diameter) in pads)
            {
                var facility = ScriptableObject.CreateInstance<LaunchFacilityAsset>();
                facility.EditorAuthor(id, new List<string>(), 0, diameter);
                facilities.Add(facility);
                _created.Add(facility);
            }

            var library = ScriptableObject.CreateInstance<LaunchFacilityLibraryAsset>();
            library.EditorAuthor(facilities, new List<string>());
            _created.Add(library);
            return library;
        }

        /// <summary>The rule over a one-part vehicle whose base node is <paramref name="diameter"/> across.</summary>
        static LaunchFacilitySelection Selection(LaunchFacilityLibraryAsset library, double diameter) =>
            Selection(library, new PartCatalog(new[]
            {
                new PartDefinition("base", "Base", 1000, 0.5 * diameter, 2.0, Vector3d.Zero,
                    new[] { new AttachNodeDefinition("stack_bottom", new Vector3d(0, 0, -1), -Vector3d.UnitZ, diameter) }, null),
            }));

        static LaunchFacilitySelection Selection(LaunchFacilityLibraryAsset library, PartCatalog parts) =>
            new LaunchFacilitySelection(library, parts, new VehicleModuleQuery(parts), new VehicleExtents(parts));

        static VehicleBlueprint Single() => new VehicleBlueprint("Design",
            new[] { new PartPlacement(1, "base", -1, "", "", Vector3d.Zero, QuaternionD.Identity) }, new BlueprintStage[0]);
    }
}
