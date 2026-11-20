using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>The part panel's figures (vehicle-assembly UX §10) for a catalogue card or a placed part.</summary>
    public interface IPartDetailsQuery
    {
        /// <summary>The catalogue card of <paramref name="partId"/> (read-only; full tanks, no thrust limit); false when unknown.</summary>
        bool TryDescribe(string partId, out PartDetails details);

        /// <summary>Placed part <paramref name="instanceId"/> of <paramref name="design"/> with its tweakables; false when not in it.</summary>
        bool TryDescribe(VehicleDesign design, int instanceId, out PartDetails details);
    }
}
