namespace Spatium.Services.Storage
{
    /// <summary>
    /// Engine-side per-flight data that rides in a save as a named section, registered by its owner (S6 T5): hints shown once per save,
    /// settings that belong to a flight. The save system treats it as opaque: it stores whatever <see cref="Capture"/> returns and hands
    /// it back to <see cref="Restore"/> on load. The value must be plain data the state codec writes — Spatium's own classes and structs,
    /// primitives, enums, strings, arrays, <c>List&lt;T&gt;</c>, <c>Dictionary&lt;K,V&gt;</c> (a save that cannot write it is refused as
    /// unwritable). Main thread; the value captured is not shared with the live owner (the codec writes it later, off the main thread).
    /// </summary>
    public interface IFlightSaveSection
    {
        /// <summary>The section's name in the file: stable, unique among sections (e.g. <c>hints</c>).</summary>
        string Key { get; }

        /// <summary>A private copy of the owner's per-flight data now.</summary>
        object Capture();

        /// <summary>Puts a loaded value back (the type <see cref="Capture"/> returned).</summary>
        void Restore(object value);

        /// <summary>A save without this section was loaded (older, or written before the owner existed): back to the owner's defaults.</summary>
        void ResetToDefault();
    }
}
