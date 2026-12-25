namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// A file in an upload.
    /// </summary>
    public class UploadFile
    {
        private string? _Path = null;
        private string? _Encoding = null;

        /// <summary>
        /// Relative path with forward slashes. Required.
        /// </summary>
        public string? Path
        {
            get { return _Path; }
            set { _Path = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Text content, or base64 when <c>encoding</c> is <c>base64</c>. Required.
        /// </summary>
        public string? Content { get; set; }

        /// <summary>
        /// <c>text</c> (default) or <c>base64</c>.
        /// </summary>
        public string? Encoding
        {
            get { return _Encoding; }
            set { _Encoding = Require.MaxLength(value, 16); }
        }
    }
}
