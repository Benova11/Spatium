using System;
using UnityEngine.SceneManagement;

namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IRuntimeEnvironment"/>
    /// <remarks>
    /// Two signals: a command-line test run (<c>-runTests</c>, read in the constructor), and the test
    /// framework's bootstrap scene (<c>InitTestScene…</c>), which is how a play-mode run started from
    /// the editor's Test Runner window shows itself. The root scope is built before the first scene
    /// loads, so the scene is read on first query (at boot) and cached.
    /// </remarks>
    public sealed class UnityRuntimeEnvironment : IRuntimeEnvironment
    {
        const string TestRunnerBootstrapScenePrefix = "InitTestScene";

        readonly bool _commandLineTestRun;
        bool? _isAutomatedTestSession;

        public UnityRuntimeEnvironment()
        {
            string[] args = Environment.GetCommandLineArgs();
            _commandLineTestRun = Array.IndexOf(args, "-runTests") >= 0;
            AudioMuted = AudioMutePolicy.IsMuted(
                UnityEngine.Application.isBatchMode, args, Environment.GetEnvironmentVariable(AudioMutePolicy.EnvironmentVariable));
        }

        public bool AudioMuted { get; }

        public bool IsAutomatedTestSession => _isAutomatedTestSession ??=
            _commandLineTestRun
            || SceneManager.GetActiveScene().name.StartsWith(TestRunnerBootstrapScenePrefix, StringComparison.Ordinal);
    }
}
