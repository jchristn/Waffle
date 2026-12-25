namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Packs;

    /// <summary>
    /// The host's own way to end a review: a line that starts with SIGNAL.
    /// </summary>
    internal sealed class HostVerdictReader : IPackVerdictReader
    {
        public PackVerdictReading Read(string output, IReadOnlyList<string> verdicts)
        {
            ArgumentNullException.ThrowIfNull(output);
            string[] lines = output.Split('\n');
            string? last = lines.LastOrDefault(l => l.StartsWith("SIGNAL ", StringComparison.Ordinal));
            return new PackVerdictReading { Verdict = last?.Substring(7), Findings = String.Join("\n", lines.Where(l => !l.StartsWith("SIGNAL ", StringComparison.Ordinal))) };
        }
    }
}
