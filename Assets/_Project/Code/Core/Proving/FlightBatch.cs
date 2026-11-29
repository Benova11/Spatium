using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// Flies a list of ascents on up to <c>parallelism</c> worker threads (the thread pool, through <see cref="Parallel.For(int, int, ParallelOptions, Action{int})"/>):
    /// each flight its own world, each outcome stored at its flight's index, so the results are in list order whatever the threads did.
    /// Cancellable; reports each finished flight to <c>progress</c> (in finishing order — only the count is meaningful).
    /// </summary>
    static class FlightBatch
    {
        public static AscentOutcome[] Fly(IAscentRunner runner, IReadOnlyList<AscentFlight> flights, int parallelism, CancellationToken cancellation,
            Action finished)
        {
            var outcomes = new AscentOutcome[flights.Count];
            if (parallelism <= 1)
            {
                for (int i = 0; i < flights.Count; i++)
                {
                    outcomes[i] = runner.Fly(flights[i], cancellation);
                    finished();
                }

                return outcomes;
            }

            var options = new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = cancellation };
            try
            {
                Parallel.For(0, flights.Count, options, i =>
                {
                    outcomes[i] = runner.Fly(flights[i], cancellation);
                    finished();
                });
            }
            catch (AggregateException e) when (e.InnerException is OperationCanceledException)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            }

            return outcomes;
        }
    }
}
