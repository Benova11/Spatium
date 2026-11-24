using System.IO;
using UnityEngine;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>The smoke run's side effects on the machine: screenshots, the report file, the display it ran on, the process exit code.</summary>
    public interface ISmokeOutput
    {
        /// <summary>Queues a capture of the frame being drawn as <c>&lt;name&gt;.png</c> in the output folder (written at the frame's end).</summary>
        void Screenshot(string name);

        void WriteReport(string json);

        /// <summary>The window, display refresh, v-sync and GPU, for the report.</summary>
        string DisplayJson();

        /// <summary>
        /// V-sync as the quality level set it (<paramref name="capped"/>), or off for a measured stretch: the frame cost is the frame's own, not
        /// the display's refresh interval.
        /// </summary>
        void SetFrameCap(bool capped);

        /// <summary>Quits now with <paramref name="exitCode"/> (a failed run; a passed one quits through the game's own quit).</summary>
        void Fail(int exitCode);
    }

    /// <inheritdoc cref="ISmokeOutput"/>
    public sealed class SmokeOutput : ISmokeOutput
    {
        readonly string _directory;
        int _qualityVSync = -1;

        public SmokeOutput(ISmokeOptions options)
        {
            _directory = options.OutputDirectory;
        }

        public void Screenshot(string name)
        {
            Directory.CreateDirectory(_directory);
            string path = Path.Combine(_directory, name + ".png");
            if (!Application.isBatchMode)
            {
                ScreenCapture.CaptureScreenshot(path);
                return;
            }

            // A batch-mode player presents nothing to capture: render the main camera into a texture through the pipeline instead (the 3D
            // world's materials — the pink/black check — without the UI overlay).
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            const int width = 2560;
            const int height = 1440;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target };
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request))
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.Destroy(texture);
            }

            RenderTexture.ReleaseTemporary(target);
        }

        public void WriteReport(string json)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(Path.Combine(_directory, "smoke.json"), json);
        }

        public string DisplayJson()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return "{\"width\":" + Screen.width + ",\"height\":" + Screen.height + ",\"fullscreen\":" + (Screen.fullScreen ? "true" : "false")
                   + ",\"refreshHz\":" + Screen.currentResolution.refreshRateRatio.value.ToString("F2", inv)
                   + ",\"vSyncCount\":" + QualitySettings.vSyncCount + ",\"qualityVSyncCount\":" + (_qualityVSync >= 0 ? _qualityVSync : QualitySettings.vSyncCount) + ",\"qualityLevel\":\"" + QualitySettings.names[QualitySettings.GetQualityLevel()] + "\""
                   + ",\"gpu\":\"" + SystemInfo.graphicsDeviceName + "\",\"graphicsApi\":\"" + SystemInfo.graphicsDeviceType + "\""
                   + ",\"cpu\":\"" + SystemInfo.processorType + "\",\"batchMode\":" + (Application.isBatchMode ? "true" : "false") + "}";
        }

        public void SetFrameCap(bool capped)
        {
            if (!capped)
            {
                if (_qualityVSync < 0)
                {
                    _qualityVSync = QualitySettings.vSyncCount;
                }

                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else if (_qualityVSync >= 0)
            {
                QualitySettings.vSyncCount = _qualityVSync;
                _qualityVSync = -1;
            }
        }

        public void Fail(int exitCode) => Application.Quit(exitCode);
    }
}
