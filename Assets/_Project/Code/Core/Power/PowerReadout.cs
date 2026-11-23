using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Power
{
    /// <summary>
    /// The power read-out (UX living-vehicle §2.3, §15 <c>power.*</c>): state of charge, the bus, ground power, generation / load / net (W), when
    /// the bus will fail and when the bank will be full (s from now, NaN for not within the read-out horizon / not on this sunlit arc), the
    /// lowest state of charge over the coming revolution, sunlight (body, next shadow, next sunrise), the wings, the last failure's cause, and
    /// the floor and restart levels.
    /// </summary>
    public readonly struct PowerReadout
    {
        public PowerReadout(double stateOfCharge, double energy, double capacity, bool busUp, bool ground, double generation, double load, double emptyIn, double fullIn,
            double minimumThisOrbit, bool inShadow, BodyId shadowBody, double shadowIn, double sunriseIn, IReadOnlyList<WingReadout> wings, PowerShortfall deadCause,
            double floor, double restart, bool wingsEdgeOn, PowerShortfall shortfall = PowerShortfall.None)
        {
            Shortfall = shortfall;
            WingsEdgeOn = wingsEdgeOn;
            StateOfCharge = stateOfCharge;
            Energy = energy;
            Capacity = capacity;
            BusUp = busUp;
            Ground = ground;
            Generation = generation;
            Load = load;
            EmptyIn = emptyIn;
            FullIn = fullIn;
            MinimumThisOrbit = minimumThisOrbit;
            InShadow = inShadow;
            ShadowBody = shadowBody;
            ShadowIn = shadowIn;
            SunriseIn = sunriseIn;
            Wings = wings;
            DeadCause = deadCause;
            Floor = floor;
            Restart = restart;
        }

        public double StateOfCharge { get; }
        public double Energy { get; }
        public double Capacity { get; }
        public bool BusUp { get; }

        /// <summary>On ground power (the pad).</summary>
        public bool Ground { get; }

        public double Generation { get; }
        public double Load { get; }
        public double Net => Generation - Load;

        /// <summary>Seconds until the bus fails (the floor), from the sun/shadow segment walk; NaN when not within the read-out horizon.</summary>
        public double EmptyIn { get; }

        /// <summary>Seconds until the bank is full on this sunlit arc; NaN when it will not be (or is).</summary>
        public double FullIn { get; }

        /// <summary>The lowest state of charge over the coming revolution (shadow included), 0..1.</summary>
        public double MinimumThisOrbit { get; }

        public bool InShadow { get; }
        public BodyId ShadowBody { get; }

        /// <summary>Seconds to the next shadow entry / sunrise (NaN: none within the horizon).</summary>
        public double ShadowIn { get; }

        public double SunriseIn { get; }

        public IReadOnlyList<WingReadout> Wings { get; }

        /// <summary>Why the bus last failed (<see cref="PowerShortfall.None"/>: never).</summary>
        public PowerShortfall DeadCause { get; }

        public double Floor { get; }
        public double Restart { get; }

        /// <summary>
        /// Sunlit with the wings out but the load above their output because the Sun is along their booms (sin ψ under the edge-on level): the
        /// fact to warn on (UX §5.2 "Sun 8 deg off the wings; turn across it"; the SUN hold fixes it).
        /// </summary>
        public bool WingsEdgeOn { get; }

        /// <summary>Why the bus would die on today's balance (the cause the caution names before it does, UX §5.2); the dead cause's rule.</summary>
        public PowerShortfall Shortfall { get; }
    }

    /// <summary>One solar wing: where it is going, seconds left of its motion, |sin ψ| to the Sun, and its output (W).</summary>
    public readonly struct WingReadout
    {
        public WingReadout(int partInstanceId, DeployTarget target, double extension, double motionLeft, double sinPsi, double output)
        {
            PartInstanceId = partInstanceId;
            Target = target;
            Extension = extension;
            MotionLeft = motionLeft;
            SinPsi = sinPsi;
            Output = output;
        }

        public int PartInstanceId { get; }
        public DeployTarget Target { get; }
        public double Extension { get; }
        public double MotionLeft { get; }
        public double SinPsi { get; }
        public double Output { get; }
    }
}
