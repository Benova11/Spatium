using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The sandbox scene's composition root: everything that lives as long as a sandbox session —
    /// the simulation coordinator and its phases, the floating origin, scene views, camera, controllers. Parented
    /// to <see cref="RootLifetimeScope"/> through <c>VContainerSettings</c>.
    /// </summary>
    public sealed class SandboxLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // Session registrations arrive with the first gameplay step (see docs/PROJECT-STATUS.md).
        }
    }
}
