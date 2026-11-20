using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>Re-parenting a connected design onto a new root without moving anything (the one home of the reversed links).</summary>
    public interface IDesignRerooting
    {
        /// <summary>
        /// Reverses the attachments along the path from <paramref name="newRoot"/> (connected, not the root) up to the old
        /// root, writing the changed parts into <paramref name="parts"/> (by instance id; the new root left unattached) and the
        /// path, new root first, into <paramref name="path"/> (cleared first). Each reversed link takes the roll that keeps both
        /// parts where they were. <see cref="EditRefusal.InvalidValue"/> across an attachment with a radial offset (it cannot be
        /// reversed; nothing written); <see cref="EditRefusal.None"/> on success.
        /// </summary>
        EditRefusal Reroot(VehicleDesign design, int newRoot, IDictionary<int, DesignPart> parts, List<int> path);
    }
}
