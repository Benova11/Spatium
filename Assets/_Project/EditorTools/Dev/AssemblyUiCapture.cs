using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Flow;
using Spatium.Meta.Crafts;
using Spatium.UI.Assembly;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Object = UnityEngine.Object;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <see cref="AssemblyCapture"/>'s UI scenarios: <c>assembly_ui</c> drives the assembly screen through its command
    /// interfaces on the stock LV-1 copy — the full screen, the catalogue hover card, a tank at 50 % with the stage Δv before and
    /// after, a staging mistake's badge, the checklist blocking Launch without engines, the overlays, the craft browser, and a
    /// save → reopen round trip — and logs the read-outs as the screen shows them beside Core's own analysis, so they can be
    /// compared. <c>entry_ui</c> logs the entry screen.
    /// </summary>
    static class AssemblyUiCapture
    {
        const string RoundTripName = "PlayCapture round trip";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static void Build(Action<Action, int> then, Action<string> shot, Action openLv1, Func<IObjectResolver> hall)
        {
            T Get<T>() => hall().Resolve<T>();
            int tank = -1, deleted = 0;

            openLv1();
            then(() => Get<IAssemblyScreenCommands>().SelectTargetById("leo_200"), 30);
            then(() => Log(hall(), "LV-1 copy, target LEO 200 km"), 10);
            shot("01_full_screen");

            then(() => Get<IAssemblyUiCommands>().HoverCard("engine_booster"), 2);
            shot("02_catalogue_hover_card");

            then(() =>
            {
                Get<IAssemblyUiCommands>().HoverCard(null);
                tank = FirstPart(hall(), "tank_3m7_l16");
                Get<IAssemblyCommands>().Select(tank);
                LogStages(hall(), "before the fill");
            }, 2);
            then(() =>
            {
                Get<IPartDetailsQuery>().TryDescribe(Get<IVehicleDesignSource>().Design, tank, out PartDetails details);
                for (int i = 0; i < details.Resources.Count; i++)
                {
                    Get<IAssemblyScreenCommands>().SetFill(tank, details.Resources[i].Resource, 0.5);
                }
            }, 2);
            then(() => LogStages(hall(), "tank " + tank + " filled to 50 %"), 4);
            shot("03_part_panel_fill_50");

            then(() =>
            {
                Get<IAssemblyCommands>().Undo();
                Get<IAssemblyCommands>().Undo();
                Get<IAssemblyCommands>().Select(-1);
                int fairing = FirstPart(hall(), "fairing_3m7");
                Get<IAssemblyScreenCommands>().MoveToStage(fairing, 0);
            }, 2);
            then(() => LogChecklist(hall(), "fairing moved into S1"), 4);
            shot("04_staging_check_badge");

            then(() =>
            {
                Get<IAssemblyCommands>().Undo();
                // Every booster (a stock blueprint's engines may not share a symmetry group): one delete per remaining set.
                for (int engine = FirstPart(hall(), "engine_booster"); engine >= 0 && deleted < 16; engine = FirstPart(hall(), "engine_booster"))
                {
                    Get<IAssemblyCommands>().Select(engine);
                    Get<IAssemblyCommands>().DeleteSelected();
                    deleted++;
                }
            }, 2);
            then(() => LogChecklist(hall(), "boosters deleted"), 4);
            shot("05_checklist_blocker_launch_disabled");

            then(() =>
            {
                for (int i = 0; i < deleted; i++)
                {
                    Get<IAssemblyCommands>().Undo();
                }

                Get<IAssemblyCommands>().Select(-1);
                Get<IAssemblyUiCommands>().ToggleCentresOverlay();
                Get<IAssemblyCameraCommands>().ResetView();
            }, 2);
            then(() => LogCentres(hall()), 4);
            shot("06_overlays_centres_ruler");

            then(() =>
            {
                Get<IAssemblyUiCommands>().ToggleCentresOverlay();
                Get<IAssemblyUiCommands>().OpenBrowser();
            }, 2);
            shot("07_craft_browser");

            then(() =>
            {
                Get<IAssemblyUiCommands>().CloseBrowser();
                RoundTrip(hall()).Forget();
            }, 2);
            then(() => { }, 90);
            shot("08_after_round_trip");
        }

        public static void LogEntry(IObjectResolver entry)
        {
            IEntryCommands commands = entry.Resolve<IEntryCommands>();
            var labels = new StringBuilder();
            UIDocument document = Object.FindAnyObjectByType<UIDocument>();
            document?.rootVisualElement.Query<Button>().ForEach(b => labels.Append('[').Append(b.text).Append("] "));
            Debug.Log($"PlayCapture: entry screen — stock={commands.StockVehicles.Count} buttons={labels} version='{document?.rootVisualElement.Q<Label>("entry-version")?.text}'");
        }

        static int FirstPart(IObjectResolver hall, string partId)
        {
            IReadOnlyList<DesignPart> parts = hall.Resolve<IVehicleDesignSource>().Design.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].PartId == partId)
                {
                    return parts[i].InstanceId;
                }
            }

            return -1;
        }

        /// <summary>The screen's read-outs (model and the labels it shows) beside an independent Core analysis of the same design.</summary>
        static void Log(IObjectResolver hall, string what)
        {
            AssemblyScreenModel model = Refreshed(hall);
            DesignReadout core = hall.Resolve<IDesignAnalysis>().Analyse(model.Design, model.Target);
            StagePerformance p = model.Stages;
            Debug.Log($"PlayCapture: readouts ({what}) — model dv={p.DeltaVAsConfigured.ToString("F1", Inv)} dvVac={p.DeltaVVacuum.ToString("F1", Inv)} "
                      + $"twr={p.LiftOffTwr.ToString("F3", Inv)} wet={p.MassWet.ToString("F0", Inv)}kg | core dv={core.Performance.DeltaVAsConfigured.ToString("F1", Inv)} "
                      + $"dvVac={core.Performance.DeltaVVacuum.ToString("F1", Inv)} twr={core.Performance.LiftOffTwr.ToString("F3", Inv)} "
                      + $"wet={core.Performance.MassWet.ToString("F0", Inv)}kg | budget required={model.Budget.Required.ToString("F0", Inv)} "
                      + $"margin={model.Budget.Margin.ToString("F0", Inv)} | analyses={model.AnalysisCount}");
            Debug.Log($"PlayCapture: screen shows — {Labels("eng-value")} | stages: {Labels("stage-dv")} {Labels("stage-twr")} | {Labels("checklist-header")}");
            LogChecklist(hall, what);
        }

        static void LogStages(IObjectResolver hall, string what)
        {
            AssemblyScreenModel model = Refreshed(hall);
            var text = new StringBuilder();
            IReadOnlyList<StageReadout> stages = model.Stages.Stages;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].IsPropulsive)
                {
                    text.Append(" S").Append(i + 1).Append(" dv=").Append(stages[i].DeltaV.ToString("F0", Inv))
                        .Append(" twr=").Append(stages[i].TwrIgnition.ToString("F2", Inv));
                }
            }

            Debug.Log($"PlayCapture: stages ({what}) —{text} total dv={model.Stages.DeltaVAsConfigured.ToString("F0", Inv)} | shown: {Labels("stage-dv")}");
        }

        static void LogChecklist(IObjectResolver hall, string what)
        {
            AssemblyScreenModel model = Refreshed(hall);
            DesignChecklist c = model.Checklist;
            var items = new StringBuilder();
            for (int i = 0; i < c.Items.Count; i++)
            {
                items.Append(c.Items[i].Severity).Append(':').Append(c.Items[i].Id);
                if (c.Items[i].Id == ChecklistItemId.StagingIssue)
                {
                    items.Append('/').Append(c.Items[i].StagingCheck);
                }

                items.Append(' ');
            }

            Button launch = Root()?.Q<Button>("btn-launch");
            Debug.Log($"PlayCapture: checklist ({what}) — blockers={c.BlockerCount} cautions={c.CautionCount} advisories={c.AdvisoryCount} "
                      + $"canLaunch={model.CanLaunch} first={model.FirstBlocker?.Id.ToString() ?? "-"} items={items}| launch button enabled={launch?.enabledSelf} "
                      + $"reason='{Root()?.Q<Label>("launch-reason")?.text}' | badges: {Labels("stage-badge-text")}");
        }

        static void LogCentres(IObjectResolver hall)
        {
            AssemblyScreenModel model = Refreshed(hall);
            CentresReadout c = model.Readout.Centres;
            DesignGeometry g = model.Readout.Geometry;
            Debug.Log($"PlayCapture: centres — CoM wet {g.HeightOf(c.ComWet).ToString("F2", Inv)} m, dry {g.HeightOf(c.ComDry).ToString("F2", Inv)} m, "
                      + $"CoT {g.HeightOf(c.CentreOfThrust).ToString("F2", Inv)} m, CoP {(c.HasCentreOfPressure ? g.HeightOf(c.CentreOfPressure).ToString("F2", Inv) : "-")} m "
                      + $"authority={c.ControlAuthorityOk} | shown: {Labels("marker-label")} | ruler labels: {Labels("ruler-label")}");
        }

        /// <summary>Save as → new → reopen → compare, through the session's async file forms (the next shot waits for it).</summary>
        static async Cysharp.Threading.Tasks.UniTaskVoid RoundTrip(IObjectResolver hall)
        {
            var token = System.Threading.CancellationToken.None;
            ICraftFileSession file = hall.Resolve<ICraftFileSession>();
            string stale = file.FindByName(await file.ListAsync(token), RoundTripName);
            if (stale.Length > 0)
            {
                await file.DeleteAsync(stale, token);
            }

            CraftLoadError saved = await file.SaveAsAsync(RoundTripName, token);
            string id = file.CraftId;
            VehicleDesign before = hall.Resolve<IVehicleDesignSource>().Design;
            double dvBefore = Refreshed(hall).Stages.DeltaVVacuum;
            file.New();
            int emptyParts = hall.Resolve<IVehicleDesignSource>().Design.Parts.Count;
            CraftLoadError opened = await file.OpenAsync(id, token);
            VehicleDesign after = hall.Resolve<IVehicleDesignSource>().Design;
            double dvAfter = Refreshed(hall).Stages.DeltaVVacuum;
            bool listed = Listed(await file.ListAsync(token), id);
            Debug.Log($"PlayCapture: save → reopen round trip — saved={saved} id={id} newHallParts={emptyParts} reopened={opened} "
                      + $"designEqual={before.Equals(after)} parts={after.Parts.Count} dvVac {dvBefore.ToString("F1", Inv)} → {dvAfter.ToString("F1", Inv)} "
                      + $"dirty={file.IsDirty} listed={listed}");
            await file.DeleteAsync(id, token);
        }

        static bool Listed(IReadOnlyList<CraftEntry> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].CraftId == id)
                {
                    return true;
                }
            }

            return false;
        }

        static AssemblyScreenModel Refreshed(IObjectResolver hall)
        {
            AssemblyScreenModel model = hall.Resolve<AssemblyScreenModel>();
            model.Refresh();
            return model;
        }

        static VisualElement Root()
        {
            AssemblyScreenView view = Object.FindAnyObjectByType<AssemblyScreenView>();
            UIDocument document = view != null ? view.GetComponent<UIDocument>() : null;
            return document != null ? document.rootVisualElement : null;
        }

        /// <summary>The visible texts of the screen's labels with <paramref name="className"/>, joined.</summary>
        static string Labels(string className)
        {
            VisualElement root = Root();
            if (root == null)
            {
                return "-";
            }

            var text = new StringBuilder();
            root.Query<Label>(className: className).ForEach(label =>
            {
                if (label.resolvedStyle.display != DisplayStyle.None && label.parent?.resolvedStyle.display != DisplayStyle.None && !string.IsNullOrEmpty(label.text))
                {
                    text.Append('\'').Append(label.text).Append("' ");
                }
            });
            return text.ToString();
        }
    }
}
