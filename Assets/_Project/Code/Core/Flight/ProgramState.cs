namespace Spatium.Core.Flight
{
    /// <summary>The flight computer's state for the PROGRAM block (UX §12 <c>fc.active.state</c>).</summary>
    public enum ProgramState
    {
        /// <summary>No program engaged.</summary>
        Off = 0,

        /// <summary>Engaged, waiting for its start (EXEC before ignition, DESCENT before PDI).</summary>
        Armed = 1,

        /// <summary>Engaged and flying.</summary>
        Active = 2,

        /// <summary>Engaged, holding for the pilot (EXEC in STAGE).</summary>
        Hold = 3,

        /// <summary>Finished on its own (the outcome says how).</summary>
        Done = 4,

        /// <summary>Refused to engage (the refusal says why).</summary>
        Refused = 5,
    }
}
