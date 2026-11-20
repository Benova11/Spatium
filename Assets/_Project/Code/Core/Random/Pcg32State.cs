namespace Spatium.Core.Random
{
    /// <summary>
    /// The complete state of one <see cref="Pcg32"/> stream: two 64-bit words, public fields, nothing
    /// else — so a save can carry it through any serializer and restore the stream mid-sequence
    /// (rules Sec.11.5). <see cref="Increment"/> is always odd.
    /// </summary>
    public struct Pcg32State
    {
        public ulong State;
        public ulong Increment;
    }
}
