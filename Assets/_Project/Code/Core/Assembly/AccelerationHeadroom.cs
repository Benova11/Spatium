using Spatium.Core.Structure;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A connection the ascent program's acceleration limit keeps within its design limit: at a stage's burnout, full thrust
    /// would take it over (design-limit utilisation ≥ 1) while the limited case does not. <see cref="AccelerationAtDesignLimit"/>
    /// is where the design limit is reached, interpolated between the two evaluated cases (the loads are affine in the
    /// acceleration: inertia ∝ a, tank pressure fixed). <see cref="None"/> when no limit holds it.
    /// </summary>
    public readonly struct AccelerationHeadroom
    {
        public AccelerationHeadroom(int stageIndex, double accelerationAtDesignLimit, double limit, double fullThrustAcceleration, LoadComponent governing)
        {
            StageIndex = stageIndex;
            AccelerationAtDesignLimit = accelerationAtDesignLimit;
            Limit = limit;
            FullThrustAcceleration = fullThrustAcceleration;
            Governing = governing;
        }

        /// <summary>No acceleration limit holds the connection.</summary>
        public static AccelerationHeadroom None => new AccelerationHeadroom(-1, 0, 0, 0, LoadComponent.None);

        public bool IsSet => StageIndex >= 0;
        /// <summary>The stage whose burnout it is.</summary>
        public int StageIndex { get; }
        /// <summary>The sensed acceleration at which the connection reaches its design limit, m/s².</summary>
        public double AccelerationAtDesignLimit { get; }
        /// <summary>The ascent program's limit, m/s².</summary>
        public double Limit { get; }
        /// <summary>The stage's full-thrust acceleration at burnout, m/s².</summary>
        public double FullThrustAcceleration { get; }
        /// <summary>The governing component at full thrust.</summary>
        public LoadComponent Governing { get; }
    }
}
