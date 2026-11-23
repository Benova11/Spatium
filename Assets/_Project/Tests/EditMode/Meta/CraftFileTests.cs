using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using Spatium.Core.Assembly;
using Spatium.Meta.Crafts;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.AssemblyModel;
using Spatium.Tests.EditMode.Core.Support;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;

namespace Spatium.Tests.EditMode.Meta
{
    /// <summary>
    /// Craft files: round trip, forward compatibility, missing parts, migration from version 0, and the library. Newtonsoft:
    /// these run in the Unity EditMode run (gauntlet), not in <c>tools/sim/core-test.sh</c>.
    /// </summary>
    public sealed class CraftFileTests
    {
        static readonly DateTime Created = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
        static readonly DateTime Edited = new DateTime(2026, 11, 21, 14, 2, 30, DateTimeKind.Utc);

        [Test]
        public void Design_RoundTripsThroughJson_Unchanged()
        {
            var rig = new AssemblyRig();
            VehicleDesign design = RichDesign(rig);
            CraftFileSerializer serializer = Serializer(rig);
            var document = new CraftDocument("craft-1", "A test", Created, Edited, "0.3.0", "leo_200", new CraftSummary(30, 55.8, 368680, 8874), design);

            string json = serializer.Serialize(document);
            CraftLoadResult loaded = serializer.Deserialize(json);

            Assert.That(loaded.Succeeded, Is.True, loaded.Error.ToString());
            Assert.That(loaded.Document.Design.Equals(design), Is.True);
            Assert.That(loaded.Document.CraftId, Is.EqualTo("craft-1"));
            Assert.That(loaded.Document.Description, Is.EqualTo("A test"));
            Assert.That(loaded.Document.CreatedUtc, Is.EqualTo(Created));
            Assert.That(loaded.Document.EditedUtc, Is.EqualTo(Edited));
            Assert.That(loaded.Document.TargetId, Is.EqualTo("leo_200"));
            Assert.That(loaded.Document.Summary.MassWet, Is.EqualTo(368680));
            Assert.That(loaded.MissingParts, Is.Empty);
            Assert.That(json, Does.Not.Contain("position"), "positions are derived, never stored");
            Assert.That(serializer.Serialize(loaded.Document), Is.EqualTo(json), "a second round trip writes the same text");
        }

        [Test]
        public void PayloadMarker_RoundTrips_AndAVersionOneFileReadsAsNoLimit()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            VehicleDesign design = RichDesign(rig).WithAscentStageLimit(0);
            string json = serializer.Serialize(new CraftDocument("c", "", Created, Edited, "", "none", default, design));
            Assert.That(serializer.Deserialize(json).Document.Design.AscentStageLimit, Is.EqualTo(0), "the marker round-trips");

            JObject versionOne = JObject.Parse(json);
            versionOne["format_version"] = 1;
            ((JObject)versionOne["staging"]).Remove("ascent_stage_limit");
            CraftLoadResult loaded = serializer.Deserialize(versionOne.ToString());
            Assert.That(loaded.Succeeded, Is.True, loaded.Error.ToString());
            Assert.That(loaded.FileFormatVersion, Is.EqualTo(1));
            Assert.That(loaded.Document.Design.AscentStageLimit, Is.EqualTo(Spatium.Core.Vehicles.VehicleBlueprint.AllStages), "a version-1 craft has no payload marker");
        }

        /// <summary>
        /// The stage role label (UX return-and-entry §6.3): an authored role round-trips, a stage without one stays without, and an older file
        /// whose stages carry no <c>role</c> reads as the default (null: derived from the parts).
        /// </summary>
        [Test]
        public void StageRole_RoundTrips_AndAFileWithoutRolesReadsAsTheDefault()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            VehicleDesign rich = RichDesign(rig);
            var stages = new List<DesignStage>(rich.Stages);
            stages[0] = new DesignStage(stages[0].PartInstanceIds, stages[0].Condition, "descent");
            VehicleDesign design = rich.WithStages(stages, false);
            string json = serializer.Serialize(new CraftDocument("c", "", Created, Edited, "", "none", default, design));

            CraftLoadResult loaded = serializer.Deserialize(json);
            Assert.That(loaded.Succeeded, Is.True, loaded.Error.ToString());
            Assert.That(loaded.Document.Design.Stages[0].Role, Is.EqualTo("DESCENT"), "an authored role round-trips");
            Assert.That(loaded.Document.Design.Stages[1].Role, Is.Null, "a stage without a role stays without");
            Assert.That(loaded.Document.Design.Equals(design), Is.True);

