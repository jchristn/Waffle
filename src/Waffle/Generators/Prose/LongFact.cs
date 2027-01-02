namespace Waffle.Generators.Prose
{
    /// <summary>
    /// News in a long report that the reader wants to know.
    /// </summary>
    internal sealed class LongFact
    {
        private string _OldSummary = "";

        internal LongFact(string project, string report, string value, string summary)
        {
            Project = Guard.NotBlank(project, nameof(project));
            Report = Guard.NotBlank(report, nameof(report));
            Value = Guard.NotBlank(value, nameof(value));
            Summary = Guard.NotBlank(summary, nameof(summary));
        }

        internal string Project { get; }

        // The sentence in the report of the project.
        internal string Report { get; }

        // What the summary has to give, as the statedFact checker reads it.
        internal string Value { get; }

        internal string Summary { get; }

        // The sentence that corrects the report, and the value it corrects, or null.
        internal string? Correction { get; set; }

        internal string? Old { get; set; }

        internal string OldSummary
        {
            get { return _OldSummary; }
            set { _OldSummary = Guard.NotNull(value); }
        }
    }
}
