using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cysharp.Threading.Tasks;
using Spatium.App;
using Spatium.Core.Assembly;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <see cref="PlayCapture"/>'s assembly-hall scenarios (<c>assembly_*</c>): scripted through the hall's command interfaces
    /// (<see cref="IAssemblyCommands"/>, <see cref="IAssemblyCameraCommands"/>, <see cref="IAssemblySessionCommands"/>) and the
    /// game flow, across scene changes (hall → pad → hall). Steps run in order, each when its condition holds and the frames
    /// it waits for have passed; every capture logs the flow state and the design's part count.
    /// </summary>
    static partial class AssemblyCapture
    {
        const string Prefix = "assembly_";
        const string EntryUi = "entry_ui";

        sealed class Step
        {
            public Func<bool> Ready;
            public Action Do;
            public int Settle;
        }

        static List<Step> s_steps;
        static int s_next;
        static int s_settled;
        static string s_outDir;
        static RenderTexture s_target;
        static RenderTexture s_uiTarget;
        static UnityEngine.UIElements.PanelSettings s_panel;
        static bool s_panelClearColor;
        static Color s_panelClearValue;
        static UnityEngine.Camera s_bound;
        static LifetimeScope s_leaving;
        static double s_waitStarted;

        /// <summary>True for the scenarios this driver runs.</summary>
        public static bool Handles(string scenario) =>
            scenario.StartsWith(Prefix, StringComparison.Ordinal) || scenario == EntryUi || scenario == ContinueFromEntry || scenario == SettingsScenario;

        /// <summary>Where the game starts for <paramref name="scenario"/>: the entry screen, the hall, or (any flight scenario) the pad.</summary>
        public static Spatium.Services.Runtime.StartScreen StartFor(string scenario) =>
            scenario == "assembly_entry" || scenario == EntryUi || scenario == SettingsScenario ? Spatium.Services.Runtime.StartScreen.Entry
            : scenario == ContinueFromEntry ? Spatium.Services.Runtime.StartScreen.Sandbox
            : Handles(scenario) ? Spatium.Services.Runtime.StartScreen.Assembly
            : Spatium.Services.Runtime.StartScreen.Sandbox;

        /// <summary>Runs one editor update of <paramref name="scenario"/>; returns false while it is still running, true when done.</summary>
        public static bool Drive(string scenario, int width, int height)
        {
            if (s_steps == null)
            {
                Time.captureFramerate = 60;
                s_outDir = Path.Combine(Directory.GetCurrentDirectory(), "Library/captures", scenario);
                Directory.CreateDirectory(s_outDir);
                s_target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                s_uiTarget = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                s_steps = Build(scenario);
                s_next = 0;
                s_waitStarted = Time.realtimeSinceStartupAsDouble;
                Debug.Log($"PlayCapture: assembly scenario '{scenario}' started, {s_steps.Count} steps.");
            }

            Rebind();
            if (s_next >= s_steps.Count)
            {
                return true;
            }

            Step step = s_steps[s_next];
            if (!step.Ready())
            {
                if (Time.realtimeSinceStartupAsDouble - s_waitStarted > 180.0)
                {
                    throw new TimeoutException($"PlayCapture: step {s_next} of the assembly scenario never became ready.");
                }

                return false;
            }

            if (s_settled++ < step.Settle)
            {
                return false;
            }

            step.Do();
            s_next++;
            s_settled = 0;
            s_waitStarted = Time.realtimeSinceStartupAsDouble;
            return false;
        }

        // ------------------------------------------------------------------ scenarios

        static List<Step> Build(string scenario)
        {
            var steps = new List<Step>();
            void Then(Action action, int settle = 2, Func<bool> ready = null) =>
                steps.Add(new Step { Do = action, Settle = settle, Ready = ready ?? (() => Hall() != null || Pad() != null || Entry() != null) });
            void Shot(string name, int settle = 20) => Then(() => Capture(name), settle);
            void OpenLv1Copy()
            {
                Then(() => Leave(() => Root().Resolve<IGameFlowService>().EnterAssemblyAsync(
                    Root().Resolve<IFlowRequests>().StockCopy(Root().Resolve<IStockVehicles>().Default), System.Threading.CancellationToken.None).Forget()),
                    2, () => Hall() != null);
                Then(() => Camera().ResetView(), 2, ArrivedInHall);
            }

            switch (scenario)
            {
                case "assembly_empty":
                    Then(() => { Camera().SetFocusHeight(32f); Camera().SetOrbit(35f, 14f, 95f); }, 2, () => Hall() != null);
                    Shot("01_hall_cutaway");
                    Then(() => { Camera().SetFocusHeight(14f); Camera().SetOrbit(15f, 12f, 30f); });
                    Shot("02_hall_inside_to_door");
                    Then(() => { Camera().SetFocusHeight(45f); Camera().SetOrbit(140f, 32f, 190f); });
                    Shot("03_hall_wide");
                    Then(() => { Camera().SetFocusHeight(100f); Camera().SetOrbit(300f, -55f, 45f); });
                    Shot("04_hall_roof_and_crane");
                    break;

                case "assembly_entry":
                    // Boot → Entry → Assemble (a new design) → the hall.
                    Then(() =>
                    {
                        EntryLifetimeScope entry = Object.FindAnyObjectByType<EntryLifetimeScope>();
                        IEntryCommands commands = entry.Container.Resolve<IEntryCommands>();
                        Debug.Log($"PlayCapture: entry screen up — flow={entry.Container.Resolve<IGameFlowStateMachine>().Current?.GetType().Name} "
                                  + $"stock={commands.StockVehicles.Count} ({commands.StockVehicles[0].Name})");
                        commands.Assemble();
                    }, 10, () => Object.FindAnyObjectByType<EntryLifetimeScope>()?.Container != null);
                    Then(() => Camera().ResetView(), 2, () => Hall() != null);
                    Shot("01_hall_from_entry");
                    break;

                case "assembly_lv1":
                    OpenLv1Copy();
                    Shot("01_lv1_full");
                    Then(() => { Camera().SetFocusHeight(4.5f); Camera().SetOrbit(30f, 14f, 12f); });
                    Shot("02_engine_cluster");
                    Then(() => Commands().BeginPlace("tank_3m7_l8"));
                    Then(() => SnapToFirstCompatibleNode(NodeKind.Other));
                    Shot("03_tank_ghost_at_node");
                    Then(() => { Commands().CancelHeld(); Commands().ToggleNodesOverlay(); Camera().ResetView(); });
                    Shot("04_free_nodes_overlay");
                    Then(() => { Commands().ToggleNodesOverlay(); Commands().Select(3); Camera().FrameSelection(); });
                    Shot("05_part_selected");
                    break;

                case "assembly_lv9":
                    // The stock LV-9 (169.5 m) opened as a copy: the hall is 120 m clear and opens its roof for a taller stack.
                    Then(() => Leave(() => Root().Resolve<IGameFlowService>().EnterAssemblyAsync(
                        Root().Resolve<IFlowRequests>().StockCopy(Lv9()), System.Threading.CancellationToken.None).Forget()),
                        2, () => Hall() != null);
                    Then(() => Camera().ResetView(), 2, ArrivedInHall);
                    Shot("01_lv9_full", 40);
                    // UX gate, first 30 seconds: the hall opens on the mission target with the advisory wall collapsed to a count.
                    Then(() =>
                    {
                        var model = Hall().Container.Resolve<IAssemblyScreenModel>();
                        Debug.Log($"PlayCapture: assembly_lv9 target '{model.Target.Name}', checklist {model.Checklist.BlockerCount} blockers, " +
                                  $"{model.Checklist.CautionCount} cautions, {model.Checklist.AdvisoryCount} advisories (collapsed to the header)");
                    });
                    Then(() => { Camera().SetFocusHeight(3f); Camera().SetOrbit(30f, -12f, 30f); });
                    Shot("02_first_stage_engines");
                    Then(() => { Camera().SetFocusHeight(155f); Camera().SetOrbit(210f, 20f, 40f); });
                    Shot("03_spacecraft");
                    Then(() => { Camera().SetFocusHeight(110f); Camera().SetOrbit(140f, 10f, 260f); });
                    Shot("04_roof_open");
                    break;

                case "assembly_edit":
                    OpenLv1Copy();
                    Shot("01_lv1_copy");
                    Then(() => { Commands().Select(2); Commands().DeleteSelected(); });
                    Shot("02_fairing_removed");
                    // Lift the first stage (tank B and everything below) to the floor, slot an 8 m tank under the interstage, put it back.
                    Then(() => { Commands().LiftPart(6); Commands().PlaceHeld(); });
                    Then(() => { Camera().SetFocusHeight(22f); Camera().SetOrbit(35f, 14f, 115f); });
                    Shot("03_first_stage_on_floor");
                    Then(() => Commands().BeginPlace("tank_3m7_l8"));
                    Then(() => Commands().SnapHeldTo(5, "stack_bottom"));
                    Shot("04_tank_ghost_under_interstage");
                    Then(() => Commands().PlaceHeld());
                    Then(() => Commands().LiftPart(6), 4);
                    Then(() => { Commands().SnapHeldTo(LastCreated(), "stack_bottom"); LogTarget("re-attach under the new tank " + LastCreated()); });
                    Then(() => { Commands().PlaceHeld(); Camera().ResetView(); });
                    Shot("05_tank_added");
                    Then(() => Commands().Undo());
                    Shot("06_undo");
                    Then(() => { Commands().Redo(); Camera().ResetView(); });
                    Shot("07_redo");
                    // Symmetric placement on a radial node: two 8 m tanks as strap-ons (×2) — ghost, placed, then undone so the
                    // launched vehicle is the edited LV-1.
                    Then(LogRadialNodes);
                    Then(() => { Commands().SymmetryNext(); Commands().BeginPlace("tank_3m7_l8"); });
                    Then(() => SnapToFirstCompatibleNode(NodeKind.Radial));
                    Shot("08_symmetry_x2_ghost");
                    Then(() => { Commands().PlaceHeld(); Camera().ResetView(); });
                    Shot("09_symmetry_x2_placed");
                    Then(() => { Commands().Undo(); Commands().SymmetryPrevious(); Camera().ResetView(); });
                    Then(() => Leave(() => Session().Launch()));
                    Then(() => Pad().Container.Resolve<Spatium.Gameplay.Cameras.ICameraCommands>().SetOrbit(125f, 6f, 160f), 2, ArrivedOnPad);
                    Shot("10_pad_edited_vehicle", 40);
                    Then(() => Leave(() => Pad().Container.Resolve<ISessionCommands>().RevertToAssembly()));
                    Then(() => Camera().ResetView(), 2, ArrivedInHall);
                    Shot("11_back_in_hall");
                    break;

                case "assembly_systems":
                    AssemblySystemsCapture.Build((action, settle) => Then(action, settle), name => Shot(name), () =>
                    {
                        Then(() => Leave(() => Root().Resolve<IGameFlowService>().EnterAssemblyAsync(
                            Root().Resolve<IFlowRequests>().StockCopy(Lv9()), System.Threading.CancellationToken.None).Forget()),
                            2, () => Hall() != null);
                        Then(() => Camera().ResetView(), 2, ArrivedInHall);
                    }, () => Hall().Container);
                    break;

                case "assembly_ui":
                    AssemblyUiCapture.Build((action, settle) => Then(action, settle), name => Shot(name), OpenLv1Copy, () => Hall().Container);
                    break;

                case EntryUi:
                    Then(() => AssemblyUiCapture.LogEntry(Entry().Container), 30, () => Object.FindAnyObjectByType<EntryLifetimeScope>()?.Container != null);
                    Shot("01_entry_screen", 10);
                    break;

                case ContinueFromEntry:
                    BuildContinue((action, settle, ready) => Then(action, settle, ready), name => Shot(name));
                    break;

                case SettingsScenario:
                    BuildSettings((action, settle, ready) => Then(action, settle, ready), name => Shot(name));
                    break;

                default:
                    throw new ArgumentException("Unknown assembly scenario: " + scenario);
            }

            return steps;
        }

        /// <summary>The stock LV-9.</summary>
        static StockVehicle Lv9() =>
            Root().Resolve<IStockVehicles>().TryGet("lv9", out StockVehicle vehicle) ? vehicle : throw new InvalidOperationException("No stock LV-9.");

        /// <summary>Holds the ghost at the first free node of <paramref name="kind"/> (any kind for Other) the held part fits, framing it.</summary>
        static void SnapToFirstCompatibleNode(NodeKind kind)
        {
            IReadOnlyList<NodeCandidate> nodes = Interaction().Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].IsCompatible && (kind == NodeKind.Other || nodes[i].Node.Kind == kind))
                {
                    Commands().SnapHeldTo(nodes[i].Node.InstanceId, nodes[i].Node.NodeId);
                    Camera().SetFocusHeight(nodes[i].ScenePosition.y);
                    Camera().SetOrbit(35f, 10f, 26f);
                    Debug.Log($"PlayCapture: ghost snapped to part {nodes[i].Node.InstanceId} node {nodes[i].Node.NodeId}");
                    return;
                }
            }

            Debug.Log($"PlayCapture: no free node fits the held part ({nodes.Count} free nodes)");
        }

        static void LogRadialNodes()
        {
            int radial = 0;
            IReadOnlyList<NodeCandidate> nodes = Interaction().Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Node.Kind == NodeKind.Radial)
                {
                    radial++;
                }
            }

            Debug.Log($"PlayCapture: free radial nodes on the design: {radial}" + (radial == 0 ? " — engine ring refill on the mount instead" : string.Empty));
        }

        static void LogTarget(string what)
        {
            IAssemblyInteraction i = Interaction();
            var nodes = new StringBuilder();
            foreach (NodeCandidate n in i.Nodes)
            {
                nodes.Append(n.Node.InstanceId).Append(':').Append(n.Node.NodeId).Append(n.IsCompatible ? "+ " : "- ");
            }

            Debug.Log($"PlayCapture: {what}: held={i.HeldPartId}/{i.HeldInstanceId} snapped={i.IsSnapped} target={i.TargetNode} check={i.TargetCheck.Compatibility} nodes={nodes}");
        }

        static int LastCreated()
        {
            EditResult edit = Interaction().LastEdit;
            return edit.AffectedInstanceIds.Count > 0 ? edit.AffectedInstanceIds[0] : -1;
        }

        // ------------------------------------------------------------------ scopes

        static EntryLifetimeScope Entry()
        {
            EntryLifetimeScope entry = Object.FindAnyObjectByType<EntryLifetimeScope>();
            return entry != null && entry.Container != null ? entry : null;
        }

        static AssemblyLifetimeScope Hall() => Open(Object.FindAnyObjectByType<AssemblyLifetimeScope>());

        static SandboxLifetimeScope Pad() => Open(Object.FindAnyObjectByType<SandboxLifetimeScope>());

        static T Open<T>(T scope) where T : LifetimeScope =>
            scope != null && scope.Container != null && scope.Container.Resolve<ISessionGate>().IsOpen ? scope : null;

        static bool ArrivedInHall() => Hall() != null && Hall() != s_leaving;

        static bool ArrivedOnPad() => Pad() != null && Pad() != s_leaving;

        static void Leave(Action move)
        {
            s_leaving = (LifetimeScope)Hall() ?? Pad();
            move();
        }

        static IObjectResolver Root() => (Hall() as LifetimeScope ?? Pad()).Container;

        static IAssemblyCommands Commands() => Hall().Container.Resolve<IAssemblyCommands>();

        static IAssemblyInteraction Interaction() => Hall().Container.Resolve<IAssemblyInteraction>();

        static IAssemblyCameraCommands Camera() => Hall().Container.Resolve<IAssemblyCameraCommands>();

        static IAssemblySessionCommands Session() => Hall().Container.Resolve<IAssemblySessionCommands>();

        /// <summary>Points the capture target at whichever scene's camera is live, and the screen UI's panel at its own target.</summary>
        static void Rebind()
        {
            UnityEngine.Camera camera = UnityEngine.Camera.main;
            if (camera == null || camera == s_bound)
            {
                return;
            }

            s_bound = camera;
            camera.targetTexture = s_target;
            RouteUi();
        }

        /// <summary>
        /// Renders the screen UI's panel (HudPanelSettings: the entry, hall and flight documents share it) into its own transparent
        /// texture, so captures show the camera image with the UI composited over it, as a player sees it. Never a document found
        /// by search: the flight scene's cockpit displays have their own panels drawing into the interior's RenderTextures, and
        /// taking one over (S6 T15) put a cockpit page full-screen in the capture while the real HUD went unseen.
        /// </summary>
        static void RouteUi()
        {
            if (s_panel != null)
            {
                return;
            }

            s_panel = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(Spatium.EditorTools.Content.UiContentBuilder.PanelSettingsPath)
                      ?? throw new InvalidOperationException("PlayCapture: no HUD panel settings at " + Spatium.EditorTools.Content.UiContentBuilder.PanelSettingsPath);
            if (s_panel.targetTexture != null)
            {
                throw new InvalidOperationException($"PlayCapture: the HUD panel already draws into '{s_panel.targetTexture.name}', not the screen.");
            }

            // Kept to put back afterwards (gate-4 note: the capture left the asset's clear values changed).
            s_panelClearColor = s_panel.clearColor;
            s_panelClearValue = s_panel.colorClearValue;
            s_panel.targetTexture = s_uiTarget;
            s_panel.clearColor = true;
            s_panel.colorClearValue = Color.clear;
        }

        /// <summary>Leaves the panel asset as the scene builder wrote it.</summary>
        public static void RestorePanel()
        {
            if (s_panel != null)
            {
                s_panel.targetTexture = null;
                s_panel.clearColor = s_panelClearColor;
                s_panel.colorClearValue = s_panelClearValue;
                s_panel = null;
            }
        }

        // ------------------------------------------------------------------ capture

        static void Capture(string name)
        {
            Color32[] pixels = PlayCapture.Read(s_target);
            if (s_panel != null)
            {
                PlayCapture.Composite(pixels, PlayCapture.Read(s_uiTarget));
            }

            var texture = new Texture2D(s_target.width, s_target.height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(s_outDir, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
            Debug.Log($"PlayCapture: captured {name} — {Describe()}");
        }

        static string Describe()
        {
            var text = new StringBuilder();
            CultureInfo inv = CultureInfo.InvariantCulture;
            AssemblyLifetimeScope hall = Hall();
            SandboxLifetimeScope pad = Pad();
            if (hall == null && pad == null)
            {
                return "flow=Entry";
            }

            IObjectResolver container = hall != null ? hall.Container : pad.Container;
            text.Append("flow=").Append(container.Resolve<IGameFlowStateMachine>().Current?.GetType().Name);
            if (hall != null)
            {
                IDesignLayout layout = hall.Container.Resolve<IDesignLayout>();
                IAssemblyInteraction interaction = hall.Container.Resolve<IAssemblyInteraction>();
                VehicleDesign design = layout.Design;
                text.Append(" design='").Append(design.Name).Append("' parts=").Append(design.ConnectedPartCount).Append('/').Append(design.Parts.Count)
                    .Append(" loose=").Append(design.LooseRoots.Count).Append(" stages=").Append(design.Stages.Count)
                    .Append(" height=").Append(layout.Geometry != null ? layout.Geometry.Height.ToString("F1", inv) : "-").Append('m')
                    .Append(" selected=").Append(hall.Container.Resolve<IAssemblySelection>().Selected)
                    .Append(" holding=").Append(interaction.HeldPartId ?? "-").Append(" snapped=").Append(interaction.IsSnapped)
                    .Append(" freeNodes=").Append(interaction.Nodes.Count)
                    .Append(" lastEdit=").Append(interaction.LastEdit.IsApplied ? "applied" : interaction.LastEdit.Refusal.ToString());
                if (interaction.HasPreview)
                {
                    PlacementPreview preview = interaction.Preview;
                    text.Append(" preview: +").Append((preview.DeltaMass / 1000).ToString("F1", inv)).Append("t S").Append(preview.AffectedStage + 1)
                        .Append(" dv ").Append(preview.DeltaVBefore.ToString("F0", inv)).Append("->").Append(preview.DeltaVAfter.ToString("F0", inv))
                        .Append(" twr ").Append(preview.TwrBefore.ToString("F2", inv)).Append("->").Append(preview.TwrAfter.ToString("F2", inv));
                }
            }
            else if (pad.Container.Resolve<IUniverseReader>().TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                text.Append(" vehicle='").Append(vehicle.Name).Append("' parts=").Append(vehicle.Parts.Count)
                    .Append(" stages=").Append(vehicle.StageCount).Append(" situation=").Append(vehicle.Situation)
                    .Append(" mass=").Append((vehicle.Mass / 1000).ToString("F1", inv)).Append('t');
            }

            return text.ToString();
        }
    }
}
