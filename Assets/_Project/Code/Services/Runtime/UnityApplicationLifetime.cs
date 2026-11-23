using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IApplicationLifetime"/>
    public sealed class UnityApplicationLifetime : IApplicationLifetime
    {
        /// <summary>The longest a quit waits for pending work (<see cref="IQuitFinisher"/>) before it quits anyway, s.</summary>
        public const double FinishBoundSeconds = 2.0;

        readonly IReadOnlyList<IQuitFinisher> _finishers;
        bool _quitting;

        public UnityApplicationLifetime(IReadOnlyList<IQuitFinisher> finishers)
        {
            _finishers = finishers;
        }

        public void Quit() => QuitAsync().Forget();

        async UniTaskVoid QuitAsync()
        {
            if (_quitting)
            {
                return;
            }

            _quitting = true;
            using (var bound = new CancellationTokenSource(TimeSpan.FromSeconds(FinishBoundSeconds)))
            {
                try
                {
                    for (int i = 0; i < _finishers.Count; i++)
                    {
                        await _finishers[i].FinishAsync(bound.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Past the bound: quit with whatever landed.
                }
                finally
                {
                    QuitNow();
                }
            }
        }

        static void QuitNow()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}
