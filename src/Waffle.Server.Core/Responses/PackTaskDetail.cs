namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A task with its place and what can be done with it.
    /// </summary>
    public class PackTaskDetail
    {
        private string _PackId = "";
        private string _PackHash = "";
        private int _PackVersion = 0;
        private string _Id = "";
        private int _Index = 0;
        private PackTaskDefinition _Task = new PackTaskDefinition();
        private List<string> _Files = new List<string>();
        private List<string> _OwnFiles = new List<string>();
        private List<FieldError> _Problems = new List<FieldError>();

        /// <summary>
        /// Record id of the pack.
        /// </summary>
        public string PackId
        {
            get { return _PackId; }
            set { _PackId = value ?? ""; }
        }

        /// <summary>
        /// Hash of the pack now. Send it back with a change.
        /// </summary>
        public string PackHash
        {
            get { return _PackHash; }
            set { _PackHash = value ?? ""; }
        }

        /// <summary>
        /// Version of the pack. Each change raises it by 1.
        /// </summary>
        public int PackVersion
        {
            get { return _PackVersion; }
            set { _PackVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Task id. Empty when the task has none.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Place in the pack, from 0.
        /// </summary>
        public int Index
        {
            get { return _Index; }
            set { _Index = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The task. With <c>editBlock</c> <c>packUnreadable</c> it has only its id and title.
        /// </summary>
        public PackTaskDefinition Task
        {
            get { return _Task; }
            set { _Task = Require.NotNull(value); }
        }

        /// <summary>
        /// Whether the task can be changed by a role that may.
        /// </summary>
        public bool Editable { get; set; } = false;

        /// <summary>
        /// A code of <c>packEditBlock</c>. Null when it can be changed.
        /// </summary>
        public string? EditBlock { get; set; }

        /// <summary>
        /// Whether the stored text of the task has comments. A change drops them. Comments elsewhere stay.
        /// </summary>
        public bool HasComments { get; set; } = false;

        /// <summary>
        /// Files of the pack that the task uses besides the common starting files.
        /// </summary>
        public List<string> Files
        {
            get { return _Files; }
            set { _Files = Require.NoNulls(value); }
        }

        /// <summary>
        /// Those of them that nothing else in the pack uses.
        /// </summary>
        public List<string> OwnFiles
        {
            get { return _OwnFiles; }
            set { _OwnFiles = Require.NoNulls(value); }
        }

        /// <summary>
        /// What is wrong with the stored task, at most 100. <c>field</c> starts with <c>task</c>, and <c>code</c> is a code of <c>packProblem</c>.
        /// </summary>
        public List<FieldError> Problems
        {
            get { return _Problems; }
            set { _Problems = Require.NoNulls(value); }
        }
    }
}
