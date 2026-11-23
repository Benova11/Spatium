using NUnit.Framework;

namespace Spatium.Tests.EditMode.Sim
{
    [Category("LongRun")]
    public sealed class ReturnDevTests
    {
        [Test]
        public void Dev_fly_there_and_back()
        {
            var mission = new LunarMission();
            try
            {
                mission.FlyThereAndBack();
            }
            finally
            {
                TestContext.WriteLine(mission.Log.ToString());
            }
        }
    }
}
