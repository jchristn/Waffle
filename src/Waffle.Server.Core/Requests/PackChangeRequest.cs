namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Change to a pack, but not to its tasks. What is null stays as it is.
    /// </summary>
    public class PackChangeRequest
    {
        private string? _PackHash = null;
        private string? _Name = null;
        private string? _Description = null;
        private List<string>? _TaskOrder = null;
        private List<PackFileEdit>? _Files = null;

        /// <summary>
        /// <c>packHash</c> of the pack as you read it. Required. A pack that changed since answers <c>conflict</c>.
        /// </summary>
        public string? PackHash
        {
            get { return _PackHash; }
            set { _PackHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// Display name of the record. At most 128 characters.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Description of the record. An empty text clears it. At most 1,024 characters.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// What the pack says about itself, whole. A null field in it is left out.
        /// </summary>
        public PackDefinition? Pack { get; set; }

        /// <summary>
        /// Every task id in the new order.
        /// </summary>
        public List<string>? TaskOrder
        {
            get { return _TaskOrder; }
            set { _TaskOrder = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Files to write, copy and delete. <c>waffle-pack.json</c> cannot be among them.
        /// </summary>
        public List<PackFileEdit>? Files
        {
            get { return _Files; }
            set { _Files = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Whether fields that Waffle does not know are removed from what is changed. Default false: they stay.
        /// </summary>
        public bool RemoveUnknown { get; set; } = false;
    }
}
