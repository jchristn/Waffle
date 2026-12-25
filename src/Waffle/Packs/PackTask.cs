namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One task of a pack.
    /// </summary>
    public class PackTask
    {
        private string _Id = "";
        private string _Title = "";
        private Dictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private string _Prompt = "";
        private List<string> _Attachments = new List<string>();
        private int? _TimeoutSeconds = null;
        private PackGrader _Grader = new PackGrader();

        /// <summary>
        /// Unique in the pack. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotNull(value); }
        }

        /// <summary>
        /// Short name for people. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Title
        {
            get { return _Title; }
            set { _Title = Guard.NotNull(value); }
        }

        /// <summary>
        /// Free labels that Waffle stores and returns without reading them. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }

        /// <summary>
        /// Free text such as easy, or null.
        /// </summary>
        public string? Difficulty { get; set; }

        /// <summary>
        /// System prompt, or null.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// What to do. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Prompt
        {
            get { return _Prompt; }
            set { _Prompt = Guard.NotNull(value); }
        }

        /// <summary>
        /// Files in the pack added to the prompt. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Attachments
        {
            get { return _Attachments; }
            set { _Attachments = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Folder in the pack copied over the fixture for this task, or null.
        /// </summary>
        public string? Setup { get; set; }

        /// <summary>
        /// Names of the tools the task needs. Null means every tool of the pack, empty means none.
        /// </summary>
        public List<string>? Toolchain { get; set; }

        /// <summary>
        /// Seconds the subject may work, or null for the default. A run profile replaces it. Minimum 1, maximum 86400.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int? TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.Range((int?)value, 1, 86400); }
        }

        /// <summary>
        /// How the work is judged. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public PackGrader Grader
        {
            get { return _Grader; }
            set { _Grader = Guard.NotNull(value); }
        }

        /// <summary>
        /// A known good answer for validation, or null.
        /// </summary>
        public PackReference? Reference { get; set; }

        /// <summary>
        /// True when grading reads or runs something in the workspace. False when the final message alone is graded, by
        /// seededSet and rubric.
        /// </summary>
        public bool NeedsWorkspace
        {
            get { return RunsCommands || Grader.Type == PackGraderTypeEnum.ByteComparison; }
        }

        /// <summary>
        /// True when grading runs commands.
        /// </summary>
        public bool RunsCommands
        {
            get { return Grader.Type == PackGraderTypeEnum.Command || Grader.Type == PackGraderTypeEnum.Mutation; }
        }
    }
}
