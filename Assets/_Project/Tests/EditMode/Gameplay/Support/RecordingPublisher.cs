using System.Collections.Generic;
using MessagePipe;

namespace Spatium.Tests.EditMode.Gameplay.Support
{
    /// <summary>Test double: a MessagePipe publisher that appends every message to a log shared by all channels.</summary>
    public sealed class RecordingPublisher<T> : IPublisher<T>
    {
        readonly List<object> _log;

        public RecordingPublisher(List<object> log)
        {
            _log = log;
        }

        public void Publish(T message) => _log.Add(message);
    }
}
