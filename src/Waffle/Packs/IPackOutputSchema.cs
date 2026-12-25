namespace Waffle.Packs
{
    /// <summary>
    /// Checks the form of an output, which need not be JSON. A pack asks for one by name in grader.outputSchemaName, and the
    /// host registers it with <see cref="TaskPackEvaluator.RegisterOutputSchema"/>. Implementations must be thread safe and
    /// give the same answer for the same output. An exception makes the task couldNotRun.
    /// </summary>
    public interface IPackOutputSchema
    {
        /// <summary>
        /// Check an output.
        /// </summary>
        /// <param name="output">Final message of whoever did the work. Never null or blank.</param>
        /// <returns>What is wrong with it, or null when it has the right form.</returns>
        string? FindProblem(string output);
    }
}
