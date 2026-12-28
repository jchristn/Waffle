namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Task to add or change.
    /// </summary>
    public class PackTaskRequest
    {
        private string? _PackHash = null;
        private List<PackFileEdit>? _Files = null;

        /// <summary>
        /// <c>packHash</c> of the pack as you read it. Required to change a task. A pack that changed since answers <c>conflict</c>.
        /// </summary>
        public string? PackHash
        {
            get { return _PackHash; }
            set { _PackHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// The whole task. A null field is left out of it. Required.
        /// </summary>
        public PackTaskDefinition? Task { get; set; }

        /// <summary>
        /// Files to write, copy and delete with it. <c>waffle-pack.json</c> cannot be among them.
        /// </summary>
        public List<PackFileEdit>? Files
        {
            get { return _Files; }
            set { _Files = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Whether fields that Waffle does not know are removed from the task. Default false: they stay.
        /// </summary>
        public bool RemoveUnknown { get; set; } = false;
    }
}
