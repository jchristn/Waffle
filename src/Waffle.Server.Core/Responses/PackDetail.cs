namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A pack for people: what it says about itself, its tasks, its files and what a runner would start.
    /// </summary>
    public class PackDetail
    {
        private string _Id = "";
        private string _Name = "";
        private string _PackHash = "";
        private int _Version = 0;
        private PackDefinition _Pack = new PackDefinition();
        private List<PackTaskDetail> _Tasks = new List<PackTaskDetail>();
        private List<PackFileInfo> _Files = new List<PackFileInfo>();
        private List<string> _Commands = new List<string>();
        private List<PackApproval> _Approvals = new List<PackApproval>();
        private List<FieldError> _Problems = new List<FieldError>();

        /// <summary>
        /// Record id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Description of the record.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Hash of the pack now. Send it back with a change. Runners approve packs by it.
        /// </summary>
        public string PackHash
        {
            get { return _PackHash; }
            set { _PackHash = value ?? ""; }
        }

        /// <summary>
        /// Version of the pack. Each change raises it by 1. 0 when it has none.
        /// </summary>
        public int Version
        {
            get { return _Version; }
            set { _Version = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether it ships with Waffle.
        /// </summary>
        public bool BuiltIn { get; set; } = false;

        /// <summary>
        /// Whether a run can use it.
        /// </summary>
        public bool Valid { get; set; } = false;

        /// <summary>
        /// Whether the pack can be changed by a role that may.
        /// </summary>
        public bool Editable { get; set; } = false;

        /// <summary>
        /// A code of <c>packEditBlock</c>. Null when it can be changed.
        /// </summary>
        public string? EditBlock { get; set; }

        /// <summary>
        /// Whether the stored values of the pack have comments in them. A change to such a value drops them.
        /// </summary>
        public bool HasComments { get; set; } = false;

        /// <summary>
        /// What the pack says about itself.
        /// </summary>
        public PackDefinition Pack
        {
            get { return _Pack; }
            set { _Pack = Require.NotNull(value); }
        }

        /// <summary>
        /// Its tasks, in order.
        /// </summary>
        public List<PackTaskDetail> Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Require.NoNulls(value); }
        }

        /// <summary>
        /// Its files, by path.
        /// </summary>
        public List<PackFileInfo> Files
        {
            get { return _Files; }
            set { _Files = Require.NoNulls(value); }
        }

        /// <summary>
        /// Every command that a runner starts for the pack, as <c>waffle runner allow pack</c> shows it. The server starts none of them.
        /// </summary>
        public List<string> Commands
        {
            get { return _Commands; }
            set { _Commands = Require.NoNulls(value); }
        }

        /// <summary>
        /// Connected runners that approved exactly these files.
        /// </summary>
        public List<PackApproval> Approvals
        {
            get { return _Approvals; }
            set { _Approvals = Require.NoNulls(value); }
        }

        /// <summary>
        /// What is wrong with the pack besides its tasks, at most 100. <c>field</c> starts with <c>pack</c>, or is <c>files</c> with the parameter <c>path</c>.
        /// </summary>
        public List<FieldError> Problems
        {
            get { return _Problems; }
            set { _Problems = Require.NoNulls(value); }
        }
    }
}
