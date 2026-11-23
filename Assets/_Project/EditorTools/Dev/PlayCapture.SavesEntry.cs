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
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The save screens' proof across scenes (S6 T6b; living-vehicle UX §11.3, §12, §18 item 12), in the scenario's own save root:
    /// <list type="bullet">
    /// <item><c>continue_from_entry</c>: LV-1 launched from the pad (the launch autosave), a quicksave in flight, EXIT (the leaving autosave) →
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
