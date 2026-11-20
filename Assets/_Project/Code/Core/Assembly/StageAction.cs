namespace Spatium.Core.Assembly
{
    /// <summary>What a staged part does when its activation fires (the chip verbs <c>ign rel sep jet dep</c>; stable values).</summary>
    public enum StageAction
    {
        /// <summary>Nothing: the part is not activatable.</summary>
        None = 0,
        /// <summary><c>ign</c>: an engine lights.</summary>
        Ignite = 1,
        /// <summary><c>rel</c>: launch clamps let go.</summary>
        Release = 2,
        /// <summary><c>sep</c>: a decoupler cuts a stage away.</summary>
        Separate = 3,
        /// <summary><c>jet</c>: a fairing or shell is jettisoned.</summary>
        Jettison = 4,
        /// <summary><c>dep</c>: a parachute deploys.</summary>
        Deploy = 5,
    }
}
