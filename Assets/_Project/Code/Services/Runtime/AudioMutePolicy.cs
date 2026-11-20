using System;
using System.Collections.Generic;

namespace Spatium.Services.Runtime
{
    /// <summary>
    /// When the game must make no sound: a headless (batch-mode) run, the <c>-spatium-mute</c> command-line flag, or
    /// <c>SPATIUM_MUTE=1</c> in the environment. A pure function over the raw facts, so it is testable without a player;
    /// <see cref="UnityRuntimeEnvironment"/> feeds it once.
    /// </summary>
    public static class AudioMutePolicy
    {
        /// <summary>The command-line flag that mutes the game.</summary>
        public const string CommandLineFlag = "-spatium-mute";

        /// <summary>The environment variable that mutes the game when set to <c>1</c> (or <c>true</c>).</summary>
        public const string EnvironmentVariable = "SPATIUM_MUTE";

        /// <summary>True when audio must start muted.</summary>
        /// <param name="isBatchMode">Whether the process runs headless.</param>
        /// <param name="commandLineArgs">The process's command-line arguments; may be null.</param>
        /// <param name="environmentValue">The value of <see cref="EnvironmentVariable"/>, or null when unset.</param>
        public static bool IsMuted(bool isBatchMode, IReadOnlyList<string> commandLineArgs, string environmentValue)
        {
            if (isBatchMode)
            {
                return true;
            }

            if (commandLineArgs != null)
            {
                for (int i = 0; i < commandLineArgs.Count; i++)
                {
                    if (string.Equals(commandLineArgs[i], CommandLineFlag, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            string value = environmentValue?.Trim();
            return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }
    }
}
