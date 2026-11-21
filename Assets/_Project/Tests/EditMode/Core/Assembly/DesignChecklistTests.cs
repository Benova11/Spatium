using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Tests.EditMode.Core.Support;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;
using V = Spatium.Tests.EditMode.Core.Support.TestVehicles;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>Each blocking item on a minimal failing design; LV-1 is launchable.</summary>
    public sealed class DesignChecklistTests
    {
        [Test]
        public void Lv1_HasNoBlocker()
        {
            var rig = new AssemblyRig();
            DesignChecklist checklist = Evaluate(rig, rig.Lv1());
            Assert.That(checklist.BlockerCount, Is.EqualTo(0), Describe(checklist));
        }

        [Test]
        public void EmptyHall_AnalysesWithoutAVehicle_AndHasNoItems()
        {
            var rig = new AssemblyRig();
            DesignReadout readout = rig.Analysis.Analyse(VehicleDesign.Empty("Untitled vehicle 1"), rig.Targets.LowOrbit);
            Assert.That(readout.PartCount, Is.EqualTo(0));
            Assert.That(readout.Centres.HasThrust, Is.False);
            Assert.That(readout.Connections, Is.Empty);
            Assert.That(rig.Checklist.Evaluate(readout).Items, Is.Empty);
        }

        [Test]
        public void ConnectionOverItsDesignLimit_IsACaution()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);
            rig.Editor.AddPart(P.WeakStrut, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            rig.Editor.AddPart(P.Clamp, "stack_top", new AttachTarget(1, "stack_bottom"), 1);

            // On the pad the clamp holds the stack: the pod's weight crosses the weak joint in compression, 1000 kg × g0 =
            // 9.8 kN against a 12 kN failure load: 82 % of failure, 114 % of the design limit (failure / 1.4).
            DesignChecklist checklist = Evaluate(rig, rig.Editor.Design);
            ChecklistItem item = checklist.Find(ChecklistItemId.ConnectionOverDesignLimit);
            Assert.That(item, Is.Not.Null);
            Assert.That(item.Severity, Is.EqualTo(CheckSeverity.Caution));
            double utilisation = P.PodMass * Spatium.Core.Math.PhysicalConstants.StandardGravity / P.WeakStrutCompression;
            Assert.That(item.ValueOf(CheckValueKeys.Utilisation), Is.EqualTo(utilisation).Within(1e-9).Percent);
            Assert.That(item.ValueOf(CheckValueKeys.DesignUtilisation), Is.EqualTo(utilisation * Spatium.Core.Structure.StructuralLimitRules.UltimateFactor).Within(1e-9).Percent);
            Assert.That(checklist.Find(ChecklistItemId.ConnectionOverLimit), Is.Null);
        }

        [Test]
        public void NoCommandPart()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Tank);
            rig.Editor.AddPart(P.Engine, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            AssertBlocker(rig, ChecklistItemId.NoCommandPart);
        }

        [Test]
        public void NoEngineInTheFirstStage()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);
            rig.Editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            rig.Editor.AddPart(P.Clamp, "stack_top", new AttachTarget(1, "stack_bottom"), 1);
            AssertBlocker(rig, ChecklistItemId.NoEngineInFirstStage);
        }

        /// <summary>
        /// LV-1 with its nine boosters deleted: S1 ignites nothing, and the first thrust is the upper stage's, far above the
        /// CoM (its line points away from it, 180°). The blocker says why; no unbalanced-thrust caution is raised.
        /// </summary>
        [Test]
        public void WithoutAnEngineInS1_TheUpperStagesThrustLineIsNotJudged()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            for (int id = V.Lv1FirstBooster; id < V.Lv1FirstBooster + 9; id++)
            {
                rig.Editor.DeletePart(id, EditScope.ThisPart);
            }

            DesignReadout readout = rig.Analysis.Analyse(rig.Editor.Design, MissionTargetDefinition.None);
            Assert.That(readout.Centres.HasThrust, Is.True, "the upper stage is the first propulsive stage");
            Assert.That(readout.Centres.ThrustLineOffset, Is.GreaterThan(readout.Centres.GimbalRange));
            DesignChecklist checklist = rig.Checklist.Evaluate(readout);
            Assert.That(Ids(checklist), Has.Member(ChecklistItemId.NoEngineInFirstStage), Describe(checklist));
            Assert.That(Ids(checklist), Has.No.Member(ChecklistItemId.UnbalancedThrust), Describe(checklist));
        }

        static List<ChecklistItemId> Ids(DesignChecklist checklist)
        {
            var ids = new List<ChecklistItemId>();
            foreach (ChecklistItem item in checklist.Items)
            {
                ids.Add(item.Id);
            }

            return ids;
        }

        [Test]
        public void LiftOffTwrBelowOne_ReportsTheTwr()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);
            int last = 0;
            for (int i = 0; i < 3; i++)
            {
                last = rig.Editor.AddPart(P.Tank, "stack_top", new AttachTarget(last, "stack_bottom"), 1).AffectedInstanceIds[0];
            }

            rig.Editor.AddPart(P.Engine, "stack_top", new AttachTarget(last, "stack_bottom"), 1);
            ChecklistItem item = AssertBlocker(rig, ChecklistItemId.LiftOffTwrBelowOne);

            // Thrust at sea level F_vac·Isp_sl/Isp_vac over mass × μ/R² of the test Earth.
            double mass = P.PodMass + 3 * (P.TankDry + P.TankLox + P.TankRp1) + P.EngineMass;
            double g = TestBodies.EarthMu / (TestBodies.EarthRadius * TestBodies.EarthRadius);
            Assert.That(item.ValueOf(CheckValueKeys.Twr), Is.EqualTo(P.EngineThrust * P.EngineIspSl / P.EngineIspVac / (mass * g)).Within(1e-9).Percent);
        }

        /// <summary>
        /// An ascent stage after lift-off, up to the payload marker, lighting below 0.5 Earth g draws a caution with its stage and
        /// T/W (T10 review). The test launcher's second stage (S2, index 1; the interstage drops with S1) lights at
        /// M = capsule 10 t + tank 4 t + LOX 70 t + RP-1 30 t + engine 1 t = 115 t with F_vac = 930 kN (in flight: vacuum), so its
        /// thrust limit λ sets T/W = λ·F_vac / (M·g), g = μ/R² of the test Earth: 0.45 is one caution with that T/W, 0.55 none.
        /// </summary>
        [Test]
        public void WeakAscentStage_AtTwr045_IsOneCautionWithItsStageAndTwr()
        {
            List<ChecklistItem> weak = WeakStageItems(0.45, out string described);
            Assert.That(weak.Count, Is.EqualTo(1), described);
            Assert.That(weak[0].Severity, Is.EqualTo(CheckSeverity.Caution));
            Assert.That(weak[0].ValueOf(CheckValueKeys.Stage), Is.EqualTo(1), "S2");
            Assert.That(weak[0].ValueOf(CheckValueKeys.Twr), Is.EqualTo(0.45).Within(1e-9));
        }

        [Test]
        public void WeakAscentStage_AtTwr055_IsNoCaution()
        {
            Assert.That(WeakStageItems(0.55, out string described), Is.Empty, described);
        }

        /// <summary>The test launcher with S2 limited to <paramref name="thrustToWeight"/> at ignition: its weak-stage items.</summary>
        static List<ChecklistItem> WeakStageItems(double thrustToWeight, out string described)
        {
            var parts = new List<Spatium.Core.Vehicles.PartDefinition>(AssemblyTestParts.Definitions());
            parts.AddRange(V.Definitions());
            var rig = new AssemblyRig(new Spatium.Core.Vehicles.PartCatalog(parts));
            Assert.That(rig.Settings.WeakStageThrustToWeight, Is.EqualTo(0.5), "the cases straddle the checklist's threshold");
            rig.Editor.Load(rig.Converter.FromBlueprint(V.TwoStageLauncher()));
            double massAtIgnition = V.CapsuleMass + V.S2TankDry + V.S2Lox + V.S2Rp1 + V.S2EngineDry;
            double g = TestBodies.EarthMu / (TestBodies.EarthRadius * TestBodies.EarthRadius);
            rig.Editor.SetThrustLimit(V.S2Engine, thrustToWeight * massAtIgnition * g / V.S2Thrust, EditScope.ThisPart);

            DesignChecklist checklist = Evaluate(rig, rig.Editor.Design);
            described = Describe(checklist);
            var weak = new List<ChecklistItem>();
            foreach (ChecklistItem item in checklist.Items)
            {
                if (item.Id == ChecklistItemId.WeakAscentStage)
                {
                    weak.Add(item);
                }
            }

            return weak;
        }

        /// <summary>
        /// The ascent leg follows the lift-off T/W (2,300/ψ₀ − 120 m/s on top of the ideal); below ψ₀ 1.1 the budget is beyond the
        /// estimate and the checklist says so instead of quoting a number.
        /// </summary>
        [Test]
        public void AscentLeg_FollowsTheLiftOffTwr_AndBelowTheFloorIsACaution()
        {
            var rig = new AssemblyRig();
            var calculator = new DeltaVBudgetCalculator();
            DeltaVBudget lv1Like = calculator.Assign(new StagePerformance(null, null, 0, 0, 0, 0, 1.44, 0, null), rig.Targets.LowOrbit);
            Assert.That(lv1Like.Required, Is.EqualTo(rig.Targets.AscentToOrbit + 2300.0 / 1.44 - 120.0).Within(1e-9));
            Assert.That(lv1Like.BeyondEstimate, Is.False);

            DeltaVBudget weak = calculator.Assign(new StagePerformance(null, null, 0, 0, 0, 0, 1.05, 0, null), rig.Targets.LowOrbit);
            Assert.That(weak.BeyondEstimate, Is.True);
            Assert.That(weak.EstimateFloor, Is.EqualTo(1.1));
        }

        [Test]
        public void LooseParts_ListsThem()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            int loose = rig.Editor.AddLoose(P.Strut).AffectedInstanceIds[0];
            Assert.That(AssertBlocker(rig, ChecklistItemId.LooseParts).PartInstanceIds, Is.EqualTo(new[] { loose }));
        }

        [Test]
        public void EmptyStaging()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);
            AssertBlocker(rig, ChecklistItemId.EmptyStaging);
        }

        [Test]
        public void ClampsUnstaged_BlocksThroughTheStagingCheck()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.Unstage(TestVehicles.Lv1Mount, EditScope.ThisPart);
            DesignChecklist checklist = Evaluate(rig, rig.Editor.Design);
            ChecklistItem item = checklist.Find(ChecklistItemId.StagingIssue);
            Assert.That(item, Is.Not.Null);
            Assert.That(item.StagingCheck, Is.EqualTo(StagingCheckId.ClampsUnstaged));
            Assert.That(item.Severity, Is.EqualTo(CheckSeverity.Blocker));
        }

        [Test]
        public void PartLimitExceeded()
        {
            var rig = new AssemblyRig();
            var parts = new List<DesignPart> { new DesignPart(0, P.Strut, DesignAttachment.None, PartTweaks.Default, 0) };
            for (int i = 1; i <= rig.Settings.PartLimit; i++)
            {
                parts.Add(new DesignPart(i, P.Strut, new DesignAttachment(i - 1, "stack_bottom", "stack_top", 0, 0, 0), PartTweaks.Default, 0));
            }

            var design = new VehicleDesign("Too many", parts, 0, new DesignStage[0], true, 0, 1);
            ChecklistItem item = AssertBlocker(rig, design, ChecklistItemId.PartLimitExceeded);
            Assert.That(item.ValueOf(CheckValueKeys.Count), Is.EqualTo(rig.Settings.PartLimit + 1));
        }

        [Test]
        public void MissingPart_LoadsAsAPlaceholder_AndBlocks()
        {
            var rig = new AssemblyRig();
            rig.Catalog.Register("gone", 750);
            var parts = new List<DesignPart>
            {
                new DesignPart(0, P.Pod, DesignAttachment.None, PartTweaks.Default, 0),
                new DesignPart(1, "gone", new DesignAttachment(0, "stack_bottom", "stack_top", 0, 0, 0), PartTweaks.Default, 0),
                new DesignPart(2, P.Engine, new DesignAttachment(1, "stack_bottom", "stack_top", 0, 0, 0), PartTweaks.Default, 0),
            };
            var design = new VehicleDesign("Missing", parts, 0, new DesignStage[0], true, 0, 1);

            DesignReadout readout = rig.Analysis.Analyse(design, MissionTargetDefinition.None);
            Assert.That(readout.Performance.MassDry, Is.EqualTo(P.PodMass + 750 + P.EngineMass).Within(1e-9), "the placeholder weighs its recorded mass");
            Assert.That(AssertBlocker(rig, design, ChecklistItemId.MissingPart).PartInstanceIds, Is.EqualTo(new[] { 1 }));
        }

        static ChecklistItem AssertBlocker(AssemblyRig rig, ChecklistItemId id) => AssertBlocker(rig, rig.Editor.Design, id);

        static ChecklistItem AssertBlocker(AssemblyRig rig, VehicleDesign design, ChecklistItemId id)
        {
            DesignChecklist checklist = Evaluate(rig, design);
            ChecklistItem item = checklist.Find(id);
            Assert.That(item, Is.Not.Null, id + " missing: " + Describe(checklist));
            Assert.That(item.Severity, Is.EqualTo(CheckSeverity.Blocker));
            Assert.That(checklist.CanLaunch, Is.False);
            return item;
        }

        [Test]
        public void LaunchReadiness_RefusesAnEmptyHallAndBlockers_AndPassesLv1()
        {
            var rig = new AssemblyRig();
            var readiness = new LaunchReadiness(rig.Analysis, rig.Checklist);

            Assert.That(readiness.Check(VehicleDesign.Empty("Untitled vehicle")).Refusal, Is.EqualTo(LaunchRefusal.EmptyHall));
            LaunchVerdict lv1 = readiness.Check(rig.Lv1());
            Assert.That(lv1.IsAllowed, Is.True, Describe(lv1.Checklist));

            rig.Editor.Load(rig.Lv1());
            rig.Editor.AddLoose(P.Strut);
            LaunchVerdict loose = readiness.Check(rig.Editor.Design);
            Assert.That(loose.Refusal, Is.EqualTo(LaunchRefusal.Blockers));
            Assert.That((bool)loose, Is.False);
            Assert.That(loose.Checklist.BlockerCount, Is.GreaterThan(0));
        }

        static DesignChecklist Evaluate(AssemblyRig rig, VehicleDesign design) =>
            rig.Checklist.Evaluate(rig.Analysis.Analyse(design, MissionTargetDefinition.None));

        static string Describe(DesignChecklist checklist)
        {
            var text = new System.Text.StringBuilder();
            foreach (ChecklistItem item in checklist.Items)
            {
                text.Append(item.Id).Append('/').Append(item.Severity).Append(' ');
            }

            return text.ToString();
        }
    }
}
