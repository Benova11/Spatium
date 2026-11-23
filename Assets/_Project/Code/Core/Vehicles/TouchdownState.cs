using System;
using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's touchdown in progress (saved: a load mid-touchdown resumes it): first-contact state, per-leg peaks, the
    /// settling and airborne clocks, the lift-off latch, and the last finished <see cref="TouchdownReport"/>. Written only by the
    /// Contact phase; the per-step points are derived (<see cref="GroundContact"/>).
    /// </summary>
    public sealed class TouchdownState
    {
        LegPeak[] _legs = new LegPeak[4];

        /// <summary>A touchdown is in progress (first contact made, not yet settled, destroyed or abandoned).</summary>
        public bool Touching { get; set; }

        /// <summary>Released from a hold while still on the ground: contact does not start a new touchdown until it is airborne.</summary>
        public bool LiftingOff { get; set; }

        /// <summary>How long the settling condition has held without a break, s.</summary>
        public double SettledTime { get; set; }

        /// <summary>How long the vehicle has been without any loaded contact, s.</summary>
        public double AirborneTime { get; set; }

        // First contact of the touchdown in progress.
        public double FirstContactTime { get; set; }
        public double SinkRate { get; set; }
        public double HorizontalSpeed { get; set; }
        public double Tilt { get; set; }
        public double Slope { get; set; }

        /// <summary>The largest normal load on any point in the touchdown in progress, N.</summary>
        public double PeakLoad { get; set; }

        /// <summary>The surface under the vehicle at first contact.</summary>
        public Terrain.SurfaceKind Surface { get; set; }

        /// <summary>Where the vehicle was at first contact (body-fixed).</summary>
        public Bodies.GeodeticCoordinate Location { get; set; }

        /// <summary>The last finished touchdown (null before the first).</summary>
        public TouchdownReport LastReport { get; set; }

        /// <summary>Legs tracked in the touchdown in progress.</summary>
        public int LegCount { get; private set; }

        /// <summary>Starts a touchdown: clears the peaks.</summary>
        public void StartTouchdown(double time, double sinkRate, double horizontalSpeed, double tilt, double slope)
        {
            Touching = true;
            FirstContactTime = time;
            SinkRate = sinkRate;
            HorizontalSpeed = horizontalSpeed;
            Tilt = tilt;
            Slope = slope;
            PeakLoad = 0;
            SettledTime = 0;
            LegCount = 0;
        }

        /// <summary>Registers a leg for the touchdown (in part order; call once per leg at its start).</summary>
        public void AddLeg(int partInstanceId)
        {
            if (LegCount == _legs.Length)
            {
                Array.Resize(ref _legs, LegCount * 2);
            }

            _legs[LegCount++] = new LegPeak { PartInstanceId = partInstanceId, FirstLoaded = double.NaN };
        }

        /// <summary>Raises a leg's peaks with one step's values (<paramref name="time"/>: the step's, for when it first took load).</summary>
        public void TrackLeg(int partInstanceId, double compression, double load, bool bottomed, bool overloaded, double time)
        {
            for (int i = 0; i < LegCount; i++)
            {
                if (_legs[i].PartInstanceId != partInstanceId)
                {
                    continue;
                }

                ref LegPeak leg = ref _legs[i];
                leg.Compression = System.Math.Max(leg.Compression, compression);
                leg.Load = System.Math.Max(leg.Load, load);
                leg.Bottomed |= bottomed;
                leg.Overloaded |= overloaded;
                leg.FirstLoaded = load > 0 && double.IsNaN(leg.FirstLoaded) ? time : leg.FirstLoaded;
                return;
            }
        }

        /// <summary>How many tracked legs first took load within <paramref name="window"/> s of first contact.</summary>
        public int LegsLoadedWithin(double window)
        {
            int count = 0;
            for (int i = 0; i < LegCount; i++)
            {
                count += _legs[i].FirstLoaded <= FirstContactTime + window ? 1 : 0;
            }

            return count;
        }

        /// <summary>The tracked legs' peaks, as a new list (once per touchdown, for its report).</summary>
        public IReadOnlyList<LegTouchdown> LegPeaks()
        {
            var legs = new LegTouchdown[LegCount];
            for (int i = 0; i < LegCount; i++)
            {
                legs[i] = new LegTouchdown(_legs[i].PartInstanceId, _legs[i].Compression, _legs[i].Load, _legs[i].Bottomed, _legs[i].Overloaded);
            }

            return legs;
        }

        struct LegPeak
        {
            public int PartInstanceId;
            public double Compression, Load, FirstLoaded;
            public bool Bottomed, Overloaded;
        }
    }
}
