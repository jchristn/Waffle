namespace Waffle.Generators.Prose
{
    /// <summary>
    /// A fact of a bloated draft: its padded sentences, a short version, and what has to stay.
    /// </summary>
    internal sealed class DraftFact
    {
        internal DraftFact(string id, string padded, string plain, string value, string? topic)
        {
            Id = Guard.NotBlank(id, nameof(id));
            Padded = Guard.NotBlank(padded, nameof(padded));
            Plain = Guard.NotBlank(plain, nameof(plain));
            Value = Guard.NotBlank(value, nameof(value));
            Topic = topic;
        }

        internal string Id { get; }

        internal string Padded { get; }

        internal string Plain { get; }

        // As the statedFact checker reads it.
        internal string Value { get; }

        // Another value that belongs to it, or null.
        internal string? Second { get; set; }

        // Keywords that stand near a bare number, or null.
        internal string? Topic { get; }
    }
}
