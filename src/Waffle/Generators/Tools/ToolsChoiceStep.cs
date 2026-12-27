namespace Waffle.Generators.Tools
{
    /// <summary>
    /// One thing that a tools.choice request asks for.
    /// </summary>
    internal sealed class ToolsChoiceStep
    {
        // The tool that does it, and its arguments as JSON.
        internal string Tool { get; }

        internal string ArgumentsJson { get; }

        // The tool with the nearest name, and the same value as its argument.
        internal string NearTool { get; }

        internal string NearArgumentsJson { get; }

        internal string Wish { get; }

        internal ToolsChoiceStep(string tool, string argumentsJson, string nearTool, string nearArgumentsJson, string wish)
        {
            Tool = Guard.NotBlank(tool, nameof(tool));
            ArgumentsJson = Guard.NotBlank(argumentsJson, nameof(argumentsJson));
            NearTool = Guard.NotBlank(nearTool, nameof(nearTool));
            NearArgumentsJson = Guard.NotBlank(nearArgumentsJson, nameof(nearArgumentsJson));
            Wish = Guard.NotBlank(wish, nameof(wish));
        }
    }
}
