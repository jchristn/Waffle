namespace Waffle.Server.Core.Requests
{
    using System.Text.Json;

    /// <summary>
    /// Settings to resolve.
    /// </summary>
    public class ProfileResolveRequest
    {
        private string? _ProfileId = null;
        private JsonElement? _Document = null;
        private JsonElement? _Settings = null;
        private string? _Dimension = null;
        private string? _SubDimension = null;
        private string? _Template = null;

        /// <summary>
        /// Stored profile.
        /// </summary>
        public string? ProfileId
        {
            get { return _ProfileId; }
            set { _ProfileId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Run profile document, instead of <c>profileId</c>.
        /// </summary>
        public JsonElement? Document
        {
            get { return _Document; }
            set { _Document = Require.Json(value); }
        }

        /// <summary>
        /// Explicit run settings that replace the profile's run-level values.
        /// </summary>
        public JsonElement? Settings
        {
            get { return _Settings; }
            set { _Settings = Require.Json(value); }
        }

        /// <summary>
        /// Dimension to resolve for.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Sub-dimension to resolve for.
        /// </summary>
        public string? SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Template to resolve for.
        /// </summary>
        public string? Template
        {
            get { return _Template; }
            set { _Template = Require.MaxLength(value, 256); }
        }
    }
}
