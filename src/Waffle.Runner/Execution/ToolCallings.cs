namespace Waffle.Runner.Execution
{
    using System.Collections.Generic;

    /// <summary>
    /// What a connection test found out about tool calls.
    /// </summary>
    public static class ToolCallings
    {
        /// <summary>
        /// The model called the tool it was asked to call.
        /// </summary>
        public const string Works = "works";

        /// <summary>
        /// The endpoint accepted the tool, and the model did not call it.
        /// </summary>
        public const string NotCalled = "notCalled";

        /// <summary>
        /// The endpoint refused a request with a tool.
        /// </summary>
        public const string Refused = "refused";

        /// <summary>
        /// Tools are turned off for the subject.
        /// </summary>
        public const string Off = "off";

        /// <summary>
        /// Every value.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { Works, NotCalled, Refused, Off }.AsReadOnly();
    }
}
