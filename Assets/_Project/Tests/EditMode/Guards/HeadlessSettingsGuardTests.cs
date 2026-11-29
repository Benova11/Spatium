using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Spatium.Core.Headless;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using UnityEditor;

namespace Spatium.Tests.EditMode.Guards
{
    /// <summary>
    /// The guard against a second home for the simulation's tunables (gate-4 S2): the headless world (the tests' and the proofs') flies
    /// <see cref="HeadlessWorldSettings.Default"/> — Core's <c>*.Default</c>s — while the game flies what its settings assets map to. Until
    /// App fills the bundle from the assets (Sprint 8), the two must be the same numbers: every record the sandbox scope registers from
    /// <c>SimulationSettings.asset</c>, <c>PlanningSettings.asset</c> and <c>FlightControlSettings.asset</c> is compared, value by value, with
    /// the bundle's. A deliberate retune of an asset fails here until Core's default (or the bundle App passes) follows.
    /// Unity only: it loads the shipping assets.
    /// </summary>
    public sealed class HeadlessSettingsGuardTests
    {
        const string Config = "Assets/_Project/ScriptableObjects/Config/";

        /// <summary>Doubles are compared to this relative tolerance: an asset stores degrees, days or kilopascals and converts.</summary>
        const double RelativeTolerance = 1e-12;

        const int MaxDepth = 8;

        [Test]
        public void The_settings_assets_map_to_what_the_headless_world_flies_by_default()
        {
            SimulationSettingsAsset simulation = Load<SimulationSettingsAsset>(Config + "SimulationSettings.asset");
            PlanningSettingsAsset planning = Load<PlanningSettingsAsset>(Config + "PlanningSettings.asset");
            FlightControlSettings flight = Load<FlightControlSettings>(Config + "FlightControlSettings.asset");
            VehicleSystemsSettingsData systems = simulation.VehicleSystems;
            HeadlessWorldSettings world = HeadlessWorldSettings.Default;

            var differences = new List<string>();
            Compare("SimulationSettings", simulation.ToSimulationSettings(), world.Simulation, differences, 0);
            Compare("RailsSettings", simulation.ToRailsSettings(), world.Rails, differences, 0);
            Compare("ContactSettings", simulation.ToContactSettings(), world.Contact, differences, 0);
            Compare("ThermalSettings", simulation.ToThermalSettings(), world.Thermal, differences, 0);
            Compare("AttitudeControllerSettings", simulation.ToAttitudeControllerSettings(), world.AttitudeController, differences, 0);
            Compare("TerrainCommitClearance", simulation.TerrainCommitClearance, world.TerrainCommitClearance, differences, 0);
            Compare("PadRadius", simulation.PadRadius, world.PadRadius, differences, 0);
            Compare("PowerSettings", systems.ToPowerSettings(), world.Power, differences, 0);
            Compare("LifeSupportSettings", systems.ToLifeSupportSettings(), world.LifeSupport, differences, 0);
            Compare("CommsSettings", systems.ToCommsSettings(), world.Comms, differences, 0);
            Compare("AttitudePropellantSettings", systems.ToAttitudePropellantSettings(), world.AttitudePropellant, differences, 0);
            Compare("SystemsForecastSettings", systems.ToForecastSettings(), world.Forecast, differences, 0);
            Compare("PredictionSettings", planning.ToPredictionSettings(), world.Prediction, differences, 0);
            Compare("PlanningSettings", planning.ToPlanningSettings(), world.Planning, differences, 0);
            Compare("NodeExecutionSettings", flight.NodeExecution, world.NodeExecution, differences, 0);
            Compare("DescentSettings", flight.Descent, world.Descent, differences, 0);
            Compare("StagingSettings", flight.Staging, world.Staging, differences, 0);
            Compare("SurfaceAscentSettings", flight.SurfaceAscent, world.SurfaceAscent, differences, 0);
            Compare("EntryGuidanceSettings", flight.EntryGuidance, world.EntryGuidance, differences, 0);
            Compare("ReturnPlanningSettings", flight.ReturnPlanning, world.ReturnPlanning, differences, 0);
            Compare("SiteFootprintRadius", flight.SiteFootprintRadius, world.SiteFootprintRadius, differences, 0);

            Assert.That(differences, Is.Empty, "the settings assets against HeadlessWorldSettings.Default:\n" + string.Join("\n", differences));
        }

        /// <summary>Walks two values of the same shape — numbers, strings, enums, lists, then every instance field — and notes each difference by path.</summary>
        static void Compare(string path, object asset, object world, List<string> differences, int depth)
        {
            if (asset == null || world == null)
            {
                if (!ReferenceEquals(asset, world))
                {
                    differences.Add($"{path}: asset {asset ?? "null"}, headless {world ?? "null"}");
                }

                return;
            }

            Type type = asset.GetType();
            if (type != world.GetType())
            {
                differences.Add($"{path}: asset is a {type.Name}, headless a {world.GetType().Name}");
                return;
            }

            if (asset is double || asset is float)
            {
                double a = Convert.ToDouble(asset), b = Convert.ToDouble(world);
                bool same = a.Equals(b) || System.Math.Abs(a - b) <= RelativeTolerance * System.Math.Max(System.Math.Abs(a), System.Math.Abs(b));
                if (!same)
                {
                    differences.Add($"{path}: asset {a:R}, headless {b:R}");
                }

                return;
            }

            if (type.IsPrimitive || type.IsEnum || asset is string || asset is decimal)
            {
                if (!asset.Equals(world))
                {
                    differences.Add($"{path}: asset {asset}, headless {world}");
                }

                return;
            }

            if (depth >= MaxDepth)
            {
                differences.Add($"{path}: deeper than {MaxDepth} levels (not compared)");
                return;
            }

            if (asset is IEnumerable assetItems)
            {
                var a = new List<object>();
                var b = new List<object>();
                foreach (object item in assetItems)
                {
                    a.Add(item);
                }

                foreach (object item in (IEnumerable)world)
                {
                    b.Add(item);
                }

                if (a.Count != b.Count)
                {
                    differences.Add($"{path}: asset has {a.Count} entries, headless {b.Count}");
                    return;
                }

                for (int i = 0; i < a.Count; i++)
                {
                    Compare($"{path}[{i}]", a[i], b[i], differences, depth + 1);
                }

                return;
            }

            // Every instance field, private ones and auto-property backing fields included (a table may show no public value at all).
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            int compared = 0;
            for (Type declaring = type; declaring != null && declaring != typeof(object); declaring = declaring.BaseType)
            {
                foreach (FieldInfo field in declaring.GetFields(Fields))
                {
                    Compare($"{path}.{Name(field)}", field.GetValue(asset), field.GetValue(world), differences, depth + 1);
                    compared++;
                }
            }

            if (compared == 0)
            {
                differences.Add($"{path}: a {type.Name} holds no value to compare");
            }
        }

        /// <summary>A field's name as its property reads (<c>&lt;FixedStep&gt;k__BackingField</c> → <c>FixedStep</c>).</summary>
        static string Name(FieldInfo field)
        {
            string name = field.Name;
            int close = name.IndexOf('>');
            return name.Length > 0 && name[0] == '<' && close > 1 ? name.Substring(1, close - 1) : name;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }
    }
}
