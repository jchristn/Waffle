namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Something the tools of tools.choice can do to documents.
    /// </summary>
    internal sealed class ToolsChoiceVerb
    {
        // First words of the tool names. A case uses one of them.
        internal IReadOnlyList<string> Names { get; }

        // What the tool does, with # for the documents.
        internal string Effect { get; }

        // How a user asks for it, with # for the documents.
        internal string Wish { get; }

        internal ToolsChoiceVerb(IReadOnlyList<string> names, string effect, string wish)
        {
            Guard.NoNulls(names, nameof(names));
            if (names.Count < 1) throw new ArgumentException("At least one name is required.", nameof(names));
            Names = names;
            Effect = Guard.NotBlank(effect, nameof(effect));
            Wish = Guard.NotBlank(wish, nameof(wish));
        }
    }
}
