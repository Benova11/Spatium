using System;
using System.Globalization;
using System.IO;
using System.Text;
using Cysharp.Threading.Tasks;
using Spatium.App;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using Spatium.Meta.Saves;
using Spatium.Meta.Settings;
using Spatium.Services.Rendering;
using Spatium.Services.Runtime;
using Spatium.Services.Settings;
using Spatium.UI.Entry;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using Spatium.UI.Saves;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The save screens' proof across scenes (S6 T6b; living-vehicle UX §11.3, §12, §18 item 12), in the scenario's own save root:
    /// <list type="bullet">
    /// <item><c>continue_from_entry</c>: LV-1 launched from the pad (the launch autosave), a quicksave in flight, EXIT with the saves folder
    /// unwritable (the leaving autosave fails: the menu asks LEAVE WITHOUT SAVING / STAY; STAY keeps the flight), EXIT (the leaving autosave) →
    /// the entry screen's CONTINUE → the flight resumes, paused, at the saved point, with its advisory → <c>F10</c> loads the launch autosave →
    /// with the launch autosave deleted, <c>F10</c> again rebuilds the pad from the save's launch section.</item>
    /// <item><c>settings</c>: the entry screen's SETTINGS at their defaults, every control changed (applied at once and written to the
    /// scenario's settings file), the entry screen at 130 %, a flight with the HUD at 130 % and high-contrast panels, the flight menu's
    /// SETTINGS, Display reset.</item>
    /// </list>
    /// </summary>
    static partial class AssemblyCapture
    {
        const string ContinueFromEntry = "continue_from_entry";
        const string SettingsScenario = "settings";

        static double s_exitTime = double.NaN;

        static void BuildContinue(Action<Action, int, Func<bool>> then, Action<string> shot)
        {
            then(() =>
            {
                Pad().Container.Resolve<Spatium.Gameplay.Cameras.ICameraCommands>().SetOrbit(140f, 8f, 160f);
                Pad().Container.Resolve<IAutopilot>().EngageAscent();
            }, 2, () => Pad() != null);
            then(() => Pad().Container.Resolve<IWarpCommands>().SetRate(2), 60, null);
            then(() => LogFlight("ascending"), 900, null);
            then(() => Pad().Container.Resolve<IQuickSaveKeys>().PressQuicksave(), 30, null);
            shot("01_in_flight_quicksaved");

            // T13 B1: with the saves folder unwritable, EXIT's leaving autosave fails — the flight stays and the menu asks, with the reason
            // (LEAVE WITHOUT SAVING / STAY); STAY keeps the flight. The folder comes back and the exit below saves and leaves.
            then(() =>
            {
                BlockSaves(Pad().Container, true);
                Pad().Container.Resolve<IFlightMenu>().ExitFlight();
            }, 60, null);
            then(() =>
            {
                bool open = Pad().Container.Resolve<IFlightMenu>().IsOpen;
                bool asks = !MenuClosed("menu-confirm", "menu-confirm--closed");
                string question = MenuText("menu-confirm-text");
                Debug.Log($"PlayCapture: continue_from_entry leave with a failing store: still in flight {Pad() != null}, menu open {open}, "
                          + $"asks {asks} \"{question}\" [{MenuText("menu-confirm-yes")} / {MenuText("menu-confirm-no")}]");
                // 01b is the proof of B1: a run without the question on screen fails rather than filing a frame that shows nothing.
                if (!open || !asks || !question.StartsWith("Could not save", StringComparison.Ordinal)
                    || MenuText("menu-confirm-yes") != "LEAVE WITHOUT SAVING" || MenuText("menu-confirm-no") != "STAY")
                {
                    throw new InvalidOperationException("PlayCapture: continue_from_entry - EXIT with a failing store did not ask LEAVE WITHOUT SAVING / STAY.");
                }
            }, 10, null);
            shot("01b_leave_unsaved_asks");
            then(() =>
            {
                ClickMenu("menu-confirm-no");
                BlockSaves(Pad().Container, false);
            }, 2, null);
            // A frame after the click, so the line proves the question closed and the flight stayed.
            then(() =>
            {
                bool closed = MenuClosed("menu-confirm", "menu-confirm--closed");
                Debug.Log($"PlayCapture: continue_from_entry STAY: still in flight {Pad() != null}, question closed {closed}");
                if (!closed)
                {
                    throw new InvalidOperationException("PlayCapture: continue_from_entry - STAY did not close the question.");
                }
            }, 1, null);
            then(() =>
            {
                LogSaveList(Pad().Container, "before leaving");
                s_exitTime = Pad().Container.Resolve<Spatium.Core.Simulation.IUniverseReader>().Time;
                Leave(() => Pad().Container.Resolve<IFlightMenu>().ExitFlight());
            }, 2, null);
            then(() =>
            {
                EntryScreenPresenter screen = Entry().Container.Resolve<EntryScreenPresenter>();
                LogSaveList(Entry().Container, "entry screen");
                Debug.Log($"PlayCapture: continue_from_entry CONTINUE resumes {screen.ContinueSlot}");
            }, 40, () => Entry() != null);
            shot("02_entry_continue");
            then(() =>
            {
                EntryScreenPresenter screen = Entry().Container.Resolve<EntryScreenPresenter>();
                Entry().Container.Resolve<IEntryCommands>().ResumeAsync(screen.ContinueSlot).Forget();
            }, 2, () => Entry() != null);
            then(() =>
            {
                double now = Pad().Container.Resolve<Spatium.Core.Simulation.IUniverseReader>().Time;
                SessionRequest session = Pad().Container.Resolve<ISessionRequestSource>().CurrentSession;
                Debug.Log($"PlayCapture: continue_from_entry resumed: time {now:F3} vs the exit's {s_exitTime:F3} ({Math.Abs(now - s_exitTime):F3} s apart), "
                          + $"paused {Pad().Container.Resolve<IFlightHudModel>().Paused}, session '{session.Vehicle.Name}' from a save {session.Resumes} "
                          + $"origin {session.Origin}");
                LogFlight("resumed");
                LogAlert(Pad().Container, "resumed");
            }, 40, ArrivedOnPad);
            shot("03_continued_paused_at_save");
            then(() => Pad().Container.Resolve<IRevertCommands>().RevertToLaunch(), 2, null);
            then(() =>
            {
                LogFlight("after F10 (the launch autosave)");
                LogAlert(Pad().Container, "after F10");
            }, 40, null);
            shot("04_revert_to_launch_autosave");
            then(() =>
            {
                ISaveCatalogue catalogue = Pad().Container.Resolve<ISaveCatalogue>();
                foreach (SaveEntry entry in new System.Collections.Generic.List<SaveEntry>(catalogue.Entries))
                {
                    if (entry.Moment == AutosaveMoment.Launch)
                    {
                        catalogue.DeleteAsync(entry.SlotId, System.Threading.CancellationToken.None).Forget();
                        Debug.Log($"PlayCapture: continue_from_entry deleted the launch autosave {entry.SlotId}");
                    }
                }
            }, 20, null);
            then(() => Leave(() => Pad().Container.Resolve<IRevertCommands>().RevertToLaunch()), 2, null);
            then(() =>
            {
                SessionRequest session = Pad().Container.Resolve<ISessionRequestSource>().CurrentSession;
                Debug.Log($"PlayCapture: continue_from_entry pad rebuilt from the launch section: '{session.Vehicle.Name}' {session.Vehicle.Parts.Count} parts, "
                          + $"from a save {session.Resumes}, hall '{session.ReturnToAssembly.Name}'");
                Pad().Container.Resolve<Spatium.Gameplay.Cameras.ICameraCommands>().SetOrbit(125f, 6f, 150f);
                LogFlight("rebuilt pad");
            }, 60, ArrivedOnPad);
            shot("05_pad_rebuilt_from_launch_section");
        }

        static void BuildSettings(Action<Action, int, Func<bool>> then, Action<string> shot)
        {
            then(() => LogSettings(Entry().Container, "entry, defaults"), 30, () => Entry() != null);
            shot("01_entry_screen");
            then(() => Entry().Container.Resolve<MenuPages>().Settings.Open(), 10, null);
            shot("02_settings_defaults_key_reference");
            then(() =>
            {
                IUserSettingsWriter writer = Entry().Container.Resolve<IUserSettingsWriter>();
                writer.SetHudScale(1.3);
                writer.SetCockpitOverlay(OverlayChoice.Full);
                writer.SetReduceMotion(true);
                writer.SetHighContrast(true);
                writer.SetHints(false);
                writer.SetQuality(QualityChoice.Low);
                writer.SetMasterVolume(0.6);
                writer.SetEffectsVolume(0.4);
                writer.SetAmbienceVolume(0.2);
            }, 20, null);
            shot("03_settings_changed");
            then(() =>
            {
                LogSettings(Entry().Container, "changed");
                string file = Path.Combine(Entry().Container.Resolve<IStoragePaths>().SettingsDirectory, UserSettingsStore.FileId + ".json");
                Debug.Log("PlayCapture: settings file " + file + ":\n" + (File.Exists(file) ? File.ReadAllText(file) : "(missing)"));
                Entry().Container.Resolve<MenuPages>().TryStepBack();
            }, 10, null);
            shot("04_entry_at_130pct");
            then(() => Leave(() => Entry().Container.Resolve<IEntryCommands>().FlyStock(Entry().Container.Resolve<IStockVehicles>().Default.Id)), 2,
                () => Entry() != null);
            then(() =>
            {
                Pad().Container.Resolve<Spatium.Gameplay.Cameras.ICameraCommands>().SetOrbit(125f, 6f, 150f);
                LogSettings(Pad().Container, "in flight");
            }, 60, ArrivedOnPad);
            shot("05_flight_hud_130pct_high_contrast");
            then(() =>
            {
                Pad().Container.Resolve<IFlightMenu>().Open();
                Pad().Container.Resolve<MenuPages>().Settings.Open();
            }, 10, null);
            shot("06_flight_menu_settings");
            then(() => Pad().Container.Resolve<IUserSettingsWriter>().Reset(SettingsSection.Display), 10, null);
            shot("07_display_reset");
            then(() =>
            {
                Pad().Container.Resolve<IFlightMenu>().Close();
                LogSettings(Pad().Container, "after the display reset");
            }, 20, null);
            shot("08_hud_100pct_after_reset");
        }

        static void LogFlight(string tag)
        {
            IObjectResolver c = Pad().Container;
            var universe = c.Resolve<Spatium.Core.Simulation.IUniverseReader>();
            var met = new FormattedValue();
            c.Resolve<IUnitFormatter>().MissionClock(c.Resolve<IFlightHudModel>().MissionElapsed, met);
            string vehicle = universe.TryGetActiveVehicle(out IVehicleReader active)
                ? $"'{active.Name}' {active.Situation} r={active.Position.Magnitude:F0} v={active.Velocity.Magnitude:F1}"
                : "none";
            Debug.Log($"PlayCapture: {tag}: t={universe.Time:F3} met={met.Text} {vehicle} paused={c.Resolve<IFlightHudModel>().Paused} "
                      + $"flight={c.Resolve<IFlightIdentity>().FlightId}");
        }

        static void LogAlert(IObjectResolver c, string tag)
        {
            IAlertFeed alerts = c.Resolve<IAlertFeed>();
            string line = "none";
            if (alerts.HasAlert)
            {
                var words = new AlertText(c.Resolve<IUnitFormatter>());
                HudAlert alert = alerts.Current;
                words.Update(in alert);
                line = alert.Level + " " + words.Text;
            }

            Debug.Log($"PlayCapture: {tag}: alert line: {line}");
        }

        const string BlockedSuffix = ".blocked";

        /// <summary>
        /// Makes the scenario's saves folder unwritable (<paramref name="blocked"/>) or writable again: the folder moved aside and a plain file
        /// put in its place, so the store's atomic write fails (as a full disk would: <c>StorageFailed</c>).
        /// </summary>
        static void BlockSaves(IObjectResolver c, bool blocked)
        {
            string folder = c.Resolve<IStoragePaths>().SaveDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string aside = folder + BlockedSuffix;
            if (blocked && Directory.Exists(folder) && !Directory.Exists(aside))
            {
                Directory.Move(folder, aside);
                File.WriteAllText(folder, "the saves folder is blocked by play-capture (T13 B1)");
            }
            else if (!blocked && Directory.Exists(aside))
            {
                File.Delete(folder);
                Directory.Move(aside, folder);
            }

            Debug.Log($"PlayCapture: continue_from_entry saves folder {(blocked ? "blocked" : "restored")}: {folder}");
        }

        /// <summary>The flight menu's document (the capture reads and clicks it as the player would).</summary>
        static UnityEngine.UIElements.VisualElement MenuRoot()
        {
            foreach (UnityEngine.UIElements.UIDocument document in UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                UnityEngine.UIElements.VisualElement root = document.rootVisualElement?.Q("menu-root");
                if (root != null)
                {
                    return root;
                }
            }

            return null;
        }

        static string MenuText(string name)
        {
            UnityEngine.UIElements.VisualElement element = MenuRoot()?.Q(name);
            return element is UnityEngine.UIElements.TextElement text ? text.text : "-";
        }

        static bool MenuClosed(string name, string closedClass) => MenuRoot()?.Q(name)?.ClassListContains(closedClass) ?? true;

        static void ClickMenu(string name)
        {
            UnityEngine.UIElements.VisualElement button = MenuRoot()?.Q(name);
            if (button == null)
            {
                throw new InvalidOperationException($"PlayCapture: no menu element {name}");
            }

            // A Button's clicked comes from its Clickable (pointer up) or a submit; a synthetic ClickEvent never reaches it (S6 T15).
            using (UnityEngine.UIElements.NavigationSubmitEvent submit = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        static void LogSaveList(IObjectResolver c, string tag)
        {
            var text = new StringBuilder();
            foreach (SaveEntry entry in c.Resolve<ISaveCatalogue>().Entries)
            {
                text.Append(entry.Kind).Append(':').Append(entry.Name).Append('/').Append(entry.Moment).Append('/').Append(entry.FlightId).Append(' ');
            }

            Debug.Log($"PlayCapture: {tag}: saves {text}");
        }

        static void LogSettings(IObjectResolver c, string tag)
        {
            IUserSettings s = c.Resolve<IUserSettings>();
            CultureInfo inv = CultureInfo.InvariantCulture;
            string flight = string.Empty;
            if (Pad() != null && c == Pad().Container)
            {
                IViewPreferences view = c.Resolve<IViewPreferences>();
                flight = $" | view: reduce motion {view.ReduceMotion}, overlay {view.CockpitOverlay} | tier {c.Resolve<GraphicsQualityTier>().name}"
                         + $" | listener volume {AudioListener.volume.ToString("F2", inv)}";
            }

            Debug.Log($"PlayCapture: settings {tag}: HUD {s.HudScale.ToString("F2", inv)}, overlay {s.CockpitOverlay}, reduce motion {s.ReduceMotion}, "
                      + $"contrast {s.HighContrast}, hints {s.Hints}, quality {s.Quality}, volumes {s.MasterVolume.ToString("F2", inv)}/"
                      + $"{s.EffectsVolume.ToString("F2", inv)}/{s.AmbienceVolume.ToString("F2", inv)}{flight}");
        }
    }
}
