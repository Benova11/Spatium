using NUnit.Framework;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// Keeps the long mission runs (category <c>LongRun</c>) out of the Unity suite unless asked for: inside Unity they run
    /// only when <c>tools/sim/run-mission.sh</c> has left its request file (the gauntlet deletes it before its run). In the
    /// plain-.NET fast loop (<c>tools/sim/core-test.sh</c>) the category filter already decides, so the gate is open there.
    /// </summary>
    public static class LongRunGate
    {
        /// <summary>The request file, relative to the project root (Unity's working directory).</summary>
        public const string RequestPath = "Library/sim/run-request.json";

        /// <summary>Ignores the calling test inside Unity unless a mission run was requested.</summary>
        public static void RequireRequest()
        {
#if UNITY_EDITOR
            if (!System.IO.File.Exists(RequestPath))
            {
                Assert.Ignore("LongRun: run tools/sim/run-mission.sh to fly the missions in Unity.");
            }
#endif
        }
    }
}
