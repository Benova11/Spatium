// Mechanical enforcement of the assembly boundaries in docs/architecture/spatium-architecture-rules.md
// Sec.10 and Sec.12. These rules erode one convenient reference at a time, so they are asserted
// here rather than left to review.

using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;

namespace Spatium.Tests.EditMode.Guards
{
    public sealed class ArchitectureGuardTests
    {
        const string Core = "Spatium.Core";
        const string App = "Spatium.App";

        // Player assemblies: these are what ships. Editor compiles inject platform-extension DLLs
        // into every assembly regardless of its asmdef.
        static Assembly[] Shipped() => CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies);

        static Assembly Find(string name)
        {
            var assembly = Shipped().FirstOrDefault(a => a.name == name);
            Assert.That(assembly, Is.Not.Null, $"Assembly '{name}' was not compiled. It must exist and contain at least one script.");
            return assembly;
        }

        [Test]
        public void Core_is_pure_CSharp_and_never_sees_the_engine()
        {
            var engine = Find(Core).compiledAssemblyReferences
                .Select(System.IO.Path.GetFileName)
                .Where(f => f.StartsWith("UnityEngine") || f.StartsWith("UnityEditor"))
                .ToArray();

            Assert.That(engine, Is.Empty, $"{Core} must stay pure C# (rules Sec.12). Found: " + string.Join(", ", engine));
        }

        [Test]
        public void Core_never_depends_upward()
        {
            var refs = Find(Core).assemblyReferences.Select(r => r.name).ToArray();
            Assert.That(refs, Is.Empty, $"{Core} must not depend on any other assembly (rules Sec.12). Found: " + string.Join(", ", refs));
        }

        const string Company = "Spatium.Company";

        [Test]
        public void Company_is_pure_CSharp_and_never_sees_the_engine()
        {
            var engine = Find(Company).compiledAssemblyReferences
                .Select(System.IO.Path.GetFileName)
                .Where(f => f.StartsWith("UnityEngine") || f.StartsWith("UnityEditor"))
                .ToArray();

            Assert.That(engine, Is.Empty, $"{Company} is the pure company game (ADR-0025). Found: " + string.Join(", ", engine));
        }

        [Test]
        public void Company_references_no_other_assembly()
        {
            // It sees the flight simulation only through its own contracts (Spatium.Company.Flight); the adapters that implement them over
            // Core live in Spatium.Gameplay (Gameplay/Company; rules Sec.12), and Spatium.App registers them.
            var refs = Find(Company).assemblyReferences.Select(r => r.name).ToArray();
            Assert.That(refs, Is.Empty, $"{Company} must not reference Core or any other assembly (ADR-0025). Found: " + string.Join(", ", refs));
        }

        [Test]
        public void Nothing_depends_on_the_composition_root()
        {
            var offenders = Shipped()
                .Where(a => a.name.StartsWith("Spatium.") && a.name != App)
                .Where(a => a.assemblyReferences.Any(r => r.name == App))
                .Select(a => a.name)
                .ToArray();

            Assert.That(offenders, Is.Empty, $"{App} is the composition root; nothing may reference it (rules Sec.1). Found: " + string.Join(", ", offenders));
        }

        static readonly string[] AddressablesAssemblies = { "Unity.Addressables", "Unity.ResourceManager", "UniTask.Addressables" };

        [Test]
        public void Only_Services_references_Addressables()
        {
            var offenders = Shipped()
                .Where(a => a.name.StartsWith("Spatium.") && a.name != "Spatium.Services")
                .Where(a => a.assemblyReferences.Any(r => AddressablesAssemblies.Contains(r.name)))
                .Select(a => a.name)
                .ToArray();

            Assert.That(offenders, Is.Empty, "Addressables is wrapped by IAssetService in Spatium.Services (rules Sec.8/Sec.10). Found: " + string.Join(", ", offenders));
        }

        [Test]
        public void Services_never_depends_upward()
        {
            var upward = Find("Spatium.Services").assemblyReferences
                .Select(r => r.name)
                .Where(r => r.StartsWith("Spatium.") && r != Core)
                .ToArray();

            Assert.That(upward, Is.Empty, "Spatium.Services sits directly on Core (rules Sec.12). Found: " + string.Join(", ", upward));
        }

        [Test]
        public void Only_the_composition_root_registers_MessagePipe()
        {
            var offenders = Shipped()
                .Where(a => a.name.StartsWith("Spatium.") && a.name != App)
                .Where(a => a.assemblyReferences.Any(r => r.name == "MessagePipe.VContainer"))
                .Select(a => a.name)
                .ToArray();

            Assert.That(offenders, Is.Empty, "Brokers are registered only in Spatium.App (rules Sec.1/Sec.5). Found: " + string.Join(", ", offenders));
        }

        [Test]
        public void Gameplay_never_references_UI_Meta_or_Platform()
        {
            var refs = Find("Spatium.Gameplay").assemblyReferences.Select(r => r.name).ToArray();
            var upward = refs.Where(r => r == "Spatium.UI" || r == "Spatium.Meta" || r == "Spatium.Platform").ToArray();

            Assert.That(upward, Is.Empty, "Gameplay publishes events; UI, Meta and Platform subscribe (rules Sec.5/Sec.12). Found: " + string.Join(", ", upward));
        }

        [Test]
        public void Meta_never_references_UI_or_Gameplay()
        {
            var refs = Find("Spatium.Meta").assemblyReferences.Select(r => r.name).ToArray();
            var sideways = refs.Where(r => r == "Spatium.UI" || r == "Spatium.Gameplay").ToArray();

            Assert.That(sideways, Is.Empty, "Meta (saves, craft files) sits beside Gameplay and below UI (rules Sec.12). Found: " + string.Join(", ", sideways));
        }

        [System.Serializable]
        sealed class AssemblyDefinition
        {
            public string[] references = System.Array.Empty<string>();
            public string[] defineConstraints = System.Array.Empty<string>();
        }

        [Test]
        public void Diagnostics_ships_only_in_the_smoke_build()
        {
            // Rules Sec.12: diagnostics live in their own assembly, out of shipping builds. The smoke build adds the define it is constrained to.
            var asmdef = UnityEngine.JsonUtility.FromJson<AssemblyDefinition>(
                System.IO.File.ReadAllText("Assets/_Project/Code/Diagnostics/Spatium.Diagnostics.asmdef"));

            Assert.That(asmdef.defineConstraints, Has.Member("SPATIUM_SMOKE"), "Spatium.Diagnostics must compile only in the smoke build variant.");
            Assert.That(Shipped().Select(a => a.name), Has.No.Member("Spatium.Diagnostics"), "A shipping (non-smoke) build must not contain Spatium.Diagnostics.");
            Assert.That(asmdef.references, Has.No.Member(App), "Spatium.Diagnostics is composed by Spatium.App, never the other way (rules Sec.1).");
        }

        [Test]
        public void UI_never_references_the_composition_root()
        {
            var refs = Find("Spatium.UI").assemblyReferences.Select(r => r.name).ToArray();

            Assert.That(refs, Has.No.Member("Spatium.App"), "Only Spatium.App composes; UI is composed by it (rules Sec.1/Sec.12).");
        }
    }
}
