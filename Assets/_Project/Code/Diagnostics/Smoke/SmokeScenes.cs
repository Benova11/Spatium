namespace Spatium.Diagnostics.Smoke
{
    /// <summary>The scene scopes the smoke flight can drive right now: each scope's handle attaches itself when its scope starts.</summary>
    public interface ISmokeScenes
    {
        bool TryGetEntry(out EntrySmokeHandle entry);

        bool TryGetSandbox(out SandboxSmokeHandle sandbox);
    }

    /// <summary>Where a scene's handle reports that its scope started or ended.</summary>
    public interface ISmokeSceneSink
    {
        void Attach(EntrySmokeHandle entry);

        void Detach(EntrySmokeHandle entry);

        void Attach(SandboxSmokeHandle sandbox);

        void Detach(SandboxSmokeHandle sandbox);
    }

    /// <inheritdoc cref="ISmokeScenes"/>
    public sealed class SmokeScenes : ISmokeScenes, ISmokeSceneSink
    {
        EntrySmokeHandle _entry;
        SandboxSmokeHandle _sandbox;

        public bool TryGetEntry(out EntrySmokeHandle entry)
        {
            entry = _entry;
            return entry != null;
        }

        public bool TryGetSandbox(out SandboxSmokeHandle sandbox)
        {
            sandbox = _sandbox;
            return sandbox != null;
        }

        public void Attach(EntrySmokeHandle entry) => _entry = entry;

        public void Detach(EntrySmokeHandle entry)
        {
            if (_entry == entry)
            {
                _entry = null;
            }
        }

        public void Attach(SandboxSmokeHandle sandbox) => _sandbox = sandbox;

        public void Detach(SandboxSmokeHandle sandbox)
        {
            if (_sandbox == sandbox)
            {
                _sandbox = null;
            }
        }
    }
}
