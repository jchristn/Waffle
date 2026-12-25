namespace Waffle.Server.Events
{
    using System.Collections.Generic;

    /// <summary>
    /// A message from an event client.
    /// </summary>
    internal sealed class ClientMessage
    {
        private string _Type = "";
        private List<string> _RunIds = new List<string>();
        private List<string> _Types = new List<string>();

        /// <summary>
        /// <c>authenticate</c>, <c>subscribe</c> or <c>ping</c>.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = value ?? ""; }
        }

        /// <summary>
        /// Token of <c>authenticate</c>.
        /// </summary>
        public string? Token { get; set; }

        /// <summary>
        /// Runs of <c>subscribe</c>. Default empty, which means all.
        /// </summary>
        public List<string> RunIds
        {
            get { return _RunIds; }
            set { _RunIds = value ?? new List<string>(); }
        }

        /// <summary>
        /// Event types of <c>subscribe</c>. Default empty, which means all.
        /// </summary>
        public List<string> Types
        {
            get { return _Types; }
            set { _Types = value ?? new List<string>(); }
        }

        /// <summary>
        /// Replay events after this number, or null. Any value is valid.
        /// </summary>
        public long? AfterSequence { get; set; }

        /// <summary>
        /// Instance that gave the number, or null.
        /// </summary>
        public string? InstanceId { get; set; }
    }
}
