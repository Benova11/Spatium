using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.VehicleSystems;

namespace Spatium.Gameplay.Hud
{
    /// <summary>Where the flight is, as the SYSTEMS block, alerts and cockpit treat it (UX living-vehicle §2.5).</summary>
    public enum SystemsRegime
    {
        None = 0,
        /// <summary>On the pad: ground power, the umbilical, no alerts.</summary>
        Pad = 1,
        /// <summary>Ascent, coasts, orbits, burns.</summary>
        Flight = 2,
        /// <summary>Landed on an airless body.</summary>
        Landed = 3,
        /// <summary>EI − prep to splashdown (and down after it): collapsed line; a graded row pins.</summary>
        Entry = 4,
        /// <summary>The vehicle or the crew lost: nothing new posts.</summary>
        Lost = 5,
    }

    /// <summary>
    /// The living vehicle's read model for the active vehicle (UX living-vehicle §2, §9, §15): Core's power, life-support, comms, attitude-propellant
    /// and appendage read-outs and the next resource warp stop, read a few times a second (their walks look ahead; the frame reads the cache), with
    /// the RCS hosts named by their stage labels, the bodies named, and the rows graded by <see cref="SystemsLevelRules"/>. No text.
    /// </summary>
    public interface ISystemsReadModel
    {
        bool HasVehicle { get; }

        /// <summary>Changes each time the read-outs are read again (the UI formats on change).</summary>
        int Revision { get; }

        /// <summary>Simulation time of the last read, s (a time-to read then is that much shorter now).</summary>
        double ReadTime { get; }

        SystemsRegime Regime { get; }

        bool HasPower { get; }
        PowerReadout Power { get; }

        /// <summary>The bus is dead (a power model, not on ground power, the bus down): the one reading of it.</summary>
        bool BusDead { get; }

        bool HasLife { get; }
        LifeSupportReadout Life { get; }

        bool HasComms { get; }
        CommsReadout Comms { get; }

        bool HasRcs { get; }
        AttitudePropellantReadout Rcs { get; }

        bool HasAppendages { get; }
        AppendageReadout Appendages { get; }

        /// <summary>The RCS host supplying torque now (index into <see cref="AttitudePropellantReadout.Hosts"/>), −1 for none.</summary>
        int ActiveHost { get; }

        /// <summary>The sealed reserve host (the capsule's, until separation), −1 for none.</summary>
        int SealedHost { get; }

        /// <summary>A host's stage label (<c>S11 RETURN</c>), Core's one home of the form.</summary>
        string HostLabel(int host);

        /// <summary>The stage label of the part instance <paramref name="part"/> of the active vehicle (an event's host), empty for none.</summary>
        string PartLabel(int part);

        /// <summary>The next resource warp stop (the <c>stop:</c> clause, the reason under the ladder, <c>;</c>).</summary>
        bool HasStop { get; }
        SystemStop Stop { get; }

        /// <summary>The name of the body casting the shadow now or next; empty for none.</summary>
        string ShadowBodyName { get; }

        /// <summary>The name of the body hiding the stations (LOS), empty for none.</summary>
        string OcculterName { get; }

        /// <summary>What the deployed wings would give square to the Sun at today's flux, W (the "of 4.16 kW" figure).</summary>
        double WingsSquare { get; }

        /// <summary>The Sun's elevation over the local horizon while landed, rad; NaN otherwise.</summary>
        double SunElevation { get; }

        /// <summary>
        /// The battery's time to the bus dropping, s from <see cref="ReadTime"/> (NaN: not within the walk's horizon): the systems walk in flight;
        /// from the entry's lead on and once down, Core's capsule-alone forecast (flight load to splashdown, recovered load after) — the estimator
        /// the mission summary reads (UX gate S6 blocker 3). The PWR row, its grade and the battery alert all read this.
        /// </summary>
        double PowerEmptyIn { get; }

        /// <summary>
        /// The time after which a consequence is not graded (Core's <see cref="EntryConsequenceHorizon"/>): splashdown plus the recovery wait from the
        /// entry's lead on, else +∞, s.
        /// </summary>
        double ConsequenceHorizon { get; }

        /// <summary>Stowed wings expected by plan (Core's <see cref="WingsStowedRule"/>): the phase, its peak and the wings' limit, its end.</summary>
        StowedExpectation Stowed { get; }

        SystemsLevels Levels { get; }
    }
}
