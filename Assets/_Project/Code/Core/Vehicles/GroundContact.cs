using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's ground contact as the Contact phase last evaluated it (derived, not saved; buffers reused, allocation-free
    /// once warm): the loaded contact points of the last evaluated step, and the touchdown in progress — first-contact state,
    /// per-leg peaks, the settling and airborne clocks — with the last finished <see cref="TouchdownReport"/>. A held vehicle
    /// keeps the points it settled on (the support rule reads them). Written only by the Contact phase.
    /// </summary>
    public sealed class GroundContact
    {
        ContactPointLoad[] _points = new ContactPointLoad[16];
        LegPeak[] _legs = new LegPeak[4];

        /// <summary>The step the points belong to; −1 before any.</summary>
        public long StepIndex { get; private set; } = -1;

        /// <summary>Loaded contact points in the last evaluated step.</summary>
        public int Count { get; private set; }

        public ContactPointLoad this[int index] => index < Count ? _points[index] : throw new ArgumentOutOfRangeException(nameof(index));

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

        /// <summary>The last finished touchdown (null before the first).</summary>
        public TouchdownReport LastReport { get; set; }

        /// <summary>Legs tracked in the touchdown in progress.</summary>
        public int LegCount { get; private set; }

        /// <summary>Starts a step's points.</summary>
        public void Begin(long stepIndex)
        {
            StepIndex = stepIndex;
            Count = 0;
        }

        public void Add(in ContactPointLoad point)
        {
            if (Count == _points.Length)
            {
                Array.Resize(ref _points, Count * 2);
            }

            _points[Count++] = point;
        }

        /// <summary>Does the part carry ground load in the last evaluated step?</summary>
        public bool Carries(int partInstanceId)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_points[i].PartInstanceId == partInstanceId && _points[i].NormalLoad > 0)
                {
                    return true;
                }
            }

            return false;
        }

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

            _legs[LegCount++] = new LegPeak { PartInstanceId = partInstanceId };
        }

        /// <summary>Raises a leg's peaks with one step's values.</summary>
        public void TrackLeg(int partInstanceId, double compression, double load, bool bottomed, bool overloaded)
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
                return;
            }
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
            public double Compression, Load;
            public bool Bottomed, Overloaded;
        }
    }
}
