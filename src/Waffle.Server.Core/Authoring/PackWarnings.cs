namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <c>warnings</c> of a tried pack or task.
    /// </summary>
    public static class PackWarnings
    {
        /// <summary>
        /// Without a solution nothing proves that the task can be solved.
        /// </summary>
        public const string NoReference = "packNoReference";

        /// <summary>
        /// The answer of the solution does not pass the check. Parameter: <c>reason</c>.
        /// </summary>
        public const string ReferenceFails = "packReferenceFails";

        /// <summary>
        /// An argument looks like it is meant for a shell, which is not used. Parameter: <c>value</c>.
        /// </summary>
        public const string ShellText = "packShellText";

        /// <summary>
        /// The program name has a space, so arguments may have ended up in it. Parameter: <c>value</c>.
        /// </summary>
        public const string ProgramSpace = "packProgramSpace";

        /// <summary>
        /// Only a judge can check the task.
        /// </summary>
        public const string JudgeNeeded = "packJudgeNeeded";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { NoReference, ReferenceFails, ShellText, ProgramSpace, JudgeNeeded }.AsReadOnly();
    }
}
