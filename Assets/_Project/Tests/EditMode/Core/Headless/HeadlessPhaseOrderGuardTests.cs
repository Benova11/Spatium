using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Spatium.Core.Headless;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Headless
{
    /// <summary>
    /// The guard against a third composition root drifting (S7 T1): the headless world's step (<see cref="HeadlessWorld"/>, the one the tests
    /// and the proofs fly) must run the sandbox scope's phases in the scope's order. In the fast loop the scope's order is read from its source
    /// (<c>FlightSceneInstaller</c>'s <c>new SimulationPhaseOrder(…)</c>, which <c>SandboxLifetimeScope</c> registers: the types it resolves, in order); the Unity suite also compares the
    /// resolved scope (<c>SandboxScopeResolveTests</c>). The headless world's step probe is its one extra phase and is left out.
    /// </summary>
    public sealed class HeadlessPhaseOrderGuardTests
    {
        [Test]
        public void The_headless_step_runs_the_sandbox_scopes_phases_in_its_order()
        {
            List<string> scope = ScopePhaseOrder();
            Assert.That(scope.Count, Is.GreaterThanOrEqualTo(15), "the scope's phase order was found in its source");
            Assert.That(HeadlessPhaseOrder(), Is.EqualTo(scope), "HeadlessWorld's phases against SandboxLifetimeScope's SimulationPhaseOrder");
        }

        /// <summary>The headless world's phase types in order (with height fields committed in the step, as the game does), the probe left out.</summary>
        public static List<string> HeadlessPhaseOrder()
        {
            TestSimulation world = TestSimulation.EarthAndMoon(TestSimulation.DefaultParts(), new HeightFieldRegistry());
            var names = new List<string>();
            foreach (ISimulationPhase phase in world.Phases)
            {
                if (!(phase is StepProbePhase))
                {
                    names.Add(phase.GetType().Name);
                }
            }

            return names;
        }

        /// <summary>The simple type names <c>SandboxLifetimeScope</c> resolves into its <c>SimulationPhaseOrder</c>, in order.</summary>
        static List<string> ScopePhaseOrder()
        {
            string source = File.ReadAllText(ScopeSource());
            int start = source.IndexOf("new SimulationPhaseOrder(", System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "SandboxLifetimeScope builds a SimulationPhaseOrder");
            int end = source.IndexOf("Lifetime.Scoped", start, System.StringComparison.Ordinal);
            var names = new List<string>();
            foreach (Match match in Regex.Matches(source.Substring(start, end - start), @"Resolve<([\w.]+)>\(\)"))
            {
                string type = match.Groups[1].Value;
                names.Add(type.Substring(type.LastIndexOf('.') + 1));
            }

            return names;
        }

        static string ScopeSource([CallerFilePath] string here = "")
        {
            // Tests/EditMode/Core/Headless/<this file> → Assets/_Project/Code/App/Installers/FlightSceneInstaller.cs (relative paths from the project root in
            // Unity): the flight scene's simulation — the sandbox scope's and the watched flight's — is registered there (S8 T6).
            string project = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", "..", "..", "..", ".."));
            return Path.Combine(project, "Code", "App", "Installers", "FlightSceneInstaller.cs");
        }
    }
}
