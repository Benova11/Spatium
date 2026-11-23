using System;
using System.Collections.Generic;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>The player smoke run's choices, read once from the command line (rules §10): which flight, where its report goes.</summary>
    public interface ISmokeOptions
    {
        /// <summary>True when <c>-smoke &lt;name&gt;</c> is on the command line; a smoke build without it plays normally.</summary>
        bool Requested { get; }

        /// <summary>The smoke flight's name (<c>flight</c>).</summary>
        string Scenario { get; }

        /// <summary>The folder for <c>smoke.json</c> and the screenshots (<c>-smokeOut &lt;dir&gt;</c>; the working folder's <c>smoke</c> otherwise).</summary>
        string OutputDirectory { get; }
    }

    /// <inheritdoc cref="ISmokeOptions"/>
    public sealed class SmokeOptions : ISmokeOptions
    {
        public SmokeOptions(string scenario, string outputDirectory)
        {
            Scenario = scenario ?? string.Empty;
            OutputDirectory = outputDirectory ?? string.Empty;
        }

        public bool Requested => Scenario.Length > 0;

        public string Scenario { get; }

        public string OutputDirectory { get; }
    }

    /// <summary>Reads <c>-smoke &lt;name&gt;</c> and <c>-smokeOut &lt;dir&gt;</c>: a pure function over the raw arguments; the composition root feeds it once.</summary>
    public static class SmokeOptionsParser
    {
        public const string SmokeFlag = "-smoke";
        public const string OutputFlag = "-smokeOut";

        public static SmokeOptions Parse(IReadOnlyList<string> args)
        {
            string scenario = Value(args, SmokeFlag);
            string output = Value(args, OutputFlag);
            return new SmokeOptions(scenario, string.IsNullOrEmpty(output) ? System.IO.Path.GetFullPath("smoke") : output);
        }

        static string Value(IReadOnlyList<string> args, string flag)
        {
            if (args == null)
            {
                return string.Empty;
            }

            for (int i = 0; i + 1 < args.Count; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }

            return string.Empty;
        }
    }
}
