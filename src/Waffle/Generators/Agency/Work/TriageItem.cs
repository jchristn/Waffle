namespace Waffle.Generators.Agency.Work
{
    /// <summary>
    /// One subtask of agency.triage.blocked and agency.triage.open.
    /// </summary>
    internal sealed class TriageItem
    {
        private string _Text = "";

        internal string Kind { get; }

        internal string Text
        {
            get { return _Text; }
            set { _Text = Guard.NotBlank(value); }
        }

        // Null when something that the subtask needs is not there.
        internal string? Result { get; set; }

        // For a sum: the two subtasks whose results it adds up.
        internal TriageItem? Left { get; set; }

        internal TriageItem? Right { get; set; }

        internal TriageItem(string kind)
        {
            Kind = Guard.NotBlank(kind, nameof(kind));
        }
    }
}
