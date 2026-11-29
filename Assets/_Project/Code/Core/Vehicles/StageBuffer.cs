namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Fills a caller's stage-summary buffer from an <see cref="IStageStack"/>, growing it until every stage fits (the stack writes at most
    /// the buffer's length and does not say how many it left out): a vehicle of any stage count is read whole. Allocates only when it grows.
    /// </summary>
    public static class StageBuffer
    {
        /// <summary>The stages of <paramref name="vehicle"/> (in the universe, vacuum) into <paramref name="buffer"/>; returns how many.</summary>
        public static int Fill(IStageStack stack, VehicleId vehicle, ref StageSummary[] buffer)
        {
            int count = stack.Compute(vehicle, buffer);
            while (count == buffer.Length)
            {
                buffer = new StageSummary[buffer.Length * 2];
                count = stack.Compute(vehicle, buffer);
            }

            return count;
        }

        /// <summary>The stages of <paramref name="vehicle"/> under <paramref name="ambient"/> into <paramref name="buffer"/>; returns how many.</summary>
        public static int Fill(IStageStack stack, VehicleState vehicle, IStageAmbient ambient, ref StageSummary[] buffer)
        {
            int count = stack.Compute(vehicle, ambient, buffer);
            while (count == buffer.Length)
            {
                buffer = new StageSummary[buffer.Length * 2];
                count = stack.Compute(vehicle, ambient, buffer);
            }

            return count;
        }
    }
}
