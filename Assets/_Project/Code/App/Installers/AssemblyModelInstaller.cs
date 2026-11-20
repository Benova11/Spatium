using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The Core assembly model for the hall's scope (T1's <c>Spatium.Core.Assembly</c>): its tunables — Core's defaults with
    /// the hall's clear height from <see cref="AssemblyHallSettings"/> (one home) — its rules, geometry, editor and read-outs,
    /// and the facade the hall's presenters take.
    /// </summary>
    public static class AssemblyModelInstaller
    {
        public static void Register(IContainerBuilder builder, AssemblyHallSettings hall)
        {
            AssemblySettings defaults = AssemblySettings.Default;
            builder.RegisterInstance(new AssemblySettings(defaults.PartLimit, defaults.RollStep, defaults.DiameterTolerance, defaults.NodeMatchTolerance,
                hall.ClearHeight, defaults.NearLimitUtilisation, defaults.OverLimitUtilisation, defaults.UndoMemoryBudgetBytes, defaults.LaunchBody));
            builder.RegisterInstance(NodeKindTable.Default);
            builder.RegisterInstance(NodePairingTable.Default);

            builder.Register<AssemblyModel>(Lifetime.Scoped).As<IAssemblyModel>();
        }
    }
}
