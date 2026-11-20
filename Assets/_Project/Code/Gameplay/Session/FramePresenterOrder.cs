using System;
using System.Collections.Generic;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The presenters in the order they run each frame, written out in the sandbox scope. A named type rather than a raw
    /// <c>IReadOnlyList&lt;IFramePresenter&gt;</c>, so it can never collide with the container's collection resolution.
    /// </summary>
    public sealed class FramePresenterOrder
    {
        readonly IFramePresenter[] _presenters;

        public FramePresenterOrder(params IFramePresenter[] presenters)
        {
            _presenters = presenters ?? throw new ArgumentNullException(nameof(presenters));
        }

        public int Count => _presenters.Length;

        public IFramePresenter this[int index] => _presenters[index];

        /// <summary>The order as a list (read-only).</summary>
        public IReadOnlyList<IFramePresenter> Presenters => _presenters;
    }
}