            JObject older = JObject.Parse(json);
            foreach (JToken stage in (JArray)older["staging"]["stages"])
            {
                ((JObject)stage).Remove("role");
            }

            CraftLoadResult old = serializer.Deserialize(older.ToString());
            Assert.That(old.Succeeded, Is.True, old.Error.ToString());
            Assert.That(old.Document.Design.Stages[0].Role, Is.Null, "an older file reads as the default");
        }

        [Test]
        public void UnknownFields_AreIgnored()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            VehicleDesign design = RichDesign(rig);
            JObject json = JObject.Parse(serializer.Serialize(new CraftDocument("c", "", Created, Edited, "", "none", default, design)));
            json["from_the_future"] = new JObject { ["anything"] = 1 };
            ((JObject)((JArray)json["parts"])[0])["paint_scheme"] = "white";
            ((JObject)json["staging"])["delays_s"] = new JArray(1.0, 2.0);

            CraftLoadResult loaded = serializer.Deserialize(json.ToString());

            Assert.That(loaded.Succeeded, Is.True);
            Assert.That(loaded.Document.Design.Equals(design), Is.True);
        }

        [Test]
        public void UnknownPart_LoadsAsAPlaceholder_WithAReport()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            JObject json = JObject.Parse(serializer.Serialize(new CraftDocument("c", "", Created, Edited, "", "none", default, RichDesign(rig))));
            var gone = (JObject)((JArray)json["parts"])[1];
            gone["part_def_id"] = "tank_retired";
            gone["dry_mass_kg"] = 777.0;
            var storage = new InMemoryCraftStorage();
            storage.Write("c", json.ToString());
            var library = new CraftLibrary(storage, serializer, StockCraftList.None, rig.Catalog);

            CraftLoadResult loaded = library.Open("c");

            Assert.That(loaded.Succeeded, Is.True);
            Assert.That(loaded.MissingParts.Count, Is.EqualTo(1));
            Assert.That(loaded.MissingParts[0].PartId, Is.EqualTo("tank_retired"));
            Assert.That(loaded.MissingParts[0].RecordedDryMass, Is.EqualTo(777.0));
            Assert.That(rig.Catalog.IsMissing("tank_retired"), Is.True, "opening registers the placeholder");
            DesignChecklist checklist = rig.Checklist.Evaluate(rig.Analysis.Analyse(loaded.Document.Design, MissionTargetDefinition.None));
            Assert.That(checklist.Find(ChecklistItemId.MissingPart), Is.Not.Null, "and the design analyses, blocked");
        }

        [Test]
        public void VersionZero_MigratesThroughTheTable()
        {
            var rig = new AssemblyRig();
            const string versionZero = @"{
  ""name"": ""Sketch"",
  ""auto_staging"": false,
  ""parts"": [
    { ""id"": 0, ""part"": ""pod_2m5"", ""parent"": -1 },
    { ""id"": 1, ""part"": ""tank_2m5"", ""parent"": 0, ""node"": ""stack_top"", ""parent_node"": ""stack_bottom"", ""roll_deg"": 30 },
    { ""id"": 2, ""part"": ""engine_2m5"", ""parent"": 1, ""node"": ""stack_top"", ""parent_node"": ""stack_bottom"" }
  ],
  ""stages"": [ [2] ]
}";

            CraftLoadResult loaded = Serializer(rig).Deserialize(versionZero);

            Assert.That(loaded.Succeeded, Is.True, loaded.Error.ToString());
            Assert.That(loaded.FileFormatVersion, Is.EqualTo(0));
            var expected = new VehicleDesign("Sketch", new[]
            {
                new DesignPart(0, P.Pod, DesignAttachment.None, PartTweaks.Default, 0),
                new DesignPart(1, P.Tank, new DesignAttachment(0, "stack_bottom", "stack_top", 2, 0, 0), PartTweaks.Default, 0),
                new DesignPart(2, P.Engine, new DesignAttachment(1, "stack_bottom", "stack_top", 0, 0, 0), PartTweaks.Default, 0),
            }, 0, new[] { new DesignStage(new[] { 2 }, StageCondition.Auto) }, false, 3, 1);
            Assert.That(loaded.Document.Design.Equals(expected), Is.True);
        }

        [Test]
        public void NewerAndBrokenFiles_AreRefusedWithoutThrowing()
        {
            CraftFileSerializer serializer = Serializer(new AssemblyRig());
            Assert.That(serializer.Deserialize(@"{ ""format_version"": 99 }").Error, Is.EqualTo(CraftLoadError.NewerFormat));
            Assert.That(serializer.Deserialize("not json").Error, Is.EqualTo(CraftLoadError.Unreadable));
            Assert.That(serializer.Deserialize(@"{ ""format_version"": 1, ""parts"": [ { ""index"": 1 }, { ""index"": 1 } ] }").Error, Is.EqualTo(CraftLoadError.Unreadable));
        }

        [Test]
        public void DamagedVersions_ReadAsUnreadable_NeverThrow()
        {
            CraftFileSerializer serializer = Serializer(new AssemblyRig());
            Assert.That(serializer.Deserialize(@"{ ""format_version"": ""x"" }").Error, Is.EqualTo(CraftLoadError.Unreadable));
            Assert.That(serializer.Deserialize(@"{ ""format_version"": 1e40 }").Error, Is.EqualTo(CraftLoadError.Unreadable));
            Assert.That(serializer.Deserialize(@"{ ""format_version"": 99999999999 }").Error, Is.EqualTo(CraftLoadError.Unreadable));
            Assert.That(serializer.Deserialize(@"{ ""format_version"": { ""v"": 1 } }").Error, Is.EqualTo(CraftLoadError.Unreadable));
            Assert.That(serializer.Deserialize(@"{ ""format_version"": 1, ""parts"": [ { ""index"": ""seven"" } ] }").Error, Is.EqualTo(CraftLoadError.Unreadable));

            CraftLoadResult empty = serializer.Deserialize("{}");
            Assert.That(empty.Succeeded, Is.True, "no version is version 0: an empty sketch");
            Assert.That(empty.Document.Design.Parts, Is.Empty);
        }

        [Test]
        public void OutOfRangeTweakables_AreBroughtIntoRange_AndReported()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            rig.Editor.Load(rig.Lv1());
            JObject json = JObject.Parse(serializer.Serialize(new CraftDocument("c", "", Created, Edited, "", "none", default, rig.Editor.Design)));
            JObject tank = PartRecord(json, TestVehicles.Lv1UpperTank), engine = PartRecord(json, TestVehicles.Lv1UpperEngine);
            tank["tweakables"] = JObject.Parse(@"{ ""fills"": [ { ""resource"": """ + TestParts.Lox.Value + @""", ""fraction"": 5.0 },
                { ""resource"": """ + TestVehicles.Ch4.Value + @""", ""fraction"": -0.5 } ], ""thrust_limit"": 1.0 }");
            engine["tweakables"] = JObject.Parse(@"{ ""fills"": [], ""thrust_limit"": NaN }");

            CraftLoadResult loaded = serializer.Deserialize(json.ToString());

            Assert.That(loaded.Succeeded, Is.True, loaded.Error.ToString());
            loaded.Document.Design.TryGetPart(TestVehicles.Lv1UpperTank, out DesignPart upperTank);
            loaded.Document.Design.TryGetPart(TestVehicles.Lv1UpperEngine, out DesignPart upperEngine);
            Assert.That(upperTank.Tweaks.FillOf(TestParts.Lox), Is.EqualTo(1.0));
            Assert.That(upperTank.Tweaks.FillOf(TestVehicles.Ch4), Is.EqualTo(0.0));
            Assert.That(upperEngine.Tweaks.ThrustLimit, Is.EqualTo(1.0), "NaN: no limit");
            Assert.That(loaded.Repairs.Count, Is.EqualTo(3));
            Assert.That(rig.Builder.Instantiate(rig.Builder.Build(loaded.Document.Design)).Parts, Is.Not.Empty, "and it builds");
        }

        [Test]
        public void Library_ListsADamagedFileAsUnreadable_AndKeepsWorking()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            var storage = new InMemoryCraftStorage();
            var library = new CraftLibrary(storage, serializer, StockCraftList.None, rig.Catalog);
            Assert.That(library.SaveAs(new CraftDocument("", "", Created, Edited, "", "none", default, rig.Lv1()), "good", "Good", Edited).Succeeded, Is.True);
            storage.Write("bad", @"{ ""format_version"": ""x"" }");

            IReadOnlyList<CraftEntry> list = library.List();
            Assert.That(list.Count, Is.EqualTo(2));
            Assert.That(list[0].CraftId, Is.EqualTo("good"));
            Assert.That(list[1].CraftId, Is.EqualTo("bad"));
            Assert.That(list[1].Error, Is.EqualTo(CraftLoadError.Unreadable));
            Assert.That(library.IsNameInUse("good", null), Is.True);
            Assert.That(library.Duplicate("good", "copy", Edited).Entry.Name, Is.EqualTo("Good copy"));
            Assert.That(library.ListAsync(CancellationToken.None).GetAwaiter().GetResult().Count, Is.EqualTo(3), "the async form lists the same");
            Assert.That(library.OpenAsync("good", CancellationToken.None).GetAwaiter().GetResult().Succeeded, Is.True);
            Assert.That(library.Delete("bad"), Is.EqualTo(CraftLoadError.None), "the damaged file can be deleted");
        }

        [Test]
        public void Library_SavesListsCopiesAndDeletes_AndKeepsStockReadOnly()
        {
            var rig = new AssemblyRig();
            CraftFileSerializer serializer = Serializer(rig);
            var stockDocument = new CraftDocument("stock-lv1", "", Created, Created, "", "leo_200", new CraftSummary(18, 55.8, 368680, 8874), rig.Lv1());
            var library = new CraftLibrary(new InMemoryCraftStorage(), serializer, new StockCraftList(new[] { stockDocument }), rig.Catalog);

            CraftLoadResult opened = library.Open("stock-lv1");
            Assert.That(opened.Document.CraftId, Is.Empty, "stock opens as an unsaved copy");
            Assert.That(opened.Document.Name, Is.EqualTo("LV-1 copy"));
            Assert.That(library.Save(stockDocument).Error, Is.EqualTo(CraftLoadError.ReadOnlyStock));
            Assert.That(library.Delete("stock-lv1"), Is.EqualTo(CraftLoadError.ReadOnlyStock));

            Assert.That(library.SaveAs(opened.Document, "a", "My rocket", Created).Succeeded, Is.True);
            Assert.That(library.SaveAs(opened.Document, "b", "my ROCKET", Edited).Error, Is.EqualTo(CraftLoadError.NameInUse));
            Assert.That(library.Duplicate("a", "b", Edited).Entry.Name, Is.EqualTo("My rocket copy"));
            Assert.That(library.Duplicate("a", "c", Edited.AddMinutes(1)).Entry.Name, Is.EqualTo("My rocket copy 2"));

            var list = library.List();
            Assert.That(list.Count, Is.EqualTo(4));
            Assert.That(list[0].IsStock, Is.True);
            Assert.That(list[1].CraftId, Is.EqualTo("c"), "newest edit first");
            Assert.That(list[3].CraftId, Is.EqualTo("a"));

            Assert.That(library.Delete("b"), Is.EqualTo(CraftLoadError.None));
            Assert.That(library.Open("b").Error, Is.EqualTo(CraftLoadError.UnknownCraft));
            Assert.That(library.Open("a").Document.Design.Equals(opened.Document.Design.WithName("My rocket")), Is.True);
        }

        static JObject PartRecord(JObject craft, int index)
        {
            foreach (JToken part in (JArray)craft["parts"])
            {
                if (part.Value<int>("index") == index)
                {
                    return (JObject)part;
                }
            }

            throw new ArgumentException("No part " + index);
        }

        static CraftFileSerializer Serializer(AssemblyRig rig) => new CraftFileSerializer(rig.Catalog, rig.Catalog, rig.Tweakables, CraftMigrationTable.Default);

        /// <summary>LV-1 with tweakables, a symmetric set of legs on a loose sub-assembly, manual staging and conditions.</summary>
        static VehicleDesign RichDesign(AssemblyRig rig)
        {
            VehicleDesignEditor editor = rig.Editor;
            editor.Load(rig.Lv1());
            editor.SetFill(TestVehicles.Lv1UpperTank, TestParts.Lox, 0.75, EditScope.ThisPart);
            editor.SetThrustLimit(TestVehicles.Lv1UpperEngine, 0.8, EditScope.ThisPart);
            int hub = editor.AddLoose(P.Hub).AffectedInstanceIds[0];
            editor.AddPart(P.Leg, "radial_0", new AttachTarget(hub, "radial_0"), 3);
            editor.Rotate(TestVehicles.Lv1UpperEngine, 2, EditScope.ThisPart);
            editor.MoveToNewStage(TestVehicles.Lv1Fairing, 5, EditScope.ThisPart);
            editor.SetStageCondition(3, StageCondition.Vacuum(TestBodies.Moon));
            return editor.Design;
        }
    }
}
