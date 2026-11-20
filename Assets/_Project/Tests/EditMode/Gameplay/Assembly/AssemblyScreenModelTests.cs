using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;

namespace Spatium.Tests.EditMode.Gameplay.Assembly
{
    /// <summary>
    /// The assembly screen's read model over a fake Core: blockers disable Launch and the first one is named (UX §9); the
    /// expensive analysis runs once per design revision or target change, never per frame, and a tweak preview re-evaluates
    /// only the stage figures; the Δv strip maps each target leg to the stages Core poured into it, to scale (UX §8).
    /// </summary>
    public sealed class AssemblyScreenModelTests
    {
        static VehicleDesign OnePart(string name) =>
            new VehicleDesign(name, new[] { new DesignPart(0, "tank", null, null, 0) }, 0, null, true, 1, 1);

        static ChecklistItem Item(ChecklistItemId id, CheckSeverity severity) => new ChecklistItem(id, severity, null, null);

        static StageReadout Stage(int index, double deltaV) =>
            new StageReadout(index, null, true, default, deltaV, deltaV, deltaV, 1e6, 1.2, 3.0, 100, 1e5, 4e4, 6e4, 1e4, null);

        [Test]
        public void A_blocker_disables_launch_and_the_first_blocker_is_named()
        {
            var core = new FakeAssemblyCore
            {
                // Core orders blockers first; the model must still take the first blocker, not the first item.
                Checklist = new DesignChecklist(new[]
                {
                    Item(ChecklistItemId.NoEngineInFirstStage, CheckSeverity.Blocker),
                    Item(ChecklistItemId.LiftOffTwrBelowOne, CheckSeverity.Blocker),
                    Item(ChecklistItemId.DeltaVShortOfTarget, CheckSeverity.Caution),
                }),
            };
            core.Edit(OnePart("v"));
            var model = new AssemblyScreenModel(core, core, core, core, new LaunchReadiness(core, core));

            model.Refresh();

            Assert.That(model.CanLaunch, Is.False);
            Assert.That(model.FirstBlocker, Is.Not.Null);
            Assert.That(model.FirstBlocker.Id, Is.EqualTo(ChecklistItemId.NoEngineInFirstStage));

            core.Checklist = new DesignChecklist(new[] { Item(ChecklistItemId.DeltaVShortOfTarget, CheckSeverity.Caution) });
            core.Edit(OnePart("v2"));
            model.Refresh();

            Assert.That(model.CanLaunch, Is.True, "cautions alone never block");
            Assert.That(model.FirstBlocker, Is.Null);
        }

        [Test]
        public void An_empty_hall_cannot_launch_even_with_an_empty_checklist()
        {
            var core = new FakeAssemblyCore();
            var model = new AssemblyScreenModel(core, core, core, core, new LaunchReadiness(core, core));

            model.Refresh();

            Assert.That(model.HasVehicle, Is.False);
            Assert.That(model.CanLaunch, Is.False);
        }

        [Test]
        public void The_analysis_runs_only_when_the_design_revision_or_the_target_changes()
        {
            var core = new FakeAssemblyCore();
            core.Edit(OnePart("v"));
            var model = new AssemblyScreenModel(core, core, core, core, new LaunchReadiness(core, core));

            for (int frame = 0; frame < 10; frame++)
            {
                model.Present(1f / 60f);
            }

            Assert.That(core.AnalysisRuns, Is.EqualTo(2), "ten quiet frames: one analysis and one launch-readiness check");

            core.Edit(OnePart("v2"));
            model.Present(1f / 60f);
            model.Present(1f / 60f);
            Assert.That(core.AnalysisRuns, Is.EqualTo(4), "one edit, one more analysis and readiness check");

            model.SetTarget(MissionTargetCatalog.Leo200);
            model.SetTarget(MissionTargetCatalog.Leo200);
            model.Present(1f / 60f);
            Assert.That(core.AnalysisRuns, Is.EqualTo(5), "a new target re-analyses once (readiness does not depend on it); the same target again does not");
            Assert.That(core.LastTarget, Is.SameAs(MissionTargetCatalog.Leo200));

            // A slider drag previews the stage figures without analysing or committing.
            var preview = new StagePerformance(new[] { Stage(0, 1234) }, null, 1, 1, 1234, 1234, 1.5, 0, null);
            core.PreviewStages = preview;
            model.ShowPreview(OnePart("dragged"));
            model.Present(1f / 60f);
            Assert.That(model.IsPreviewing, Is.True);
            Assert.That(model.Stages, Is.SameAs(preview));
            Assert.That(core.AnalysisRuns, Is.EqualTo(5), "a preview never runs the analysis");

            // The release commits an edit: the preview ends and the design is analysed once.
            core.Edit(OnePart("committed"));
            model.Present(1f / 60f);
            Assert.That(model.IsPreviewing, Is.False);
            Assert.That(core.AnalysisRuns, Is.EqualTo(7));
        }

        [Test]
        public void The_budget_strip_maps_each_leg_to_the_stages_that_fly_it_to_scale()
        {
            // Legs 3 000 + 2 000 + 1 000 = 6 000 m/s; stages S1 3 500 + S2 2 000 = 5 500 m/s, poured in order:
            // leg A ← S1 3 000; leg B ← S1 500 + S2 1 500; leg C ← S2 500, 500 short.
            var target = new MissionTargetDefinition("t", "Test", new[]
            {
                new MissionLegDefinition("a", "Leg A", 3000), new MissionLegDefinition("b", "Leg B", 2000), new MissionLegDefinition("c", "Leg C", 1000),
            }, true);
            var budget = new DeltaVBudget(target, new[]
            {
                new LegCoverage(target.Legs[0], new[] { new StageShare(0, 3000) }, 0),
                new LegCoverage(target.Legs[1], new[] { new StageShare(0, 500), new StageShare(1, 1500) }, 0),
                new LegCoverage(target.Legs[2], new[] { new StageShare(1, 500) }, 500),
            }, 6000, 5500);
            var stages = new StagePerformance(new[] { Stage(0, 3500), Stage(1, 2000) }, null, 1e5, 4e4, 5500, 5500, 1.2, 0, null);

            BudgetStrip strip = BudgetStripBuilder.Build(budget, stages);

            Assert.That(strip.Legs.Count, Is.EqualTo(3));
            Assert.That(strip.Legs[0].StageIndices, Is.EqualTo(new[] { 0 }));
            Assert.That(strip.Legs[1].StageIndices, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(strip.Legs[2].StageIndices, Is.EqualTo(new[] { 1 }));
            Assert.That(strip.Legs[2].Shortfall, Is.EqualTo(500));
            Assert.That(strip.Shortfall, Is.EqualTo(500));

            Assert.That(strip.Legs[1].Start, Is.EqualTo(3000.0 / 6000).Within(1e-12));
            Assert.That(strip.Legs[1].Width, Is.EqualTo(2000.0 / 6000).Within(1e-12));
            Assert.That(strip.Stages.Count, Is.EqualTo(2));
            Assert.That(strip.Stages[1].Start, Is.EqualTo(3500.0 / 6000).Within(1e-12));
            Assert.That(strip.AvailableEnd, Is.EqualTo(5500.0 / 6000).Within(1e-12));
            Assert.That(strip.RequiredEnd, Is.EqualTo(1.0).Within(1e-12));
        }
    }
}
