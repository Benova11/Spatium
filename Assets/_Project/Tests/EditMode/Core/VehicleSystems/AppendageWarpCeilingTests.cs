using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>
    /// UX living-vehicle §7: while a solar wing moves, warp is held to physics warp (the motion is seen), named by its direction; at rest no
    /// ceiling. The wing's deploy time is the rig's 30 s (stated), so the motion ends 30 s after the command.
    /// </summary>
    public sealed class AppendageWarpCeilingTests
    {
        [Test]
        public void WingsMovingHoldWarpToPhysicsWarpUntilTheMotionEnds()
        {
            var rig = new SystemsRig(TestSystems.Wing());
            VehicleState vehicle = rig.Orbit(7.0e6, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            var ceiling = new AppendageWarpCeiling(rig.Sim.Universe, rig.Parts, rig.Sim.Settings);
            double start = rig.Sim.Universe.Time;

            Assert.That(ceiling.TryGetCeiling(vehicle, out _, out _), Is.False, "stowed at rest: no ceiling");

            var wing = (SolarPanelModuleDefinition)rig.Parts.Get(SystemsRig.Box).Modules[0];
            DeployableRule.Command(wing, rig.Module<DeployableModuleState>(vehicle), DeployTarget.Deployed, start);
            Assert.That(ceiling.TryGetCeiling(vehicle, out double rate, out WarpLimitReason reason), Is.True);
            Assert.That(rate, Is.EqualTo(rig.Sim.Settings.MaxPhysicsWarpRate));
            Assert.That(reason, Is.EqualTo(WarpLimitReason.WingsDeploying));

            rig.Sim.Universe.Restore(start + 30.0 + 1e-6, 0, rig.Sim.Settings.FixedStep);
            Assert.That(ceiling.TryGetCeiling(vehicle, out _, out _), Is.False, "deployed at rest after its 30 s: no ceiling");

            DeployableRule.Command(wing, rig.Module<DeployableModuleState>(vehicle), DeployTarget.Stowed, rig.Sim.Universe.Time);
            Assert.That(ceiling.TryGetCeiling(vehicle, out _, out reason), Is.True);
            Assert.That(reason, Is.EqualTo(WarpLimitReason.WingsStowing));
        }

        [Test]
        public void TheLowestCeilingWins()
        {
            var both = new WarpCeilings(new IWarpCeiling[] { new Fixed(4, WarpLimitReason.WingsDeploying), new Fixed(1, WarpLimitReason.Landing), new NullWarpCeiling() });
            Assert.That(both.TryGetCeiling(null, out double rate, out WarpLimitReason reason), Is.True);
            Assert.That(rate, Is.EqualTo(1));
            Assert.That(reason, Is.EqualTo(WarpLimitReason.Landing));
            Assert.That(new WarpCeilings(new IWarpCeiling[] { new NullWarpCeiling() }).TryGetCeiling(null, out _, out _), Is.False);
        }

        sealed class Fixed : IWarpCeiling
        {
            readonly double _rate;
            readonly WarpLimitReason _reason;

            public Fixed(double rate, WarpLimitReason reason)
            {
                _rate = rate;
                _reason = reason;
            }

            public bool TryGetCeiling(VehicleState vehicle, out double maxRate, out WarpLimitReason reason)
            {
                maxRate = _rate;
                reason = _reason;
                return true;
            }
        }
    }
}
