namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// An isolated customer or team. Every other record belongs to one.
    /// </summary>
    public class Tenant : IEntity
    {
        private string _Id = Ids.New(Ids.Tenant);
        private string _Name = "";
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>ten_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Display name, unique on the server.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Whether its users and credentials can sign in. Default true.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Whether it is protected from deletion.
        /// </summary>
        public bool Protected { get; set; } = false;

        /// <summary>
        /// Whether viewers may read captured prompts, replies and tool output.
        /// </summary>
        public bool AllowViewerContent { get; set; } = false;

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
