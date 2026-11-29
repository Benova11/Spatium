using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Company.Reading;
using Spatium.Gameplay.Company.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Diagnostics;

namespace Spatium.App.Saves
{
    /// <summary>
    /// Gameplay's <see cref="ICompanyResume"/> on Meta's company saves (the composition root is where the two meet, as
    /// <see cref="FlightResume"/>): a save that does not load is logged with its reason and reported as false.
    /// </summary>
    public sealed class CompanyResume : ICompanyResume
    {
        readonly ICompanySaves _saves;
        readonly ILogService _log;

        public CompanyResume(ICompanySaves saves, ILogService log)
        {
            _saves = saves;
            _log = log;
        }

        public async UniTask<bool> ResumeAsync(string slotId, CancellationToken cancellation)
        {
            LoadFailure failure = await _saves.LoadAsync(slotId, cancellation);
            if (failure != LoadFailure.None)
            {
                _log.Warning(nameof(CompanyResume), $"Company save '{slotId}' did not load: {failure}.");
            }

            return failure == LoadFailure.None;
        }
    }

    /// <summary>
    /// Gameplay's <see cref="ICompanyAutosave"/> on Meta's company saves: the year is captured the moment it is asked for (so a save
    /// asked for as the scene is left holds the year as it was left), and written when the disk is free — a capture that waits is
    /// replaced by a newer one, so the file is always the newest year asked for. The write outlives the scope (no cancellation: a save
    /// under way finishes).
    /// </summary>
    public sealed class CompanyAutosave : ICompanyAutosave
    {
        readonly ICompanySaves _saves;
        readonly ICompanyOverviewReader _overview;
        readonly ILogService _log;
        CompanySaveCapture _waiting;
        bool _writing;

        public CompanyAutosave(ICompanySaves saves, ICompanyOverviewReader overview, ILogService log)
        {
            _saves = saves;
            _overview = overview;
            _log = log;
        }

        public void Request()
        {
            _waiting = _saves.Capture(_overview.Company().Name);
            if (!_writing)
            {
                Write().Forget();
            }
        }

        async UniTaskVoid Write()
        {
            _writing = true;
            try
            {
                while (_waiting != null)
                {
                    CompanySaveCapture capture = _waiting;
                    _waiting = null;
                    if (!await _saves.WriteAsync(CompanySaveFormat.Slot, capture, CancellationToken.None))
                    {
                        _log.Warning(nameof(CompanyAutosave), "The company save could not be written.");
                    }
                }
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(CompanyAutosave), exception);
            }
            finally
            {
                _writing = false;
            }
        }
    }
}
