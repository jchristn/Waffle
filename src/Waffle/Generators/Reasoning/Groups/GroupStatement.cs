namespace Waffle.Generators.Reasoning.Groups
{
    /// <summary>
    /// How many people are in some of the parts that overlapping groups divide everybody into.
    /// </summary>
    internal sealed class GroupStatement
    {
        internal GroupStatement(string who, bool[] parts)
        {
            Who = Guard.NotBlank(who, nameof(who));
            Parts = Guard.NotNull(parts, nameof(parts));
        }

        // What the people do, as in "take both the yoga and the chess course".
        internal string Who { get; }

        // For each part, whether it counts. Bit i of a part says whether it is inside group i.
        internal bool[] Parts { get; }
    }
}
