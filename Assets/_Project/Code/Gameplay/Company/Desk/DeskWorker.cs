using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using Spatium.Services.Diagnostics;
using VContainer.Unity;

namespace Spatium.Gameplay.Company.Desk
{
    /// <summary>
    /// Work the design desk keeps off the frame (rules §13): the instant estimate's payload searches cost tens of milliseconds a sheet,
    /// the chief engineer's search seconds. <paramref name="work"/> runs off the calling thread; <paramref name="done"/> is called with
    /// its result and the time the work took, ms, on the thread that ticks the worker. Work that throws is logged and
    /// <paramref name="failed"/> is called there instead: every piece of work ends in exactly one of the two, so its asker is never left
    /// waiting (gate-4 A-S4). A test's worker runs all of it at once.
    /// </summary>
    public interface IDeskWorker
    {
        void Run<T>(Func<T> work, Action<T, double> done, Action failed);
    }

    /// <summary>
    /// The desk's own threads: two, so the chief engineer's search (seconds) never holds up a stepper's answer (tens of milliseconds).
    /// Their own and not the pool's, because a proof under way holds every pool thread for tens of seconds and a stepper's answer must
    /// not queue behind it. Results are handed back on the main thread at the next tick. Stopped with its scope; what is unfinished then
    /// is dropped.
    /// </summary>
    public sealed class ThreadedDeskWorker : IDeskWorker, ITickable, IDisposable
    {
        /// <summary>One for a reading, one for the proposals: the desk never has more than one of each in flight.</summary>
        const int Threads = 2;

        readonly ILogService _log;
        readonly BlockingCollection<Action> _jobs = new BlockingCollection<Action>();
        readonly ConcurrentQueue<Action> _finished = new ConcurrentQueue<Action>();

        public ThreadedDeskWorker(ILogService log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            for (int i = 0; i < Threads; i++)
            {
                new Thread(Work) { IsBackground = true, Name = "Design desk " + (i + 1) }.Start();
            }
        }

        public void Run<T>(Func<T> work, Action<T, double> done, Action failed)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            if (done == null) throw new ArgumentNullException(nameof(done));
            if (failed == null) throw new ArgumentNullException(nameof(failed));
            if (_jobs.IsAddingCompleted)
            {
                return;
            }

            _jobs.Add(() =>
            {
                var clock = Stopwatch.StartNew();
                try
                {
                    T result = work();
                    double milliseconds = clock.Elapsed.TotalMilliseconds;
                    _finished.Enqueue(() => done(result, milliseconds));
                }
                catch (Exception exception)
                {
                    _finished.Enqueue(() =>
                    {
                        _log.Exception(nameof(ThreadedDeskWorker), exception);
                        failed();
                    });
                }
            });
        }

        /// <summary>Hands the finished work back, on the main thread.</summary>
        public void Tick()
        {
            while (_finished.TryDequeue(out Action finished))
            {
                finished();
            }
        }

        void Work()
        {
            try
            {
                foreach (Action job in _jobs.GetConsumingEnumerable())
                {
                    job();
                }
            }
            catch (ObjectDisposedException)
            {
                // The scope went while the thread waited for work.
            }
        }

        public void Dispose()
        {
            if (!_jobs.IsAddingCompleted)
            {
                _jobs.CompleteAdding();
            }
        }
    }
}
