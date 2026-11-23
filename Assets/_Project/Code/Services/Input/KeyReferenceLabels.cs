using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>
    /// The key reference's words (living-vehicle UX §12; S6 T6b), the one table: which actions it lists, under which group and label, and the
    /// modifier the adapters read alongside a binding (<c>Alt+U</c> the wings while <c>U</c> alone is the legs). The keys themselves come from
    /// the bindings, named by the Input System for the current layout.
    /// </summary>
    public static class KeyReferenceLabels
    {
        public const string Flight = "Flight", Map = "Map", Cockpit = "Cockpit", Assembly = "Assembly";

        readonly struct Entry
        {
            public Entry(string group, string label, string first, string second = null, string modifier = null)
            {
                Group = group;
                Label = label;
                First = first;
                Second = second;
                Modifier = modifier;
            }

            public string Group { get; }
            public string Label { get; }
            public string First { get; }
            public string Second { get; }
            public string Modifier { get; }
        }

        static readonly Entry[] SandboxEntries =
        {
            new Entry(Flight, "Pitch down / up", "Pitch"),
            new Entry(Flight, "Yaw left / right", "Yaw"),
            new Entry(Flight, "Roll left / right", "Roll"),
            new Entry(Flight, "Throttle down / up", "Throttle"),
            new Entry(Flight, "Full throttle / cut", "ThrottleFull", "ThrottleCut"),
            new Entry(Flight, "Stage", "Stage"),
            new Entry(Flight, "Stability assist", "Stability"),
            new Entry(Flight, "Fine control (hold)", "FineControl"),
            new Entry(Flight, "Attitude holds", "Hold0", "Hold8"),
            new Entry(Flight, "Engage ASCENT", "AscentProgram"),
            new Entry(Flight, "Next program", "ProgramSelect"),
            new Entry(Flight, "Landing legs", "LandingGear"),
            new Entry(Flight, "Solar wings", "LandingGear", null, "Alt"),
            new Entry(Flight, "High-gain antenna", "HighGainAntenna", null, "Alt"),
            new Entry(Flight, "Dead-band", "AddNode", null, "Alt"),
            new Entry(Flight, "SYSTEMS block", "SystemsBlock"),
            new Entry(Flight, "Deploy parachutes", "Parachutes"),
            new Entry(Flight, "Arm / disarm parachutes", "Parachutes", null, "Alt"),
            new Entry(Flight, "Hint line", "Hint"),
            new Entry(Flight, "Warp slower / faster", "WarpDown", "WarpUp"),
            new Entry(Flight, "Warp to 1x", "WarpReset"),
            new Entry(Flight, "Pause", "Pause"),
            new Entry(Flight, "Quicksave / load", "Quicksave", "Quickload"),
            new Entry(Flight, "Revert to launch", "RevertToLaunch"),
            new Entry(Flight, "Menu", "Menu"),
            new Entry(Flight, "Hide HUD", "HideHud"),
            new Entry(Flight, "Speed frame", "Frame"),
            new Entry(Flight, "Camera view", "CameraMode"),
            new Entry(Flight, "Camera reset", "CameraReset"),
            new Entry(Flight, "Orbit the camera (drag)", "Orbit"),
            new Entry(Flight, "Next / previous vehicle", "FocusNext", "FocusPrevious"),
            new Entry(Map, "Map", "Map"),
            new Entry(Map, "Add a node", "AddNode"),
            new Entry(Map, "Target", "Target"),
            new Entry(Map, "Delete the node", "DeleteNode"),
            new Entry(Map, "Prograde / retrograde", "NudgePrograde", "NudgeRetrograde"),
            new Entry(Map, "Radial out / in", "NudgeRadialOut", "NudgeRadialIn"),
            new Entry(Map, "Normal / anti-normal", "NudgeNormal", "NudgeAntiNormal"),
            new Entry(Map, "Node earlier / later", "NodeEarlier", "NodeLater"),
            new Entry(Map, "Node an orbit earlier / later", "NodeOrbitEarlier", "NodeOrbitLater"),
            new Entry(Map, "Warp to the next event", "WarpToEvent"),
            new Entry(Map, "Grid", "MapGrid"),
            new Entry(Map, "Frame the map", "MapFrame"),
            new Entry(Cockpit, "Cockpit view", "CameraMode"),
            new Entry(Cockpit, "Panel lighting", "PanelLighting"),
        };

        /// <summary>The sandbox adapter's rows (Flight, Map, Cockpit) from its action map.</summary>
        public static void DescribeFlight(InputActionMap map, List<KeyReferenceRow> rows)
        {
            foreach (Entry entry in SandboxEntries)
            {
                string keys = Keys(map, entry.First, entry.Modifier);
                if (entry.Second != null)
                {
                    keys += entry.First.StartsWith("Hold") ? " … " + Keys(map, entry.Second, entry.Modifier) : " / " + Keys(map, entry.Second, entry.Modifier);
                }

                rows.Add(new KeyReferenceRow(entry.Group, entry.Label, keys));
            }
        }

        /// <summary>A hall action's words.</summary>
        public static string AssemblyLabel(AssemblyAction action)
        {
            switch (action)
            {
                case AssemblyAction.PitchDown: return "Pitch the part down";
                case AssemblyAction.PitchUp: return "Pitch the part up";
                case AssemblyAction.YawLeft: return "Yaw the part left";
                case AssemblyAction.YawRight: return "Yaw the part right";
                case AssemblyAction.RollLeft: return "Roll the part left";
                case AssemblyAction.RollRight: return "Roll the part right";
                case AssemblyAction.ResetRotation: return "Reset the rotation";
                case AssemblyAction.SymmetryNext: return "Symmetry more";
                case AssemblyAction.SymmetryPrevious: return "Symmetry fewer";
                case AssemblyAction.Mirror: return "Mirror";
                case AssemblyAction.AngleSnap: return "Angle snap";
                case AssemblyAction.Cancel: return "Cancel / menu";
                case AssemblyAction.Duplicate: return "Duplicate";
                case AssemblyAction.Delete: return "Delete";
                case AssemblyAction.Undo: return "Undo";
                case AssemblyAction.Redo: return "Redo";
                case AssemblyAction.FrameSelection: return "Frame the selection";
                case AssemblyAction.FrameAll: return "Frame the vehicle";
                case AssemblyAction.CameraReset: return "Camera reset";
                case AssemblyAction.Launch: return "Launch";
                case AssemblyAction.HideUi: return "Hide the panels";
                case AssemblyAction.OverlayCentres: return "Centres overlay";
                case AssemblyAction.OverlayLoads: return "Loads overlay";
                case AssemblyAction.OverlayNodes: return "Nodes overlay";
                case AssemblyAction.OverlaySymmetry: return "Symmetry overlay";
                case AssemblyAction.NewCraft: return "New vehicle";
                case AssemblyAction.OpenCraft: return "Open a vehicle";
                case AssemblyAction.SaveCraft: return "Save the vehicle";
                case AssemblyAction.SaveCraftAs: return "Save the vehicle as";
                case AssemblyAction.Search: return "Search the parts";
                default: return action.ToString();
            }
        }

        /// <summary>A chord's keys: <c>Ctrl/Cmd+Shift+Z</c>.</summary>
        public static string Chord(InputAction key, bool control, bool shift) =>
            (control ? "Ctrl/Cmd+" : string.Empty) + (shift ? "Shift+" : string.Empty) + Display(key);

        static string Keys(InputActionMap map, string actionName, string modifier)
        {
            InputAction action = map.FindAction(actionName);
            string keys = action != null ? Display(action) : "—";
            return modifier != null ? modifier + "+" + keys : keys;
        }

        static string Display(InputAction action) =>
            action.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontIncludeInteractions).Replace(" | ", " or ");
    }
}
