using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary><c>mission_round_trip</c>'s read-outs (S5 T8): the stages left behind, propellant, budget lines from the one home, the entry and alert lines.</summary>
    static partial class PlayCapture
    {
        static IVehicleReader DescentStage(Context c, IVehicleReader active)
        {
            foreach (IVehicleReader v in c.Universe.Vehicles)
            {
                if (v.Id != active.Id && Propellant(v, LanderPart) >= 0 && HasPart(v, LanderPart))
                {
                    return v;
                }
            }

            return null;
        }

        static bool HasPart(IVehicleReader vehicle, string definition)
        {
            foreach (IPartReader part in vehicle.Parts)
            {
                if (part.DefinitionId == definition)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The descent stage's engines as the lift-off leaves them: held, lit, thrust.</summary>
        static string DescentEngines(IVehicleReader descent)
        {
            var text = new System.Text.StringBuilder("engines");
            foreach (IPartReader part in descent.Parts)
            {
                foreach (IPartModuleReader module in part.Modules)
                {
                    if (module is IEngineModuleReader engine)
                    {
                        text.Append($" [{part.DefinitionId} held={engine.HeldOff} lit={engine.Ignited} thrust={engine.CurrentThrust:F0} N]");
                    }
                }
            }

            return text.ToString();
        }

        /// <summary>Tank contents (kg) of the parts with <paramref name="definition"/>; −1 with none.</summary>
        static double Propellant(IVehicleReader vehicle, string definition)
        {
            double amount = -1;
            foreach (IPartReader part in vehicle.Parts)
            {
                if (part.DefinitionId != definition)
                {
                    continue;
                }

                amount = Math.Max(0, amount);
                foreach (IPartModuleReader module in part.Modules)
                {
                    amount += module is ITankModuleReader tank ? tank.Amount : 0.0;
                }
            }

            return amount;
        }

        static void DeleteFlownNode(Context c, IVehicleReader vehicle)
        {
            IPlanningReadModel planning = Planning(c);
            for (int i = planning.Nodes.Count - 1; i >= 0; i--)
            {
                if (planning.Nodes[i].Id == s_missionNode)
                {
                    Commands(c).DeleteNode(s_missionNode);
                }
            }
        }

        static Spatium.Core.Mission.MissionRecord Record(Context c) => c.Container.Resolve<Spatium.Core.Mission.IMissionRecordReader>().Record;

        /// <summary>A leg's budget line (the one home: the mission catalogue's lunar landing and return, as the game's planner reads it).</summary>
        static double BudgetOf(Context c, string legId)
        {
            ILaunchSite site = c.Container.Resolve<ILaunchSite>();
            AscentParameters ascent = c.Container.Resolve<FlightControlSettings>().AscentProgram;
            MissionTargetDefinition target = MissionTargetCatalog.For(c.Container.Resolve<IBodyCatalog>().Get(site.Body), site, ascent.LaunchAzimuth, ascent.TargetAltitude)
                .LunarLandingAndReturn;
            foreach (MissionLegDefinition leg in target.Legs)
            {
                if (leg.Id == legId)
                {
                    return leg.DeltaV;
                }
            }

            return double.NaN;
        }

        /// <summary>The current path's entry (the HUD's prediction): γ_EI, the interface time, the landing.</summary>
        static string EntryLine(Context c)
        {
            EntryPrediction p = c.Container.Resolve<IEntryHudModel>().Prediction;
            return !p.HasEntry ? "no entry on the path"
                : $"γ_EI {p.FlightPathAngle * 180 / Math.PI:F3} deg at {MissionMet(p.InterfaceTime)}, landing {p.LandingPoint.Latitude * 180 / Math.PI:F2}, {p.LandingPoint.Longitude * 180 / Math.PI:F2} {p.LandingKind}";
        }

        static string AlertLine(Context c)
        {
            IAlertFeed alerts = c.Container.Resolve<IAlertFeed>();
            if (!alerts.HasAlert)
            {
                return "no alert";
            }

            var words = new Spatium.UI.Hud.AlertText(c.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>());
            HudAlert current = alerts.Current;
            words.Update(in current);
            return current.Level + " '" + words.Text + "'";
        }

        static string CheckpointsText(Context c)
        {
            var text = new System.Text.StringBuilder();
            foreach (Spatium.Core.Simulation.Checkpoint checkpoint in c.Container.Resolve<Spatium.Core.Simulation.ISimulationCheckpoints>().Checkpoints)
            {
                text.Append(checkpoint.Kind).Append('@').Append(MissionMet(checkpoint.Time)).Append(' ');
            }

            return text.ToString();
        }

        static void RoundTrip(Context c, string line) => Debug.Log("PlayCapture: mission_round_trip " + line);
    }
}
