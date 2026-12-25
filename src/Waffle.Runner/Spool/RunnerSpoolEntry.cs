namespace Waffle.Runner.Spool
{
    /// <summary>
    /// Where a message is on disk. Immutable.
    /// </summary>
    internal sealed class RunnerSpoolEntry
    {
        internal long Sequence { get; }

        internal string? Segment { get; }

        internal long Offset { get; }

        internal int Length { get; }

        internal string? Replacement { get; }

        internal RunnerSpoolEntry(long sequence, string? segment, long offset, int length, string? replacement)
        {
            Sequence = sequence;
            Segment = segment;
            Offset = offset;
            Length = length;
            Replacement = replacement;
        }
    }
}
