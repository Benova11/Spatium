namespace Spatium.Core.Flight
{
    /// <summary>The aerodynamic estimates ENTRY's guidance flies on (brief §D "State"): L/D and the ballistic coefficient, kept on <see cref="EntryMemory"/>.</summary>
    public interface IEntryEstimator
    {
        /// <summary>One step of the estimates from the sensed acceleration in <paramref name="navigation"/> over <paramref name="dt"/> s.</summary>
        void Update(ref EntryMemory memory, in EntryNavigationState navigation, double dt);
    }

    /// <summary>
    /// The reference <see cref="IEntryEstimator"/> (brief §D "State": (L/D)ₑ and the density ratio, filtered τ 5 s): from the sensed
    /// acceleration split along and across the flow, L/D = lift/drag and β = q/drag (the model's density folded in), first-order filtered
    /// (<see cref="EntryGuidanceSettings.EstimateTimeConstant"/>); the first reading above the capture level seeds them. Nothing below it.
    /// </summary>
    public sealed class EntryEstimator : IEntryEstimator
    {
        readonly EntryGuidanceSettings _settings;

        public EntryEstimator(EntryGuidanceSettings settings)
        {
            _settings = settings;
        }

        public void Update(ref EntryMemory memory, in EntryNavigationState navigation, double dt)
        {
            if (!(navigation.Drag > _settings.CaptureAcceleration) || !(navigation.DynamicPressure > 0))
            {
                return;
            }

            double liftToDrag = navigation.Lift / navigation.Drag, ballistic = navigation.DynamicPressure / navigation.Drag;
            if (!(memory.BallisticCoefficient > 0))
            {
                memory.LiftToDrag = liftToDrag;
                memory.BallisticCoefficient = ballistic;
                return;
            }

            double k = 1.0 - System.Math.Exp(-dt / _settings.EstimateTimeConstant);
            memory.LiftToDrag += (liftToDrag - memory.LiftToDrag) * k;
            memory.BallisticCoefficient += (ballistic - memory.BallisticCoefficient) * k;
        }
    }
}
