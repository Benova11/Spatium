using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Proving;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// Makes orbital-asset records (pure functions: nothing is registered here — the caller reserves the ids and adds the records through
    /// <see cref="IOrbitalAssetRegistry"/>, or keeps them as a plan to draw).
    /// </summary>
    public interface IAssetRecorder
    {
        /// <summary>
        /// The record of whatever has <paramref name="state"/> (in <paramref name="body"/>'s inertial frame) at <paramref name="time"/>:
        /// a vehicle's orbit captured as it is left behind. The time becomes the record's epoch.
        /// </summary>
        OrbitalAssetRecord FromState(OrbitalAssetId id, string kind, BodyId body, StateVector state, double time);

        /// <summary>The record on <paramref name="orbit"/> about <paramref name="body"/>, placed as it says at <paramref name="epoch"/>.</summary>
        OrbitalAssetRecord FromOrbit(OrbitalAssetId id, string kind, BodyId body, EquatorialOrbit orbit, double epoch);

        /// <summary>
        /// The record of what a headless ascent left in orbit: the outcome's apoapsis, periapsis and inclination, placed by
        /// <paramref name="placement"/> (an outcome does not say where its plane's node is or where in the orbit the flight ended; the
        /// caller knows the launch). False, with no record, when the flight did not reach orbit.
        /// </summary>
        bool TryFromAscent(OrbitalAssetId id, string kind, BodyId body, AscentOutcome outcome, OrbitPlacement placement, double epoch, out OrbitalAssetRecord record);

        /// <summary>
        /// The record of what a headless ascent left in orbit, from the state vector it ended on (<see cref="AscentOutcome.End"/>): the true
        /// orbit, its node and where in it the flight ended included; the end time is the record's epoch. False, with no record, when the
        /// flight did not reach orbit or left no state.
        /// </summary>
        bool TryFromAscent(OrbitalAssetId id, string kind, AscentOutcome outcome, out OrbitalAssetRecord record);

        /// <summary>
        /// The record of what a headless ascent left in orbit had it lifted off at <paramref name="liftOffTime"/> (simulation time, s)
        /// instead of on its own world's clock: its end state carried with the body's rotation
        /// (<see cref="IBodyFrames.CarriedWithRotation"/>) to the flight time after that lift-off, which is the record's epoch. False,
        /// with no record, when the flight did not reach orbit or left no state.
        /// </summary>
        bool TryFromAscent(OrbitalAssetId id, string kind, AscentOutcome outcome, double liftOffTime, out OrbitalAssetRecord record);

        /// <summary>
        /// A constellation on the shell of <paramref name="seed"/>: <see cref="ConstellationLayout.Count"/> records appended to
        /// <paramref name="into"/>, plane by plane then satellite by satellite, with consecutive ids from <paramref name="firstId"/>.
        /// The seed is the first satellite of the first plane; the others differ only in node and mean anomaly.
        /// </summary>
        void Constellation(OrbitalAssetId firstId, string kind, BodyId body, EquatorialOrbit seed, ConstellationLayout layout, double epoch, List<OrbitalAssetRecord> into);
    }
}
