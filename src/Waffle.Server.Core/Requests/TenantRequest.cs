namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Tenant to create or change.
    /// </summary>
    public class TenantRequest
    {
        private string? _Name = null;

        /// <summary>
        /// Display name. Required to create.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Whether its users can sign in.
        /// </summary>
        public bool? Active { get; set; }

        /// <summary>
        /// Whether viewers may read captured content.
        /// </summary>
        public bool? AllowViewerContent { get; set; }
    }
}
