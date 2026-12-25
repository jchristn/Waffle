namespace Waffle.Server.Core.Requests
{
    using System.Text.Json;

    /// <summary>
    /// Profile to create or change.
    /// </summary>
    public class ProfileRequest
    {
        private string? _Name = null;
        private string? _Description = null;
        private JsonElement? _Document = null;

        /// <summary>
        /// Display name. Default: the name in the document.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// Run profile document, schema version 1.0. Required to create.
        /// </summary>
        public JsonElement? Document
        {
            get { return _Document; }
            set { _Document = Require.Json(value); }
        }
    }
}
