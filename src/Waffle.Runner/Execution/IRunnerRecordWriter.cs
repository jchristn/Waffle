namespace Waffle.Runner.Execution
{
    /// <summary>
    /// Takes the telemetry records of one run. Writing never waits for the disk or the network. Implementations are thread
    /// safe.
    /// </summary>
    public interface IRunnerRecordWriter
    {
        /// <summary>
        /// Write a record.
        /// </summary>
        /// <param name="kind">Record kind: 1 to 64 letters, digits, _ or -. Not report, which the runner writes itself.</param>
        /// <param name="json">The record as JSON. Not null.</param>
        /// <param name="jsonWithoutContent">The record without prompts, replies and other content, used when disk space runs low or the server did not ask for content; null when it has none.</param>
        void Write(string kind, string json, string? jsonWithoutContent);
    }
}
