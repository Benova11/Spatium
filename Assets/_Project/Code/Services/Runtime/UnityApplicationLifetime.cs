namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IApplicationLifetime"/>
    public sealed class UnityApplicationLifetime : IApplicationLifetime
    {
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}
