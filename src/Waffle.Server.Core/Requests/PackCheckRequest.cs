namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Pack or task to try without storing it.
    /// </summary>
    public class PackCheckRequest
    {
        private string? _PackId = null;
        private string? _TaskId = null;
        private List<PackFileEdit>? _Files = null;
        private string? _Reply = null;

        /// <summary>
        /// Stored pack that the draft belongs to. Null tries it alone.
        /// </summary>
        public string? PackId
        {
            get { return _PackId; }
            set { _PackId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Task that <c>task</c> replaces. Null for a new one.
        /// </summary>
        public string? TaskId
        {
            get { return _TaskId; }
            set { _TaskId = TestLimits.Name(value); }
        }

        /// <summary>
        /// What the pack says about itself. Null takes the stored values.
        /// </summary>
        public PackDefinition? Pack { get; set; }

        /// <summary>
        /// The whole task. Null tries the pack alone.
        /// </summary>
        public PackTaskDefinition? Task { get; set; }

        /// <summary>
        /// Files to write, copy and delete, as in a change.
        /// </summary>
        public List<PackFileEdit>? Files
        {
            get { return _Files; }
            set { _Files = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// An answer to compare with the expected findings and verdicts. Only for a check of the type <c>seededSet</c>. At most 1,000,000 characters.
        /// </summary>
        public string? Reply
        {
            get { return _Reply; }
            set { _Reply = TestLimits.Text(value); }
        }
    }
}
