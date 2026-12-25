namespace Waffle.Packs
{
    using System.Collections.Generic;

    /// <summary>
    /// Reads the verdict of a review whose verdict line has a form of the host's own. A pack asks for one by name in
    /// grader.verdictReader, and the host registers it with <see cref="TaskPackEvaluator.RegisterVerdictReader"/>.
    /// Implementations must be thread safe and give the same answer for the same output. An exception makes the task
    /// couldNotRun.
    /// </summary>
    public interface IPackVerdictReader
    {
        /// <summary>
        /// Read the verdict.
        /// </summary>
        /// <param name="output">Final message of whoever did the review. Never null.</param>
        /// <param name="verdicts">Words the pack declares. Never null.</param>
        /// <returns>The verdict, and the text to look for findings in. Not null.</returns>
        PackVerdictReading Read(string output, IReadOnlyList<string> verdicts);
    }
}
