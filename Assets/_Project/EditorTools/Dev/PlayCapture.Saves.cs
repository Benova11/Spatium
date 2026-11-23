using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Meta.Saves;
using Spatium.Services.Runtime;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using Spatium.UI.Saves;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The save screens' proof (S6 T6b; living-vehicle UX §11, §18 items 10–11), from the LV-9 lander stack in lunar orbit, in the scenario's own
    /// save root (<c>SPATIUM_SAVE_ROOT</c>, set by play-capture.sh):
    /// <list type="bullet">
    /// <item><c>save_load</c>: the first autosave (hint #7, the indicator); <c>F5</c>; flown on; <c>F9</c> armed, lapsed; <c>F9</c> twice — the
    /// quicksave's moment back, paused, the advisory; the same 2 s at 10× after two loads give the same state (identical continuation); SAVE as
    /// a name, the overwrite question, the list with several kinds, delete.</item>
    /// <item><c>load_failures</c>: a quicksave rewritten into a damaged file, an unreadable one, a newer version's, one with three parts
    /// changed and one with a part this build lacks — each load's message in §11.4's words; Busy; delete the damaged; Load anyway.</item>
    /// </list>
    /// </summary>
    static partial class PlayCapture
    {
        static double s_quicksaveTime = double.NaN;
        static string s_firstRun;

        static bool BuildSaves(string name, List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => { LogSaves(c, shot); Capture(c, shot); });

            switch (name)
            {
                case "save_load":
                    At(0.1, c => FlyRequest(c, LunarOrbitStart.Request(c.Container)));
                    At(0.6, c =>
                    {
                        c.Camera.SetOrbit(150f, 10f, 60f);
                        c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
                        // The flight's first milestone autosave (the orbit reached, as on the way out): hint #7 and the indicator.
                        R<ISimulationCheckpoints>(c).Take(CheckpointKind.OrbitReached, vehicle.ReferenceBody, -1);
                    });
                    Shot(1.0, "01_first_autosave_hint7_indicator");
                    At(1.2, c => R<IQuickSaveKeys>(c).PressQuicksave());
                    Shot(1.6, "02_quicksave_indicator");
                    At(1.7, c => s_quicksaveTime = Quicksave(c)?.Summary.SimulationTime ?? double.NaN);
                    At(1.8, c => c.Warp.SetRate(100));
                    At(4.6, c => c.Warp.SetRate(1));
                    Shot(4.8, "03_flown_on");
                    At(5.0, c => R<IQuickSaveKeys>(c).PressQuickload());
                    Shot(5.3, "04_f9_armed_caution");
                    Shot(7.6, "05_f9_lapsed_after_2s");
                    At(7.8, c => R<IQuickSaveKeys>(c).PressQuickload());
                    At(7.85, c => R<IQuickSaveKeys>(c).PressQuickload());
                    At(8.3, c => Debug.Log($"PlayCapture: save_load loaded: time {c.Universe.Time:F3} vs the quicksave's {s_quicksaveTime:F3} — "
                                           + (Math.Abs(c.Universe.Time - s_quicksaveTime) < 1e-6 ? "back at the quicksave" : "NOT the quicksave")
                                           + $"; paused {R<IFlightHudModel>(c).Paused}"));
                    Shot(8.35, "06_loaded_paused_advisory");
                    // Identical continuation (§18 item 10): from the load, 2 s at 10×, twice — the same state both times.
                    At(8.5, Resume10x);
                    At(10.5, c => { s_firstRun = Fingerprint(c); c.Warp.SetRate(1); });
                    At(10.7, c => R<IQuickSaveKeys>(c).PressQuickload());
                    At(10.75, c => R<IQuickSaveKeys>(c).PressQuickload());
                    At(11.5, Resume10x);
                    At(13.5, c =>
                    {
                        string second = Fingerprint(c);
                        c.Warp.SetRate(1);
                        Debug.Log($"PlayCapture: save_load continuation after load 1: {s_firstRun}");
                        Debug.Log($"PlayCapture: save_load continuation after load 2: {second}");
                        Debug.Log("PlayCapture: save_load continuation " + (second == s_firstRun ? "IDENTICAL" : "DIFFERS"));
                    });
                    At(14.0, c =>
                    {
                        R<IFlightMenu>(c).Open();
                        R<MenuPages>(c).Saves.Open(SaveScreenMode.Save);
                        R<ISaveScreenCommands>(c).SetName("before PDI");
                        R<ISaveScreenCommands>(c).Commit();
                    });
                    Shot(14.6, "07_save_screen_named");
                    At(14.8, c =>
                    {
                        R<ISaveScreenCommands>(c).SetName("before PDI");
                        R<ISaveScreenCommands>(c).Commit();
                    });
                    Shot(15.0, "08_overwrite_confirm");
                    At(15.1, c => R<ISaveScreenCommands>(c).AnswerPrimary());
                    Shot(15.6, "09_overwritten");
                    At(15.7, c => R<IFlightSaver>(c).AutosaveAsync(AutosaveMoment.Periodic, System.Threading.CancellationToken.None).Forget());
                    At(16.0, c =>
                    {
                        R<ISaveScreens>(c).Open(SaveScreenMode.Load);
                        R<ISaveScreenCommands>(c).ShowAll(false);
                    });
                    Shot(16.4, "10_load_list_kinds");
                    At(16.5, c =>
                    {
                        R<ISaveCatalogue>(c).TryGetNamed("before PDI", out SaveEntry named);
                        R<ISaveScreenCommands>(c).Select(named?.SlotId);
                        R<ISaveScreenCommands>(c).Delete();
                    });
                    Shot(16.8, "11_delete_confirm");
                    At(16.9, c => R<ISaveScreenCommands>(c).AnswerPrimary());
                    Shot(17.3, "12_deleted");
                    At(17.4, c => R<IFlightMenu>(c).CloseLeavingPaused());
                    Shot(17.8, "13_back_in_flight_paused");
                    return true;

                case "load_failures":
                    At(0.1, c => FlyRequest(c, LunarOrbitStart.Request(c.Container)));
                    At(0.6, c => c.Camera.SetOrbit(150f, 10f, 60f));
                    Shot(0.75, "00a_in_orbit");
                    At(0.8, c => R<IQuickSaveKeys>(c).PressQuicksave());
                    Shot(1.2, "00b_quicksaved");
                    At(1.5, Craft);
                    Shot(1.8, "00c_files_crafted");
                    At(2.0, c =>
                    {
                        R<IFlightMenu>(c).Open();
                        R<ISaveScreens>(c).Open(SaveScreenMode.Load);
                        R<ISaveScreenCommands>(c).ShowAll(true);
                    });
                    Shot(2.6, "01_list_damaged_files_listed");
                    double t = 2.8;
                    foreach ((string slot, string shot) in new[]
                             {
                                 ("n-damaged", "02_damaged_with_details"), ("n-newer", "03_newer_version"), ("n-unknown", "04_unknown_part"),
                                 ("n-garbage", "05_unreadable_file"),
                             })
                    {
                        string s = slot;
                        At(t, c => { R<ISaveScreenCommands>(c).Select(s); R<ISaveScreenCommands>(c).Commit(); });
                        Shot(t + 0.4, shot);
                        At(t + 0.5, c => Debug.Log($"PlayCapture: load_failures {s}: \"{R<ISaveScreenCommands>(c).Message}\""));
                        if (s != "n-garbage")
                        {
                            // Close the message (the unreadable file's stays: its [Delete] is next).
                            At(t + 0.6, c => R<ISaveScreenCommands>(c).AnswerSecondary());
                        }

                        t += 0.8;
                    }

                    // The unreadable file's [Delete]: the others stay.
                    At(t, c => R<ISaveScreenCommands>(c).AnswerPrimary());
                    Shot(t + 0.5, "06_damaged_deleted_others_stay");
                    t += 0.8;
                    At(t, c =>
                    {
                        // A second load asked while one is under way: Busy (the first asks for a save that is gone, so it changes nothing).
                        IFlightLoader loader = R<IFlightLoader>(c);
                        SaveEntry quick = Quicksave(c);
                        loader.LoadAsync("n-gone", ContentPolicy.RefuseChanged, System.Threading.CancellationToken.None).Forget();
                        FlightLoadResult busy = loader.LoadAsync(quick.SlotId, ContentPolicy.RefuseChanged, System.Threading.CancellationToken.None)
                            .GetAwaiter().GetResult();
                        R<ISaveScreens>(c).ShowLoadFailure(quick, busy);
                    });
                    Shot(t + 0.4, "07_busy");
                    At(t + 0.5, c => R<ISaveScreenCommands>(c).AnswerSecondary());
                    t += 1.0;
                    At(t, c =>
                    {
                        R<ISaveScreens>(c).Open(SaveScreenMode.Load);
                        R<ISaveScreenCommands>(c).ShowAll(true);
                        R<ISaveScreenCommands>(c).Select("n-changed");
                        R<ISaveScreenCommands>(c).Commit();
                    });
                    Shot(t + 0.4, "08_parts_changed_load_anyway");
                    At(t + 0.5, c => Debug.Log($"PlayCapture: load_failures n-changed: \"{R<ISaveScreenCommands>(c).Message}\""));
                    At(t + 0.6, c => R<ISaveScreenCommands>(c).AnswerPrimary());
                    Shot(t + 1.4, "09_loaded_anyway_paused");
                    return true;

                default:
                    return false;
            }
        }

        static T R<T>(Context c) => c.Container.Resolve<T>();

        /// <summary>Out of the load's pause, at 10×.</summary>
        static void Resume10x(Context c)
        {
            if (R<IFlightHudModel>(c).Paused)
            {
                c.Warp.TogglePause();
            }

            c.Warp.SetRate(10);
        }

        /// <summary>This flight's newest quicksave.</summary>
        static SaveEntry Quicksave(Context c)
        {
            foreach (SaveEntry entry in R<ISaveCatalogue>(c).Entries)
            {
                if (entry.Kind == SaveSlotKind.Quick && entry.FlightId == R<IFlightIdentity>(c).FlightId)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>The state's fingerprint at display precision beyond doubt: time, position and velocity bits.</summary>
        static string Fingerprint(Context c)
        {
            c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            return string.Format(CultureInfo.InvariantCulture, "t={0:R} r=({1:R},{2:R},{3:R}) v=({4:R},{5:R},{6:R})", c.Universe.Time, vehicle.Position.X,
                vehicle.Position.Y, vehicle.Position.Z, vehicle.Velocity.X, vehicle.Velocity.Y, vehicle.Velocity.Z);
        }

        /// <summary>
        /// The broken files, from the flight's quicksave in the scenario's save root: damaged (cut at two thirds: its head still lists it), an
        /// unreadable one, a newer version's (format 2), three parts changed (their content hashes), a part this build lacks.
        /// </summary>
        static void Craft(Context c)
        {
            SaveEntry quick = Quicksave(c);
            string folder = R<IStoragePaths>(c).SaveDirectory;
            string text = File.ReadAllText(Path.Combine(folder, quick.SlotId + SaveFormat.Extension));
            string Named(string body, string name) => body.Replace("\"kind\":\"Quick\",\"name\":\"quicksave\"", "\"kind\":\"Named\",\"name\":\"" + name + "\"");
            void Write(string slot, string body) => File.WriteAllText(Path.Combine(folder, slot + SaveFormat.Extension), body);

            string damaged = Named(text, "damaged");
            Write("n-damaged", damaged.Substring(0, damaged.Length * 2 / 3));
            Write("n-garbage", "this is not a Spatium save");
            Write("n-newer", Named(text, "from a newer version").Replace("\"format_version\":" + SaveFormat.Version, "\"format_version\":" + (SaveFormat.Version + 1)));
            int changedParts = 0;
            string changed = Regex.Replace(Named(text, "parts changed"), "\\[\"part\",\"([^\"]+)\",\"([^\"]+)\"\\]",
                m => changedParts++ < 3 ? "[\"part\",\"" + m.Groups[1].Value + "\",\"0000\"]" : m.Value);
            Write("n-changed", changed);
            bool replaced = false;
            string unknown = Regex.Replace(Named(text, "unknown part"), "\\[\"part\",\"([^\"]+)\",", m =>
            {
                if (replaced)
                {
                    return m.Value;
                }

                replaced = true;
                return "[\"part\",\"antenna_hga_mk2\",";
            });
            Write("n-unknown", unknown);
            R<ISaveCatalogue>(c).RefreshAsync(System.Threading.CancellationToken.None).Forget();
            Debug.Log($"PlayCapture: load_failures crafted 5 files from {quick.SlotId} in {folder} ({changedParts} part records, 3 changed)");
        }

        /// <summary>The saves as listed and what the HUD says about them: the alert line's words, the indicator, the hint.</summary>
        static void LogSaves(Context c, string tag)
        {
            var text = new StringBuilder();
            foreach (SaveEntry entry in R<ISaveCatalogue>(c).Entries)
            {
                text.Append(entry.Kind).Append(':').Append(entry.Name).Append('/').Append(entry.Compatibility).Append(' ');
            }

            IAlertFeed alerts = R<IAlertFeed>(c);
            string line = "none";
            if (alerts.HasAlert)
            {
                var words = new AlertText(R<IUnitFormatter>(c));
                HudAlert alert = alerts.Current;
                words.Update(in alert);
                line = alert.Level + " " + words.Text;
            }

            Debug.Log($"PlayCapture: saves {tag}: {text}| alert: {line} | hint {R<IHintFeed>(c).Current} | armed {R<IQuickSaveKeys>(c).QuickloadArmed}"
                      + $" | paused {R<IFlightHudModel>(c).Paused} | menu {R<IFlightMenu>(c).IsOpen} | message \"{R<ISaveScreenCommands>(c).Message}\"");
        }
    }
}
