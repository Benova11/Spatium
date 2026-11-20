using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// One placement value for the ghost and the click (UX §4, §10): its roll is part of the one edit, a re-attached
    /// sub-assembly lands as its ghost is drawn, and the ghost's preview is the committed change.
    /// </summary>
    public sealed class PlacementTests
    {
        [Test]
        public void A_rolled_placement_is_one_undo_step()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Pod);
            VehicleDesign before = editor.Design;
            int steps = editor.UndoCount;

            EditResult result = editor.Place(DesignPlacement.Part(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1, 3));

            Assert.That(result.IsApplied, Is.True, result.Refusal.ToString());
            Assert.That(editor.UndoCount, Is.EqualTo(steps + 1), "placement and roll are one step");
            editor.Design.TryGetPart(result.AffectedInstanceIds[0], out DesignPart tank);
            Assert.That(tank.Attachment.RollSteps, Is.EqualTo(3));
            editor.Undo();
            Assert.That(editor.Design.Equals(before), Is.True, "one undo takes the rolled part away");
        }

        [Test]
        public void A_lifted_sub_assembly_reattached_with_a_roll_lands_where_its_ghost_was_drawn()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Pod);
            int tank = editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1).AffectedInstanceIds[0];
            editor.AddPart(P.Leg, "radial_0", new AttachTarget(tank, "radial_0"), 1);
            var target = new AttachTarget(0, "stack_bottom");
            VehicleDesign before = editor.Design;
            rig.Geometry.PlaceGhost(before, P.Tank, "stack_top", target, 5, out Vector3d ghostPosition, out QuaternionD ghostRotation);
            int steps = editor.UndoCount;

            EditResult result = editor.Place(DesignPlacement.SubAssembly(tank, "stack_top", target, 1, 5));

            Assert.That(result.IsApplied, Is.True, result.Refusal.ToString());
            Assert.That(editor.UndoCount, Is.EqualTo(steps + 1));
            editor.Design.TryGetPart(tank, out DesignPart top);
            Assert.That(top.Attachment.RollSteps, Is.EqualTo(5));
            rig.Geometry.Derive(editor.Design).TryGetPlacement(tank, out DerivedPlacement placed);
            Assert.That(Vector3d.Distance(placed.Position, ghostPosition), Is.LessThan(1e-12));
            Assert.That(Vector3d.Angle(placed.Rotation.Rotate(Vector3d.UnitX), ghostRotation.Rotate(Vector3d.UnitX)), Is.LessThan(1e-9));
            // The roll turns the tank 5 × 15° = 75° about the stack axis (the unrolled tank's +X is the pod's +X).
            Assert.That(Vector3d.Angle(placed.Rotation.Rotate(Vector3d.UnitX), Vector3d.UnitX), Is.EqualTo(75 * MathD.DegreesToRadians).Within(1e-9));
            Assert.That(Vector3d.Angle(placed.Rotation.Rotate(Vector3d.UnitZ), Vector3d.UnitZ), Is.LessThan(1e-9), "about the stack axis");
        }

        [Test]
        public void The_preview_of_an_engine_ring_is_the_committed_change()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Pod);
            int tank = editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1).AffectedInstanceIds[0];
            int mount = editor.AddPart(P.Mount, "stack_top", new AttachTarget(tank, "stack_bottom"), 1).AffectedInstanceIds[0];
            VehicleDesign before = editor.Design;
            DesignPlacement ring = DesignPlacement.EngineCluster(P.MiniEngine, new AttachTarget(mount, "engine_1"), 0);

            PlacementPreview preview = rig.Preview.Preview(before, ring);
            StagePerformance old = rig.Performance.Evaluate(before);
            Assert.That(editor.Place(ring).AffectedInstanceIds.Count, Is.EqualTo(4), "the click fills the ring of four");
            StagePerformance now = rig.Performance.Evaluate(editor.Design);

            Assert.That(preview.DeltaMass, Is.EqualTo(4 * 100.0).Within(1e-9), "four 100 kg engines, not the one an AddPart would add");
            Assert.That(preview.DeltaMass, Is.EqualTo(now.MassWet - old.MassWet).Within(1e-9));
            Assert.That(preview.TotalDeltaVAfter, Is.EqualTo(now.DeltaVAsConfigured).Within(1e-9));
            Assert.That(preview.AffectedStage, Is.EqualTo(editor.Design.StageOf(editor.Design.Parts[editor.Design.Parts.Count - 1].InstanceId)));
        }

        [Test]
        public void A_symmetric_attach_of_a_sub_assembly_copies_it_and_a_symmetric_detach_lifts_every_copy()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Tank);
            int decoupler = editor.AddLoose(P.RadialDecoupler).AffectedInstanceIds[0];
            editor.AddPart(P.Booster, "radial_0", new AttachTarget(decoupler, "radial_1"), 1);

            EditResult attached = editor.Place(DesignPlacement.SubAssembly(decoupler, "radial_0", new AttachTarget(0, "radial_0"), 2, 0));

            Assert.That(attached.IsApplied, Is.True, attached.Refusal.ToString());
            Assert.That(editor.Design.Parts.Count, Is.EqualTo(5), "tank + the sub-assembly + its copy");
            Assert.That(editor.Design.ConnectedPartCount, Is.EqualTo(5));
            Assert.That(editor.Design.SymmetrySet(decoupler).Count, Is.EqualTo(2));

            EditResult detached = editor.Detach(decoupler, EditScope.SymmetrySet);

            Assert.That(detached.IsApplied, Is.True, detached.Refusal.ToString());
            Assert.That(editor.Design.ConnectedPartCount, Is.EqualTo(1), "both copies lifted off");
            Assert.That(editor.Design.LooseRoots.Count, Is.EqualTo(2));
            Assert.That(editor.Design.Parts.Count, Is.EqualTo(5), "each with its booster");
        }
    }
}
