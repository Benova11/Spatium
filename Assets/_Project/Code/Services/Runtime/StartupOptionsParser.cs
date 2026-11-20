using System;
using System.Collections.Generic;

namespace Spatium.Services.Runtime
{
    /// <summary>
    /// Reads <c>-spatium-start entry|assembly|sandbox</c> from command-line arguments. A pure function over the raw
    /// arguments, so it is testable without a player; the composition root feeds it once.
    /// </summary>
    public static class StartupOptionsParser
    {
        /// <summary>The command-line flag naming the start screen.</summary>
        public const string StartFlag = "-spatium-start";

        /// <summary>The start screen named after <see cref="StartFlag"/>; <see cref="StartScreen.Entry"/> when absent or unknown.</summary>
        public static StartScreen Parse(IReadOnlyList<string> commandLineArgs)
        {
            if (commandLineArgs == null)
            {
                return StartScreen.Entry;
            }

            for (int i = 0; i + 1 < commandLineArgs.Count; i++)
            {
                if (!string.Equals(commandLineArgs[i], StartFlag, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string value = commandLineArgs[i + 1];
                if (string.Equals(value, "assembly", StringComparison.OrdinalIgnoreCase))
                {
                    return StartScreen.Assembly;
                }

                if (string.Equals(value, "sandbox", StringComparison.OrdinalIgnoreCase))
                {
                    return StartScreen.Sandbox;
                }
            }

            return StartScreen.Entry;
        }
    }
}
