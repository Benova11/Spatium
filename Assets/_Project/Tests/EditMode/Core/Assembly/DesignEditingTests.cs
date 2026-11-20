using System;
using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Tests.EditMode.Core.Support;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>The editor's operations: undo/redo identity, refusals, symmetry, engine clusters.</summary>
    public sealed class DesignEditingTests
    {
        [Test]
        public void EveryOperation_UndoAndRedo_RestoreIdenticalDesigns()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            var operations = new List<KeyValuePair<string, Func<EditResult>>>
            {
                Op("add root", () => editor.AddRoot(P.Pod)),
                Op("add part", () => editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1)),
                Op("add with symmetry x4", () => editor.AddPart(P.Leg, "radial_0", new AttachTarget(1, "radial_0"), 4)),
                Op("add mount", () => editor.AddPart(P.Mount, "stack_top", new AttachTarget(1, "stack_bottom"), 1)),
                Op("engine cluster", () => editor.FillEngineCluster(P.MiniEngine, 6, "engine_1")),
                Op("add loose", () => editor.AddLoose(P.Strut)),
                Op("attach loose", () => editor.Attach(11, "stack_bottom", new AttachTarget(0, "stack_top"), 1)),
                Op("detach", () => editor.Detach(11, EditScope.ThisPart)),
                Op("duplicate", () => editor.Duplicate(1)),
                Op("delete loose", () => editor.DeleteLoose()),
                Op("rotate", () => editor.Rotate(2, 3, EditScope.SymmetrySet)),
                Op("fill", () => editor.SetFill(1, TestParts.Lox, 0.5, EditScope.ThisPart)),
                Op("thrust limit", () => editor.SetThrustLimit(7, 0.6, EditScope.SymmetrySet)),
                Op("preview", () => editor.SetPreviewDeployed(2, true, EditScope.SymmetrySet)),
                Op("new stage", () => editor.MoveToNewStage(7, 0, EditScope.ThisPart)),
                Op("move to stage", () => editor.MoveToStage(8, 0, EditScope.ThisPart)),
                Op("move stage", () => editor.MoveStage(0, 1)),
                Op("add stage", () => editor.AddStage(0)),
                Op("remove stage", () => editor.RemoveStage(0)),
                Op("unstage", () => editor.Unstage(9, EditScope.ThisPart)),
                Op("condition", () => editor.SetStageCondition(0, StageCondition.Vacuum(TestBodies.Moon))),
                Op("all conditions", () => editor.SetAllStageConditions(StageCondition.Surface(TestBodies.Earth))),
                Op("reset to auto", () => editor.ResetToAuto()),
                Op("break symmetry", () => editor.BreakSymmetry(3)),
                Op("make root", () => editor.MakeRoot(1)),
                Op("rename", () => editor.Rename("Test craft")),
                Op("delete part", () => editor.DeletePart(6, EditScope.ThisPart)),
                Op("delete sub-assembly", () => editor.DeleteSubAssembly(2, EditScope.SymmetrySet)),
            };

            var designs = new List<VehicleDesign> { editor.Design };
            foreach (KeyValuePair<string, Func<EditResult>> operation in operations)
            {
                VehicleDesign before = editor.Design;
                EditResult result = operation.Value();
                Assert.That(result.IsApplied, Is.True, operation.Key + ": " + result.Refusal);
                VehicleDesign after = editor.Design;
                Assert.That(after.Equals(before), Is.False, operation.Key + " changed nothing");

                Assert.That(editor.Undo().IsApplied, Is.True);
                Assert.That(editor.Design.Equals(before), Is.True, operation.Key + ": undo");
                Assert.That(editor.Redo().IsApplied, Is.True);
                Assert.That(editor.Design.Equals(after), Is.True, operation.Key + ": redo");
                designs.Add(after);
            }

            for (int i = designs.Count - 2; i >= 0; i--)
            {
                editor.Undo();
                Assert.That(editor.Design.Equals(designs[i]), Is.True, "undo chain at " + i);
            }

            Assert.That(editor.Undo().Refusal, Is.EqualTo(EditRefusal.HistoryEmpty));
            for (int i = 1; i < designs.Count; i++)
            {
                editor.Redo();
                Assert.That(editor.Design.Equals(designs[i]), Is.True, "redo chain at " + i);
            }
        }

        [Test]
        public void Attaching_RefusesMismatchedDiameters_AndNamesTheAdapter()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);

            EditResult result = rig.Editor.AddPart(P.BigTank, "stack_top", new AttachTarget(0, "stack_bottom"), 1);

            Assert.That(result.Refusal, Is.EqualTo(EditRefusal.DiameterMismatch));
            Assert.That(result.Check.OwnDiameter, Is.EqualTo(3.7));
            Assert.That(result.Check.ParentDiameter, Is.EqualTo(2.5));
            Assert.That(rig.Adapters.AdaptersBetween(result.Check.ParentDiameter, result.Check.OwnDiameter), Is.EqualTo(new[] { P.Adapter }));
            Assert.That(rig.Editor.UndoCount, Is.EqualTo(1), "a refused edit is no history step");
        }

        [Test]
        public void Attaching_RefusesAnOccupiedNode_AndACycle_AndAWrongKind()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Pod);
            editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            editor.AddPart(P.Strut, "stack_top", new AttachTarget(1, "stack_bottom"), 1);

            Assert.That(editor.AddPart(P.Strut, "stack_top", new AttachTarget(1, "stack_bottom"), 1).Refusal, Is.EqualTo(EditRefusal.NodeOccupied));
            Assert.That(editor.AddPart(P.Strut, "stack_bottom", new AttachTarget(1, "stack_top"), 1).Refusal, Is.EqualTo(EditRefusal.NodeOccupied),
                "the tank's top is its own link to the pod");
            Assert.That(editor.Attach(1, "stack_top", new AttachTarget(2, "stack_bottom"), 1).Refusal, Is.EqualTo(EditRefusal.WouldCreateCycle),
                "the tank cannot hang from the strut that hangs from it");
            Assert.That(editor.AddPart(P.Leg, "radial_0", new AttachTarget(2, "stack_bottom"), 1).Refusal, Is.EqualTo(EditRefusal.WrongNodeKind));
            Assert.That(editor.AddPart(P.Tank, "stack_top", new AttachTarget(1, "radial_0"), 1).Refusal, Is.EqualTo(EditRefusal.WrongNodeKind));
        }

        [Test]
        public void SymmetryFour_PlacesCopiesAt90Degrees_AndEditsThemAsOne()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Hub);

            EditResult result = editor.AddPart(P.Leg, "radial_0", new AttachTarget(0, "radial_0"), 4);

            Assert.That(result.AffectedInstanceIds.Count, Is.EqualTo(4));
            DesignGeometry geometry = rig.Geometry.Derive(editor.Design);
            int group = -1;
            for (int j = 0; j < 4; j++)
            {
                editor.Design.TryGetPart(result.AffectedInstanceIds[j], out DesignPart leg);
                Assert.That(leg.Attachment.ParentNodeId, Is.EqualTo("radial_0"), "a hub with one radial node: copies turn about its axis");
                Assert.That(leg.Attachment.OwnNodeId, Is.EqualTo("radial_0"));
                Assert.That(leg.Attachment.RadialAngle, Is.EqualTo(MathD.WrapPi(j * System.Math.PI / 2)).Within(1e-12));
                group = j == 0 ? leg.SymmetryGroup : group;
                Assert.That(leg.SymmetryGroup, Is.EqualTo(group).And.Not.EqualTo(0));

                // The leg's node sits 0.1 m inside its origin: origin at 1.1 m from the axis, at 90° steps.
                geometry.TryGetPlacement(leg.InstanceId, out DerivedPlacement placement);
                double angle = j * System.Math.PI / 2;
                Assert.That(Vector3d.Distance(placement.Position, new Vector3d(1.1 * System.Math.Cos(angle), 1.1 * System.Math.Sin(angle), 0)), Is.LessThan(1e-12));
                Assert.That(Vector3d.Angle(placement.Rotation.Rotate(Vector3d.UnitX), new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0)), Is.LessThan(1e-9));
            }

            editor.Rotate(result.AffectedInstanceIds[2], 1, EditScope.SymmetrySet);
            foreach (int id in result.AffectedInstanceIds)
            {
                editor.Design.TryGetPart(id, out DesignPart leg);
                Assert.That(leg.Attachment.RollSteps, Is.EqualTo(1), "rotating one rotates the set");
            }

            editor.DeleteSubAssembly(result.AffectedInstanceIds[1], EditScope.SymmetrySet);
            Assert.That(editor.Design.Parts.Count, Is.EqualTo(1), "deleting one deletes the set");
        }

        [Test]
        public void SymmetryTwo_OnARadialRing_UsesTheDeclaredNodes()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Tank);

            EditResult result = rig.Editor.AddPart(P.Leg, "radial_0", new AttachTarget(0, "radial_0"), 2);

            rig.Editor.Design.TryGetPart(result.AffectedInstanceIds[1], out DesignPart copy);
            Assert.That(copy.Attachment.ParentNodeId, Is.EqualTo("radial_1"));
            Assert.That(copy.Attachment.RadialAngle, Is.EqualTo(0));
        }

        [Test]
        public void EngineCluster_FillsEveryFreePositionOfTheRing_CentreApart()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Mount);
            editor.AddPart(P.MiniEngine, "stack_top", new AttachTarget(0, "engine_3"), 1);

            EditResult ring = editor.FillEngineCluster(P.MiniEngine, 0, "engine_1");
            Assert.That(ring.AffectedInstanceIds.Count, Is.EqualTo(3), "engine_3 was taken: the other three of the ring");
            var nodes = new List<string>();
            foreach (int id in ring.AffectedInstanceIds)
            {
                editor.Design.TryGetPart(id, out DesignPart engine);
                nodes.Add(engine.Attachment.ParentNodeId);
            }

            Assert.That(nodes, Is.EqualTo(new[] { "engine_1", "engine_2", "engine_4" }));

            EditResult centre = editor.FillEngineCluster(P.MiniEngine, 0, "engine_0");
            Assert.That(centre.AffectedInstanceIds.Count, Is.EqualTo(1));
            Assert.That(editor.FillEngineCluster(P.MiniEngine, 0, "engine_2").Refusal, Is.EqualTo(EditRefusal.NoFreeEnginePosition));
            Assert.That(editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "engine_0"), 1).Refusal, Is.EqualTo(EditRefusal.WrongNodeKind),
                "an engine position takes engines only");
        }

        [Test]
        public void MakeRoot_ReversesThePath_AndMovesNothing()
        {
            var rig = new AssemblyRig();
            VehicleDesign lv1 = rig.Lv1();
            rig.Editor.Load(lv1);
            DesignGeometry before = rig.Geometry.Derive(lv1);

            Assert.That(rig.Editor.MakeRoot(TestVehicles.Lv1Mount).IsApplied, Is.True);
            DesignGeometry after = rig.Geometry.Derive(rig.Editor.Design);

            before.TryGetPlacement(TestVehicles.Lv1Mount, out DerivedPlacement oldMount);
            foreach (DesignPart part in lv1.Parts)
            {
                before.TryGetPlacement(part.InstanceId, out DerivedPlacement a);
                after.TryGetPlacement(part.InstanceId, out DerivedPlacement b);
                // The frame's origin moves to the new root; relative placements do not change.
                Assert.That(Vector3d.Distance(a.Position - oldMount.Position, b.Position), Is.LessThan(1e-9), part.PartId);
            }

            Assert.That(rig.Editor.Design.Stages.Count, Is.EqualTo(lv1.Stages.Count));
        }

        [Test]
        public void PartLimit_RefusesThePartBeyondIt()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Strut);
            int last = 0;
            for (int i = 1; i < rig.Settings.PartLimit; i++)
            {
                EditResult added = editor.AddPart(P.Strut, "stack_top", new AttachTarget(last, "stack_bottom"), 1);
                Assert.That(added.IsApplied, Is.True, "part " + i);
                last = added.AffectedInstanceIds[0];
            }

            Assert.That(editor.AddPart(P.Strut, "stack_top", new AttachTarget(last, "stack_bottom"), 1).Refusal, Is.EqualTo(EditRefusal.PartLimitReached));
            Assert.That(editor.AddLoose(P.Strut).IsApplied, Is.True, "loose parts are not the vehicle's");
        }

        [Test]
        public void AutoRestaging_KeepsAConditionWithItsStage_WhenEarlierStagesGo()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.Load(rig.Lv1());
            editor.ResetToAuto();
            int upper = editor.Design.StageOf(TestVehicles.Lv1UpperEngine);
            Assert.That(upper, Is.EqualTo(3), "LV-1: ignite, release, separate, ignite the upper stage, jettison");
            editor.SetStageCondition(upper, StageCondition.Vacuum(TestBodies.Moon));

            // The mount goes: its boosters fall loose, so the ignition and release stages before the upper stage go too.
            Assert.That(editor.DeletePart(TestVehicles.Lv1Mount, EditScope.ThisPart).IsApplied, Is.True);

            VehicleDesign design = editor.Design;
            int now = design.StageOf(TestVehicles.Lv1UpperEngine);
            Assert.That(now, Is.LessThan(upper), "the upper stage moved up the list");
            for (int s = 0; s < design.Stages.Count; s++)
            {
                Assert.That(design.Stages[s].Condition, Is.EqualTo(s == now ? StageCondition.Vacuum(TestBodies.Moon) : StageCondition.Auto),
                    "the condition stays with the stage's parts, not its old index (stage " + s + ")");
            }
        }

        [Test]
        public void MakeRoot_OfALoosePart_IsRefusedAsNotConnected()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);
            int loose = rig.Editor.AddLoose(P.Tank).AffectedInstanceIds[0];

            Assert.That(rig.Editor.MakeRoot(loose).Refusal, Is.EqualTo(EditRefusal.NotConnected));
        }

        [Test]
        public void Names_StayWithinTheLimit_AndCopiesAreCutToFit()
        {
            string long60 = new string('x', 60);
            Assert.That(DesignNames.Copy(long60, 1), Has.Length.EqualTo(DesignNames.MaxLength).And.EndsWith(" copy"));
            Assert.That(DesignNames.Copy(long60, 12), Has.Length.EqualTo(DesignNames.MaxLength).And.EndsWith(" copy 12"));
            Assert.That(DesignNames.Copy("LV-1", 2), Is.EqualTo("LV-1 copy 2"));
            Assert.That(DesignNames.Copy("  ", 1), Is.EqualTo(DesignNames.Untitled + " copy"));

            var rig = new AssemblyRig();
            Assert.That(rig.Editor.Rename(new string('n', DesignNames.MaxLength + 1)).Refusal, Is.EqualTo(EditRefusal.InvalidValue));
            Assert.That(rig.Editor.Rename("  Lander  ").IsApplied && rig.Editor.Design.Name == "Lander", Is.True);
        }

        static KeyValuePair<string, Func<EditResult>> Op(string name, Func<EditResult> run) => new KeyValuePair<string, Func<EditResult>>(name, run);
    }
}
