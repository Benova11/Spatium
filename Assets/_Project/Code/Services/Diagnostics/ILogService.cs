using System;

namespace Spatium.Services.Diagnostics
{
    /// <summary>Logging, wrapped so gameplay never calls <c>Debug.Log</c> directly.</summary>
    public interface ILogService
    {
        void Info(string source, string message);

        void Warning(string source, string message);

        void Error(string source, string message);

        void Exception(string source, Exception exception);
    }
}
