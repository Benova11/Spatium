using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// Where the orbital assets are (ADR-0025: what you launch stays, as light records). Analytic: any time costs the same, forwards or
    /// backwards, with no state of its own — the same record and time give the same bits, whatever else is asked beside it. Every state
    /// is in the record's body's inertial frame (body-centred, shared J2000 ecliptic axes), SI.
    /// <para>
    /// Callers never know what motion is modelled (two-body, or with a secular drift of the node and the apsides): that is the
    /// implementation's <see cref="ISecularDrift"/>, chosen in the composition root.
    /// </para>
    /// </summary>
    public interface IAssetEphemeris
    {
        /// <summary>The state of the registered asset <paramref name="id"/> at <paramref name="time"/>; throws <see cref="KeyNotFoundException"/> for an unknown id.</summary>
        StateVector StateAt(OrbitalAssetId id, double time);

        /// <summary>The state of <paramref name="record"/> (registered or not: a planned satellite) at <paramref name="time"/>.</summary>
        StateVector StateOf(OrbitalAssetRecord record, double time);

        /// <summary>
        /// The states of <paramref name="records"/> at one <paramref name="time"/>, written to <paramref name="states"/>[0 … Count−1] in the
        /// records' order (the buffer is the caller's and at least that long). No allocation. Each entry equals
        /// <see cref="StateOf"/> of its record bit for bit, so the result does not depend on the order or the company it is asked in.
        /// </summary>
        void StatesAt(IReadOnlyList<OrbitalAssetRecord> records, double time, StateVector[] states);

        /// <summary>
        /// The point of the body under the registered asset <paramref name="id"/> at <paramref name="time"/> (latitude, east longitude,
        /// altitude over the reference radius), with the body's rotation as <see cref="IBodyFrames"/> defines it — a ground track is this
        /// over a span of times. Throws <see cref="KeyNotFoundException"/> for an unknown id.
        /// </summary>
        GeodeticCoordinate SubPointAt(OrbitalAssetId id, double time);

        /// <summary>The point of the body under <paramref name="record"/> at <paramref name="time"/>.</summary>
        GeodeticCoordinate SubPointOf(OrbitalAssetRecord record, double time);

        /// <summary>
        /// The sub-points of <paramref name="records"/> at one <paramref name="time"/>, written to
        /// <paramref name="points"/>[0 … Count−1] in the records' order (caller's buffer). No allocation.
        /// </summary>
        void SubPointsAt(IReadOnlyList<OrbitalAssetRecord> records, double time, GeodeticCoordinate[] points);
    }
}
