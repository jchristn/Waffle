namespace Waffle.Generators.Consistency
{
    using System.Collections.Generic;

    /// <summary>
    /// One task in three styles: formal, chatty, and in short notes.
    /// </summary>
    internal sealed class StyledTask
    {
        internal StyledTask(string family, string kind, string expected, string slip, string? options, IReadOnlyList<string> prompts)
        {
            Family = Guard.NotBlank(family, nameof(family));
            Kind = Guard.NotBlank(kind, nameof(kind));
            Expected = Guard.NotBlank(expected, nameof(expected));
            Slip = Guard.NotBlank(slip, nameof(slip));
            Options = options;
            Prompts = Guard.NotNull(prompts, nameof(prompts));
        }

        internal string Family { get; }

        // number or choice.
        internal string Kind { get; }

        internal string Expected { get; }

        // What a careless reader answers.
        internal string Slip { get; }

        internal string? Options { get; }

        internal IReadOnlyList<string> Prompts { get; }
    }
}
