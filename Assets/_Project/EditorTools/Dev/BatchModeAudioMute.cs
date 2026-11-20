using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Headless editor runs (tests, captures, builds) must be silent: the GM's machine is in use while they run.
    /// Mutes the editor's audio master whenever the editor starts in batch mode.
    /// </summary>
    [InitializeOnLoad]
    static class BatchModeAudioMute
    {
        static BatchModeAudioMute()
        {
            if (Application.isBatchMode)
            {
                EditorUtility.audioMasterMute = true;
            }
        }
    }
}
