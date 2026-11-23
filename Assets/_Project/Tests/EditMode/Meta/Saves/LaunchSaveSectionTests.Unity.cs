using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Storage;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The launch rides in every save (S6 T6b): a session from a design launched from the hall, saved through the real codec and loaded in
    /// another session, makes that session's request the same launch — blueprint (placements, fills, thrust limit, stages and roles, the payload
    /// marker), ascent program (NaN where not given), site, target and origin — so revert to launch rebuilds the same pad and revert to
    /// assembly is still offered. A save without the section leaves the request but ends its "from a save".
    /// </summary>
    public sealed class LaunchSaveSectionTests
    {
        sealed class Flow : ISessionRequestSource, ISessionRequestUpdate
        {
            public SessionRequest CurrentSession { get; set; }

            public void Adopt(SessionRequest launch) => CurrentSession = launch;
        }

        [Test]
        public void The_launch_round_trips_through_a_save_into_another_session()
        {
            var fill = new PartSettings(new[] { new ResourceFill(new ResourceId("lox"), 0.75), new ResourceFill(new ResourceId("rp1"), 0.5) }, 0.8);
            var blueprint = new VehicleBlueprint("LV-T", new[]
            {
                new PartPlacement(0, "pod", -1, null, null, Vector3d.Zero, QuaternionD.Identity),
                new PartPlacement(4, "tank-s2", 0, "top", "bottom", new Vector3d(0, 0, -3), new QuaternionD(0, 0, 0.3826834, 0.9238795), fill),
            }, new[] { new BlueprintStage(new[] { 4 }, "S1 BOOST"), new BlueprintStage(new int[0]) }, 0);
            var design = Spatium.Core.Assembly.VehicleDesign.Empty("My lander");
            var launched = new SessionRequest(blueprint, VehicleAscentProgram.Derived(1.42), AssemblyRequest.Open(design), "cape", new BodyId("moon"));
            Assert.That(launched.Origin, Is.EqualTo(LaunchOrigin.Hall));

            var here = new Flow { CurrentSession = launched };
            var hereSections = new FlightSaveSections();
            new LaunchSaveSection(here, here, hereSections);
            var kit = new SaveTestKit(TestSimulation.EarthWithoutAir());
            kit.Sim.Spawn(TestParts.PodOnly(), new Vector3d(7e6, 0, 0), new Vector3d(0, 7546, 0), QuaternionD.Identity, Situation.Coasting);
            FlightSaveDocument plain = kit.Document();
            var sections = new List<KeyValuePair<string, object>>();
            foreach (IFlightSaveSection section in hereSections.All)
            {
                sections.Add(new KeyValuePair<string, object>(section.Key, section.Capture()));
            }

            string text = kit.Codec.Encode(new FlightSaveDocument(plain.Header, plain.Summary, plain.Content, plain.Carry, plain.Roots, sections)).Text;
            SaveDecodeResult decoded = kit.Decode(text);
            Assert.That(decoded.Succeeded, Is.True, decoded.Failure + " " + decoded.ErrorField);

            // Another session, from a save: a placeholder stands on the pad until the save's launch replaces it.
            var there = new Flow { CurrentSession = new SessionRequest(TestParts.PodOnly(), null, AssemblyRequest.NewDesign("x"), string.Empty).Resuming("q-1") };
            var thereSections = new FlightSaveSections();
            new LaunchSaveSection(there, there, thereSections);
            thereSections.All[0].Restore(Find(decoded.Document.Sections, "launch"));

            SessionRequest back = there.CurrentSession;
            Assert.That(back.Resumes, Is.False, "the loaded flight's launch: a restart stands it on the pad, it loads no save");
            Assert.That(back.Origin, Is.EqualTo(LaunchOrigin.Hall), "revert to assembly still offered");
            Assert.That(back.LaunchSiteId, Is.EqualTo("cape"));
            Assert.That(back.Target, Is.EqualTo(new BodyId("moon")));
            Assert.That(back.ReturnToAssembly.Kind, Is.EqualTo(AssemblyOpenKind.BlueprintCopy));
            Assert.That(back.ReturnToAssembly.Name, Is.EqualTo("My lander"), "the hall reopens it under the design's name");
            Assert.That(back.AscentProgram.LiftOffThrustToWeight, Is.EqualTo(1.42));
            Assert.That(double.IsNaN(back.AscentProgram.PitchKick), Is.True, "not given stays not given");

            VehicleBlueprint vehicle = back.Vehicle;
            Assert.That(vehicle.Name, Is.EqualTo("LV-T"));
            Assert.That(vehicle.AscentStageLimit, Is.EqualTo(0));
            Assert.That(vehicle.Parts.Count, Is.EqualTo(2));
            PartPlacement tank = vehicle.Parts[1];
            Assert.That((tank.InstanceId, tank.PartId, tank.ParentInstanceId, tank.AttachNodeId, tank.ParentAttachNodeId),
                Is.EqualTo((4, "tank-s2", 0, "top", "bottom")));
            Assert.That(tank.Position, Is.EqualTo(new Vector3d(0, 0, -3)));
            Assert.That(tank.Rotation.Z, Is.EqualTo(0.3826834));
            Assert.That(tank.Settings.ThrustLimit, Is.EqualTo(0.8));
            Assert.That(tank.Settings.FillOf(new ResourceId("lox")), Is.EqualTo(0.75));
            Assert.That(tank.Settings.FillOf(new ResourceId("rp1")), Is.EqualTo(0.5));
            Assert.That(vehicle.Stages.Count, Is.EqualTo(2));
            Assert.That(vehicle.Stages[0].PartInstanceIds, Is.EqualTo(new[] { 4 }));
            Assert.That(vehicle.Stages[0].Role, Is.EqualTo("S1 BOOST"));

            // A save without the section: the session keeps its launch, no longer "from a save".
            var older = new Flow { CurrentSession = new SessionRequest(TestParts.PodOnly(), null, AssemblyRequest.NewDesign("x"), string.Empty).Resuming("q-2") };
            var olderSections = new FlightSaveSections();
            new LaunchSaveSection(older, older, olderSections);
            olderSections.All[0].ResetToDefault();
            Assert.That(older.CurrentSession.Resumes, Is.False);
            Assert.That(older.CurrentSession.Vehicle.Name, Is.EqualTo("Pod"));
        }

        static object Find(IReadOnlyList<KeyValuePair<string, object>> sections, string key)
        {
            foreach (KeyValuePair<string, object> section in sections)
            {
                if (section.Key == key)
                {
                    return section.Value;
                }
            }

            Assert.Fail("no section " + key);
            return null;
        }
    }
}
