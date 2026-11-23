using System;
using System.Globalization;
using System.Text;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Meta.Crafts;
using Spatium.UI.Assembly;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Object = UnityEngine.Object;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>assembly_systems</c> (S6 T6, UX living-vehicle §8): the stock LV-9 on the lunar target with its SYSTEMS section (READY) and the checklist
    /// opened; the same design with its solar wings deleted (the power cautions); on LEO 200 km (endurance only); and a design saved with target
    /// None reopening on None (the T1 leftover). Logs Core's analysis beside the lines the screen shows.
    /// </summary>
    static class AssemblySystemsCapture
    {
        const string SaveName = "PlayCapture systems none";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static void Build(Action<Action, int> then, Action<string> shot, Action openLv9, Func<IObjectResolver> hall)
        {
            T Get<T>() => hall().Resolve<T>();
            int deleted = 0;

            openLv9();
            then(() => Log(hall(), "LV-9 copy, lunar target"), 30);
            then(() => ClickHeader("checklist-header"), 4);
            shot("01_lv9_systems_ready");

            then(() =>
            {
                for (int wing = Part(hall(), "solar_wing"); wing >= 0 && deleted < 8; wing = Part(hall(), "solar_wing"))
                {
                    Get<IAssemblyCommands>().Select(wing);
                    Get<IAssemblyCommands>().DeleteSelected();
                    deleted++;
                }

                Get<IAssemblyCommands>().Select(-1);
            }, 2);
            then(() => Log(hall(), "solar wings deleted"), 10);
            shot("02_no_wings_cautions");

            then(() =>
            {
                for (int i = 0; i < deleted; i++)
                {
                    Get<IAssemblyCommands>().Undo();
                }

                Get<IAssemblyScreenCommands>().SelectTargetById("leo_200");
            }, 2);
            then(() => Log(hall(), "LV-9 on LEO 200 km"), 10);
            shot("03_leo_endurance_only");

            then(() =>
            {
                Get<IAssemblyScreenCommands>().SelectTargetById(MissionTargetDefinition.None.Id);
                SaveReopen(hall()).Forget();
            }, 2);
            then(() => { }, 90);
            then(() => Log(hall(), "reopened after saving with target None"), 4);
            shot("04_reopened_target_none");
        }

        /// <summary>Save as with target None → new design (the mission) → reopen (None again).</summary>
        static async UniTaskVoid SaveReopen(IObjectResolver hall)
        {
            var token = System.Threading.CancellationToken.None;
            ICraftFileSession file = hall.Resolve<ICraftFileSession>();
            IAssemblyScreenModel model = hall.Resolve<IAssemblyScreenModel>();
            string stale = file.FindByName(await file.ListAsync(token), SaveName);
            if (stale.Length > 0)
            {
                await file.DeleteAsync(stale, token);
            }

            CraftLoadError saved = await file.SaveAsAsync(SaveName, token);
            string id = file.CraftId;
            file.New();
            string onNew = model.Target.Name;
            CraftLoadError opened = await file.OpenAsync(id, token);
            Debug.Log($"PlayCapture: target None round trip — saved={saved} new design target '{onNew}' reopened={opened} target '{model.Target.Name}'");
            await file.DeleteAsync(id, token);
        }

        static void Log(IObjectResolver hall, string what)
        {
            hall.Resolve<AssemblyScreenModel>().Refresh();
            var systems = hall.Resolve<SystemsHallModel>();
            systems.Present(0f);
            SystemsAnalysis a = systems.Analysis;
            var checks = new StringBuilder();
            for (int i = 0; i < systems.Checks.Count; i++)
            {
                checks.Append(systems.Checks[i].Severity).Append(':').Append(systems.Checks[i].Check.Kind).Append(' ');
            }

            Debug.Log($"PlayCapture: systems ({what}) — crew={a.Crew} wings={a.WingsRated.ToString("F1", Inv)}W load={a.CruiseLoad.ToString("F0", Inv)}W "
                      + $"battery={(a.BatteryCapacity / 3.6e6).ToString("F2", Inv)}kWh alone={(a.BatteryAlone / 3600).ToString("F3", Inv)}h "
                      + $"shadow={(a.LongestShadow / 60).ToString("F2", Inv)}min drain={(a.LongestShadowDrain / 3.6e6).ToString("F3", Inv)}kWh "
                      + $"worst={(a.WorstOrbitGeneration / 1e3).ToString("F3", Inv)}kW stowedTLI={a.LowestStowedToTli.ToString("P1", Inv)} "
                      + $"capsule={a.CapsuleAfterRecovery.ToString("P1", Inv)} days O2={a.OxygenDays.ToString("F2", Inv)} H2O={a.WaterDays.ToString("F2", Inv)} "
                      + $"LiOH={a.LithiumHydroxideDays.ToString("F2", Inv)} food={a.FoodDays.ToString("F2", Inv)} first={a.FirstPool} tier={a.FarthestTier} "
                      + $"checks={checks}| target '{hall.Resolve<IAssemblyScreenModel>().Target.Name}'");
            Debug.Log($"PlayCapture: systems shows — {Labels("systems-title")}{Labels("systems-verdict")}| {Labels("systems-line")}| {Labels("checklist-header")}"
                      + $"| {Labels("check-text")}");
        }

        static int Part(IObjectResolver hall, string partId)
        {
            var parts = hall.Resolve<IVehicleDesignSource>().Design.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].PartId == partId)
                {
                    return parts[i].InstanceId;
                }
            }

            return -1;
        }

        /// <summary>Clicks a header as the pointer would (the checklist opens its cautions and advisories).</summary>
        static void ClickHeader(string name)
        {
            VisualElement header = Root()?.Q(name);
            if (header == null)
            {
                return;
            }

            using (ClickEvent click = ClickEvent.GetPooled())
            {
                click.target = header;
                header.SendEvent(click);
            }
        }

        static VisualElement Root()
        {
            AssemblyScreenView view = Object.FindAnyObjectByType<AssemblyScreenView>();
            UIDocument document = view != null ? view.GetComponent<UIDocument>() : null;
            return document != null ? document.rootVisualElement : null;
        }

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
