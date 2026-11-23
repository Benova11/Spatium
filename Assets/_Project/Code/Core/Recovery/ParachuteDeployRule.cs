namespace Spatium.Core.Recovery
{
    /// <summary>What a pilot's "deploy the next set" press does (UX return-and-entry §10.1 manual <c>O</c>, the §3 rule-4 pattern).</summary>
    public enum ParachuteDeployDecision
    {
        /// <summary>Nothing left to deploy.</summary>
        Nothing,

        /// <summary>Deploy now (inside the envelope, or the second press of a confirmation): Core decides the outcome.</summary>
        Deploy,

        /// <summary>Outside the envelope: the first press asks again (<c>O again - q 22 kPa: drogues will tear</c>).</summary>
        AskAgain,
    }

    /// <summary>
    /// The guard on a manual deploy: the next packed set (<see cref="ParachuteSets.NextPacked"/>'s order) deploys at once inside its
    /// envelope; outside, the first press arms a confirmation and a second press while it stands deploys. Pure.
    /// </summary>
    public static class ParachuteDeployRule
    {
        /// <summary>The index of the next packed set in <paramref name="sets"/>' order, −1 when none is left.</summary>
        public static int NextPacked(System.Collections.Generic.IReadOnlyList<ParachuteSetReadout> sets)
        {
            for (int i = 0; i < sets.Count; i++)
            {
                if (sets[i].State == Vehicles.ParachuteCanopyState.Packed)
                {
                    return i;
                }
            }

            return -1;
        }

        public static ParachuteDeployDecision Decide(bool anyPacked, bool insideEnvelope, bool confirmStanding) =>
            !anyPacked ? ParachuteDeployDecision.Nothing
            : insideEnvelope || confirmStanding ? ParachuteDeployDecision.Deploy
            : ParachuteDeployDecision.AskAgain;
    }
}
