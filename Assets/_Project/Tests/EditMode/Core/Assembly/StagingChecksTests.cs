using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Tests.EditMode.Core.Support;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>Each staging check fires on a minimal bad design and none fires on LV-1.</summary>
    public sealed class StagingChecksTests
    {
        [Test]
        public void Lv1_HasNoStagingIssue()
        {
            var rig = new AssemblyRig();
            Assert.That(rig.StagingChecks.Check(rig.Lv1()), Is.Empty);
        }

        [Test]
        public void EngineBelowTheDecouplerItFires()
        {
            var rig = new AssemblyRig();
            TwoStageStack(rig.Editor);
            Assert.That(rig.Editor.MoveToStage(4, rig.Editor.Design.StageOf(2), EditScope.ThisPart).IsApplied, Is.True);

            StagingIssue issue = Single(rig, StagingCheckId.EngineBelowDecouplerLitInItsStage);
            Assert.That(issue.PartInstanceIds, Is.EqualTo(new[] { 4 }));
            Assert.That(issue.Severity, Is.EqualTo(CheckSeverity.Caution));
        }

        [Test]
        public void EngineAboveADecouplerLitEarlier()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.MoveToStage(TestVehicles.Lv1UpperEngine, 0, EditScope.ThisPart);

            StagingIssue issue = Single(rig, StagingCheckId.EngineAboveDecouplerLitEarlier);
            Assert.That(issue.PartInstanceIds, Is.EqualTo(new[] { TestVehicles.Lv1UpperEngine }));
            Assert.That(issue.StageIndex, Is.EqualTo(0));
            Assert.That(issue.OtherStageIndex, Is.EqualTo(rig.Editor.Design.StageOf(TestVehicles.Lv1Interstage)));
        }

        [Test]
        public void ChutesBeforeTheCapsuleSeparates()
        {
            var rig = new AssemblyRig();
            TwoStageStack(rig.Editor);
            rig.Editor.AddPart(P.Chute, "stack_bottom", new AttachTarget(0, "stack_top"), 1);
            rig.Editor.MoveToStage(5, 0, EditScope.ThisPart);

            StagingIssue issue = Single(rig, StagingCheckId.ChutesBeforeCapsuleSeparation);
            Assert.That(issue.PartInstanceIds, Is.EqualTo(new[] { 5 }));
        }

        [Test]
        public void ChutesBeforeTheHeatShieldGoes()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Pod);
            editor.AddPart(P.HeatShield, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            editor.AddPart(P.Tank, "stack_top", new AttachTarget(1, "stack_bottom"), 1);
            editor.AddPart(P.Engine, "stack_top", new AttachTarget(2, "stack_bottom"), 1);
            editor.AddPart(P.Chute, "stack_bottom", new AttachTarget(0, "stack_top"), 1);
            Assert.That(Has(rig, StagingCheckId.ChutesBeforeHeatShieldJettison), Is.False, "auto-staging deploys chutes last");
            editor.MoveToStage(4, 0, EditScope.ThisPart);

            Assert.That(Has(rig, StagingCheckId.ChutesBeforeHeatShieldJettison), Is.True);
        }

        [Test]
        public void FairingInTheLiftOffStage()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.MoveToStage(TestVehicles.Lv1Fairing, 0, EditScope.ThisPart);

            Assert.That(Single(rig, StagingCheckId.FairingInLiftOffStage).PartInstanceIds, Is.EqualTo(new[] { TestVehicles.Lv1Fairing }));
        }

        [Test]
        public void ActivatablePartUnstaged()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.Unstage(TestVehicles.Lv1Fairing, EditScope.ThisPart);

            Assert.That(Single(rig, StagingCheckId.ActivatablePartUnstaged).PartInstanceIds, Is.EqualTo(new[] { TestVehicles.Lv1Fairing }));
            Assert.That(rig.Editor.Design.AutoStaging, Is.False);
        }

        [Test]
        public void ClampsUnstaged_IsABlocker()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.Unstage(TestVehicles.Lv1Mount, EditScope.ThisPart);

            StagingIssue issue = Single(rig, StagingCheckId.ClampsUnstaged);
            Assert.That(issue.Severity, Is.EqualTo(CheckSeverity.Blocker));
            Assert.That(Has(rig, StagingCheckId.ActivatablePartUnstaged), Is.False, "clamps have their own check");
        }

        /// <summary>Pod(0) ← tank(1) ← decoupler(2) ← tank(3) ← engine(4): auto stages [engine], [decoupler].</summary>
        static void TwoStageStack(VehicleDesignEditor editor)
        {
            editor.AddRoot(P.Pod);
            editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            editor.AddPart(P.Decoupler, "stack_top", new AttachTarget(1, "stack_bottom"), 1);
            editor.AddPart(P.Tank, "stack_top", new AttachTarget(2, "stack_bottom"), 1);
            editor.AddPart(P.Engine, "stack_top", new AttachTarget(3, "stack_bottom"), 1);
            Assert.That(editor.Design.Stages.Count, Is.EqualTo(2));
            Assert.That(editor.Design.Stages[0].PartInstanceIds, Is.EqualTo(new[] { 4 }));
            Assert.That(editor.Design.Stages[1].PartInstanceIds, Is.EqualTo(new[] { 2 }));
        }

        static StagingIssue Single(AssemblyRig rig, StagingCheckId id)
        {
            var found = new List<StagingIssue>();
            foreach (StagingIssue issue in rig.StagingChecks.Check(rig.Editor.Design))
            {
                if (issue.Id == id)
                {
                    found.Add(issue);
                }
            }

            Assert.That(found.Count, Is.EqualTo(1), id.ToString());
            return found[0];
        }

        static bool Has(AssemblyRig rig, StagingCheckId id)
        {
            foreach (StagingIssue issue in rig.StagingChecks.Check(rig.Editor.Design))
            {
                if (issue.Id == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
