namespace Test.Shared.Cli
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// What a CLI run in a shared folder talks to, and where it runs.
    /// </summary>
    public class CliSubjectSource
    {
        /// <summary>
        /// Subject, or null for a new echo subject per spec.
        /// </summary>
        public EchoSubject? Subject { get; set; } = null;

        /// <summary>
        /// Builder used instead of Subject, or null.
        /// </summary>
        public Func<SubjectSpec, SubjectBuildResult>? Build { get; set; } = null;

        /// <summary>
        /// Current folder, or null for the shared one.
        /// </summary>
        public string? Folder { get; set; } = null;
    }
}
