namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A change to one file of a pack. Without <c>delete</c> the file is written, from <c>content</c> or from another file.
    /// </summary>
    public class PackFileEdit
    {
        private string? _Path = null;
        private string? _Encoding = null;
        private string? _From = null;

        /// <summary>
        /// Relative path with forward slashes. Required.
        /// </summary>
        public string? Path
        {
            get { return _Path; }
            set { _Path = TestLimits.Value(value); }
        }

        /// <summary>
        /// New content.
        /// </summary>
        public string? Content { get; set; }

        /// <summary>
        /// <c>text</c> for UTF-8 or <c>base64</c>. Default <c>text</c>.
        /// </summary>
        public string? Encoding
        {
            get { return _Encoding; }
            set { _Encoding = TestLimits.Name(value); }
        }

        /// <summary>
        /// File of the pack whose content is taken, as it is before the changes of this request.
        /// </summary>
        public string? From
        {
            get { return _From; }
            set { _From = TestLimits.Value(value); }
        }

        /// <summary>
        /// Whether the file is deleted. Default false.
        /// </summary>
        public bool Delete { get; set; } = false;
    }
}
