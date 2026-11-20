namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The one category question behind the payload-marker proposal (rules §7): is this part not ascent hardware — the brief §A
    /// list: a landing leg, a crewed command module (the capsule's stack), a heat shield?
    /// </summary>
    public interface IPayloadHardware
    {
        /// <summary>True when part definition <paramref name="partId"/> is payload hardware (false for an unknown id).</summary>
        bool IsPayload(string partId);
    }
}
