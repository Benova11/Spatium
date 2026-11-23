using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The departing stage of a lift-off from a surface as a program reads it (M5 brief §A): which activation releases the stage below,
    /// which lights the departing engines, whether they are lit, their thrust now and at full, and the stage's figures for the guidance.
    /// SI; an immutable value.
    /// </summary>
    public readonly struct LiftOffStage
    {
        public LiftOffStage(int releaseActivation, int ignitionActivation, bool lit, double thrust, StageSummary summary)
        {
            ReleaseActivation = releaseActivation;
            IgnitionActivation = ignitionActivation;
            Lit = lit;
            Thrust = thrust;
            Summary = summary;
        }

        /// <summary>The activation that drops the stage below (−1: none).</summary>
        public int ReleaseActivation { get; }

        /// <summary>The activation that lights the departing engines (−1: none found).</summary>
        public int IgnitionActivation { get; }

        /// <summary>True when every departing engine is lit.</summary>
        public bool Lit { get; }

        /// <summary>The departing engines' thrust in the last step, N.</summary>
        public double Thrust { get; }

        /// <summary>The departing stage's figures (thrust at full, exhaust velocity, mass at ignition — what the release leaves).</summary>
        public StageSummary Summary { get; }

        public bool Exists => IgnitionActivation >= 0;
    }

    /// <summary>Reads a vehicle's departing stage for a lift-off (<see cref="LiftOffStage"/>).</summary>
    public interface ILiftOffStage
    {
        /// <summary>The lift-off as the vehicle stands: the next activation a release followed by an ignition, or an ignition alone.</summary>
        LiftOffStage Plan(IVehicleReader vehicle);

        /// <summary>The departing engines of <paramref name="ignitionActivation"/> now (lit, thrust) with their stage's figures.</summary>
        LiftOffStage Read(IVehicleReader vehicle, int releaseActivation, int ignitionActivation);
    }

    /// <summary>The reference <see cref="ILiftOffStage"/>, over the stage stack. One thread (a scratch buffer).</summary>
    public sealed class LiftOffStageReader : ILiftOffStage
    {
        readonly IStageStack _stages;
        readonly StageSummary[] _summaries = new StageSummary[16];

        public LiftOffStageReader(IStageStack stages)
        {
            _stages = stages;
        }

        public LiftOffStage Plan(IVehicleReader vehicle)
        {
            StageActivation next = _stages.Next(vehicle.Id);
            if (next.Index < 0)
            {
                return new LiftOffStage(-1, -1, false, 0, default);
            }

            if (next.Ignites)
            {
                return Read(vehicle, -1, next.Index);
            }

            return next.Separates && TryGetSummary(vehicle, next.Index + 1, out _) ? Read(vehicle, next.Index, next.Index + 1) : new LiftOffStage(-1, -1, false, 0, default);
        }

        public LiftOffStage Read(IVehicleReader vehicle, int releaseActivation, int ignitionActivation)
        {
            if (!TryGetSummary(vehicle, ignitionActivation, out StageSummary summary))
            {
                return new LiftOffStage(releaseActivation, -1, false, 0, default);
            }

            bool lit = true, any = false;
            double thrust = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                IPartReader part = vehicle.Parts[i];
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    if (part.Modules[m] is IEngineModuleReader engine && _stages.ActivationOf(vehicle.Id, part.InstanceId) == ignitionActivation)
                    {
                        any = true;
                        lit &= engine.Ignited;
                        thrust += engine.CurrentThrust;
                    }
                }
            }

            return new LiftOffStage(releaseActivation, ignitionActivation, any && lit, thrust, summary);
        }

        bool TryGetSummary(IVehicleReader vehicle, int activation, out StageSummary summary)
        {
            int count = _stages.Compute(vehicle.Id, _summaries);
            for (int i = 0; i < count; i++)
            {
                if (_summaries[i].Activation == activation && _summaries[i].Thrust > 0)
                {
                    summary = _summaries[i];
                    return true;
                }
            }

            summary = default;
            return false;
        }
    }
}
