using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// Loads a body's height data into Core (<c>IHeightFieldRegistry</c>) once per session, when it is first needed (brief §E as
    /// built: a body's terrain loads when the session first needs it, not at start). Until a body's field is registered, its
    /// surface and contact queries answer with the analytic sphere; a body whose data fails to load keeps the sphere for the
    /// session (logged). Bodies without height data are never loaded.
    /// </summary>
    public interface ITerrainLoader
    {
        /// <summary>Starts loading <paramref name="body"/>'s terrain in the background if it has height data and was not asked for yet.</summary>
        void Request(BodyId body);

        /// <summary>
        /// Loads <paramref name="body"/>'s terrain (or awaits the load already started) and completes once it is registered, or has
        /// failed and been logged. Never throws for missing or bad data; cancelling <paramref name="cancellationToken"/> ends the
        /// wait (the load itself runs on until the session's end).
        /// </summary>
        UniTask LoadAsync(BodyId body, CancellationToken cancellationToken);
    }
}
