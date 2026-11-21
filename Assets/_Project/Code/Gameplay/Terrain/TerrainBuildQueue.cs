using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainBuildQueue"/>
    /// <remarks>
    /// <see cref="TerrainSettings.BuilderThreads"/> background threads, started on the first job and stopped on disposal (the
    /// session scope's end), wait on a semaphore for jobs; jobs and results pass through concurrent queues. A job's buffer is
    /// owned by exactly one side at a time.
    /// </remarks>
    public sealed class TerrainBuildQueue : ITerrainBuildQueue, IDisposable
    {
        readonly ITerrainPatchBuilder _builder;
        readonly TerrainSettings _settings;
        readonly TerrainMeshShape _shape;
        readonly ConcurrentQueue<TerrainPatchData> _jobs = new ConcurrentQueue<TerrainPatchData>();
        readonly ConcurrentQueue<TerrainPatchData> _finished = new ConcurrentQueue<TerrainPatchData>();
        readonly Stack<TerrainPatchData> _pool = new Stack<TerrainPatchData>();
        readonly SemaphoreSlim _signal = new SemaphoreSlim(0);
        readonly CancellationTokenSource _stop = new CancellationTokenSource();
        Thread[] _workers;
        bool _disposed;

        public TerrainBuildQueue(ITerrainPatchBuilder builder, TerrainSettings settings)
        {
            _builder = builder;
            _settings = settings;
            _shape = settings.Shape;
        }

        public int InFlight { get; private set; }

        public bool TryStart(BodyId body, TerrainPatchKey key, BodyHeightField field, double radius, Spatium.Core.Math.Vector3d sun)
        {
            if (InFlight >= _settings.MaxBuildsInFlight || _disposed)
            {
                return false;
            }

            StartWorkers();
            TerrainPatchData patch = _pool.Count > 0 ? _pool.Pop() : new TerrainPatchData(_shape.VertexCount);
            patch.Body = body;
            patch.Key = key;
            patch.Field = field;
            patch.Radius = radius;
            patch.SunDirection = sun;
            InFlight++;
            _jobs.Enqueue(patch);
            _signal.Release();
            return true;
        }

        public bool TryTakeFinished(out TerrainPatchData patch)
        {
            if (_finished.TryDequeue(out patch))
            {
                InFlight--;
                return true;
            }

            return false;
        }

        public void Recycle(TerrainPatchData patch)
        {
            patch.Field = null;
            _pool.Push(patch);
        }

        /// <summary>Stops the workers; a job running finishes into a buffer nobody reads.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _stop.Cancel();
            if (_workers != null)
            {
                _signal.Release(_workers.Length);
                // A worker part-way through a patch finishes it (milliseconds) before it sees the cancellation; only then are the
                // signal and the token's source released.
                foreach (Thread worker in _workers)
                {
                    worker.Join(TimeSpan.FromSeconds(2));
                }
            }

            _signal.Dispose();
            _stop.Dispose();
        }

        void StartWorkers()
        {
            if (_workers != null)
            {
                return;
            }

            _workers = new Thread[Math.Max(1, _settings.BuilderThreads)];
            for (int i = 0; i < _workers.Length; i++)
            {
                _workers[i] = new Thread(Work) { IsBackground = true, Name = "Terrain patch builder " + i, Priority = ThreadPriority.BelowNormal };
                _workers[i].Start();
            }
        }

        void Work()
        {
            CancellationToken stop = _stop.Token;
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    _signal.Wait(stop);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (_jobs.TryDequeue(out TerrainPatchData patch))
                {
                    try
                    {
                        _builder.Build(patch, _shape);
                        patch.Failed = false;
                        patch.Error = null;
                    }
                    catch (Exception exception)
                    {
                        // A patch that cannot be built is handed back marked failed; the presenter logs it and never asks again.
                        patch.Failed = true;
                        patch.Error = exception.GetType().Name + ": " + exception.Message;
                    }

                    _finished.Enqueue(patch);
                }
            }
        }
    }
}
