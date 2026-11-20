using NUnit.Framework;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// Pending a guidance law for a low-thrust final stage (linear-tangent / PEG with a coast). With a 2.5° kick LV-9's second
    /// stage burns out a few m/s short of orbit and the third stage (T/W 0.37) has to finish the insertion: the closed loop's
    /// time-to-go sits at its 5 s floor, its vertical command saturates (sin θ = ±1), the stage burns its whole 176 t for
    /// ≈ 60 m/s and ends at 212 × 192 km, and the program then stages into the spacecraft and burns the descent and return
    /// stages too. The flown program (3.5°, <see cref="Lv9MissionTests"/>) reaches orbit on the second stage with the third
    /// stage full. Kept out of <c>tools/sim/run-mission.sh</c>; run it by name to see the failure.
    /// </summary>
    [Category("LongRun")]
    public sealed class Lv9InsertionPendingTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test, Explicit("Pending a low-thrust insertion law (see summary); fails with the current gravity-turn closed loop.")]
        public void LV9_third_stage_finishing_the_insertion() => Lv9MissionTests.FliesToOrbit(AscentMission.Lv9(30.0, 2.5, 35000.0, 1000.0, 100000.0));
    }
}
