using System;

namespace Spatium.Core.Flight
{
    /// <summary>Which way the plane rule launches (M5 brief §A): with the body's rotation (prograde, east) or against it (retrograde).</summary>
    public enum AscentPlaneSense
    {
        /// <summary>The orbit's angular momentum along the body's spin: eastward, the near-side TEI (the producer's default).</summary>
        Prograde = 0,

        /// <summary>Against the spin: westward, Apollo's (the arrival orbit's sense).</summary>
        Retrograde = 1,
    }

    /// <summary>
    /// The tunables of ASCENT from an airless surface (M5 brief §A; one home per number; the engine side maps them from the flight-control
    /// asset). Immutable.
    /// </summary>
    public sealed class SurfaceAscentSettings
    {
        public SurfaceAscentSettings(double releaseThrustToWeight, double riseTime, double pitchAlignment, double insertionAltitude, double apoapsisAltitude,
            double freezeTime, double convergenceTolerance, int convergedCycles, AscentPlaneSense sense, double teiDelay, GuidanceTuning tuning)
        {
            if (!(releaseThrustToWeight > 1)) throw new ArgumentOutOfRangeException(nameof(releaseThrustToWeight));
            if (!(riseTime >= 0)) throw new ArgumentOutOfRangeException(nameof(riseTime));
            if (!(pitchAlignment > 0)) throw new ArgumentOutOfRangeException(nameof(pitchAlignment));
            if (!(insertionAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(insertionAltitude));
            if (!(apoapsisAltitude >= insertionAltitude)) throw new ArgumentOutOfRangeException(nameof(apoapsisAltitude));
            if (!(freezeTime >= 0)) throw new ArgumentOutOfRangeException(nameof(freezeTime));
            if (!(convergenceTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(convergenceTolerance));
            if (convergedCycles < 1) throw new ArgumentOutOfRangeException(nameof(convergedCycles));
            if (!(teiDelay >= 0)) throw new ArgumentOutOfRangeException(nameof(teiDelay));
            ReleaseThrustToWeight = releaseThrustToWeight;
            RiseTime = riseTime;
            PitchAlignment = pitchAlignment;
            InsertionAltitude = insertionAltitude;
            ApoapsisAltitude = apoapsisAltitude;
            FreezeTime = freezeTime;
            ConvergenceTolerance = convergenceTolerance;
            ConvergedCycles = convergedCycles;
            Sense = sense;
            TeiDelay = teiDelay;
            Tuning = tuning ?? GuidanceTuning.Default;
        }

        /// <summary>
        /// Brief §A: release at T/W 1.2 (the pad's rule, finding 2); 10 s vertical rise (+305 m at T/W 4.7 lunar g); GUIDED once the nose is
        /// within 2° of the guidance's direction; insertion 15 × 100 km above the datum; the terminal freeze 4 s; the corrector as the
        /// ascent's (1 %, 3 cycles); prograde (the producer's decision); the plane aimed at the asymptote 3 h after lift-off (the coast to
        /// apoapsis, the circularisation and up to a revolution to TEI; the drift is 13°/d × sin i_rel, brief §A).
        /// </summary>
        public static SurfaceAscentSettings Default => new SurfaceAscentSettings(1.2, 10.0, 2.0 * Math.MathD.DegreesToRadians, 15e3, 100e3, 4.0, 0.01, 3,
            AscentPlaneSense.Prograde, 3 * 3600.0, GuidanceTuning.Default);

        /// <summary>The departing stage is released once its thrust reaches this × its local weight.</summary>
        public double ReleaseThrustToWeight { get; }

        /// <summary>The vertical rise after release, s.</summary>
        public double RiseTime { get; }

        /// <summary>PITCH hands to GUIDED once the nose is within this of the guidance's direction, rad.</summary>
        public double PitchAlignment { get; }

        /// <summary>Insertion (cut-off) at this altitude above the datum, flight-path angle 0, m: the periapsis …</summary>
        public double InsertionAltitude { get; }

        /// <summary>… of an orbit with its apoapsis this high above the datum, m (circularised there by a proposed node).</summary>
        public double ApoapsisAltitude { get; }

        /// <summary>The guidance holds its steering for the last this many seconds, s.</summary>
        public double FreezeTime { get; }

        /// <summary>A guidance cycle converges when |Δt_go|/t_go is under this …</summary>
        public double ConvergenceTolerance { get; }

        /// <summary>… for this many cycles in a row.</summary>
        public int ConvergedCycles { get; }

        /// <summary>The plane rule's sense.</summary>
        public AscentPlaneSense Sense { get; }

        /// <summary>The TEI the plane is aimed for is assumed this long after lift-off, s.</summary>
        public double TeiDelay { get; }

        /// <summary>The corrector's remaining tunables.</summary>
        public GuidanceTuning Tuning { get; }
    }
}
