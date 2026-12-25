namespace Waffle.Runner.Link
{
    /// <summary>
    /// One received WebSocket message: its text, or the reason that there is none. Immutable.
    /// </summary>
    internal sealed class RunnerFrame
    {
        internal string? Text { get; }

        internal bool Unreadable { get; }

        internal RunnerLinkEnd? End { get; }

        internal RunnerFrame(string? text, bool unreadable, RunnerLinkEnd? end)
        {
            Text = text;
            Unreadable = unreadable;
            End = end;
        }
    }
}
