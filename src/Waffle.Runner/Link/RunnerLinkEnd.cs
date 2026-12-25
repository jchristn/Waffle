namespace Waffle.Runner.Link
{
    /// <summary>
    /// Why a link ended. Immutable.
    /// </summary>
    internal sealed class RunnerLinkEnd
    {
        internal bool Refused { get; }

        internal string? Code { get; }

        internal string Reason { get; }

        internal RunnerLinkEnd(bool refused, string? code, string reason)
        {
            Refused = refused;
            Code = code;
            Reason = reason;
        }
    }
}
