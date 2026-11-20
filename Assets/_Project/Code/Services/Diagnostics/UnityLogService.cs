using System;
using UnityEngine;

namespace Spatium.Services.Diagnostics
{
    /// <inheritdoc cref="ILogService"/>
    public sealed class UnityLogService : ILogService
    {
        public void Info(string source, string message) => Debug.Log($"[{source}] {message}");

        public void Warning(string source, string message) => Debug.LogWarning($"[{source}] {message}");

        public void Error(string source, string message) => Debug.LogError($"[{source}] {message}");

        public void Exception(string source, Exception exception)
            => Debug.LogException(new Exception($"[{source}] {exception.Message}", exception));
    }
}
