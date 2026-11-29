using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// The boundary ADR-0025 sets, checked from the files so it runs in the plain .NET loop too: Spatium.Company references no
    /// assembly and no engine, and no source file in it names Core, Unity or a framework. (Its test project also compiles it
    /// without Core, so a stray reference fails the build.) The compiled-reference check is in <c>Guards/ArchitectureGuardTests</c>.
    /// </summary>
    public sealed class CompanyAssemblyTests
    {
        static string CompanyFolder()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    var candidate = Path.Combine(dir.FullName, "Assets", "_Project", "Code", "Company");
                    if (Directory.Exists(candidate))
                        return candidate;
                    dir = dir.Parent;
                }
            }
            Assert.Fail("Assets/_Project/Code/Company not found above the working or test directory.");
            return null;
        }

        [Test]
        public void The_asmdef_references_nothing_and_no_engine()
        {
            var json = File.ReadAllText(Path.Combine(CompanyFolder(), "Spatium.Company.asmdef"));
            Assert.That(Regex.IsMatch(json, "\"references\"\\s*:\\s*\\[\\s*\\]"), "Spatium.Company references no assembly.");
            Assert.That(Regex.IsMatch(json, "\"noEngineReferences\"\\s*:\\s*true"), "Spatium.Company never sees the engine.");
            Assert.That(Regex.IsMatch(json, "\"precompiledReferences\"\\s*:\\s*\\[\\s*\\]"), "Spatium.Company uses no precompiled DLL.");
        }

        [Test]
        public void No_source_file_uses_Core_Unity_or_a_framework()
        {
            var forbidden = new Regex(@"^\s*using\s+(Spatium\.(Core|Services|Gameplay|UI|Meta|Platform|App)|UnityEngine|UnityEditor|VContainer|MessagePipe|Cysharp|Newtonsoft)\b",
                RegexOptions.Multiline);
            var offenders = Directory.GetFiles(CompanyFolder(), "*.cs", SearchOption.AllDirectories)
                .Where(f => forbidden.IsMatch(File.ReadAllText(f)) || Regex.IsMatch(File.ReadAllText(f), @"new\s+(System\.)?Random\s*\(|DateTime\.(Now|UtcNow|Today)|Environment\.TickCount|Stopwatch"))
                .Select(Path.GetFileName)
                .ToArray();
            Assert.That(offenders, Is.Empty, "Spatium.Company is pure: no Core, engine, framework, unseeded randomness or wall clock. Found: " + string.Join(", ", offenders));
        }
    }
}
