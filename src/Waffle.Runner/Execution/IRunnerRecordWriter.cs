namespace Waffle.Runner.Execution
{
    /// <summary>
    /// Takes the telemetry records of one run. Writing never waits for the network. Implementations are thread safe.
    /// </summary>
    public interface IRunnerRecordWriter
    {
        /// <summary>
        /// Write a record.
        /// </summary>
        /// <param name="kind">Record kind: 1 to 64 letters, digits, _ or -. Not report or packs, which the runner writes itself.</param>
        /// <param name="json">The record as JSON. Not null.</param>
        /// <param name="jsonWithoutContent">The record without prompts, replies and other content, used when disk space runs low or the server did not ask for content; null when it has none.</param>
        void Write(string kind, string json, string? jsonWithoutContent);

        /// <summary>
        /// Write a record unless one with the same key was written before, also by an earlier attempt of the run. Use it for a
        /// record that a continued run can make again, so that the server gets it exactly once.
        /// </summary>
        /// <param name="key">What identifies the record within the run. Not empty.</param>
        /// <param name="kind">Record kind, as for Write.</param>
        /// <param name="json">The record as JSON. Not null.</param>
        /// <param name="jsonWithoutContent">The record without content, as for Write.</param>
        /// <returns>False when it was written before.</returns>
        bool WriteOnce(string key, string kind, string json, string? jsonWithoutContent);
    }
}
