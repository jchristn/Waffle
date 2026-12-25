namespace Waffle.Graders
{
    /// <summary>
    /// One finding read from a review reply.
    /// </summary>
    public class ReviewFinding
    {
        private string _Text = "";
        private int? _StartLine = null;
        private int? _EndLine = null;

        /// <summary>
        /// What the finding says, without the place it names. Never null.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// File it names, or null.
        /// </summary>
        public string? File { get; set; }

        /// <summary>
        /// First line it names, or null. A value below 1 is not a line and becomes null.
        /// </summary>
        public int? StartLine
        {
            get { return _StartLine; }
            set { _StartLine = value < 1 ? null : value; }
        }

        /// <summary>
        /// Last line it names, or null for a single line. A value below 1 is not a line and becomes null.
        /// </summary>
        public int? EndLine
        {
            get { return _EndLine; }
            set { _EndLine = value < 1 ? null : value; }
        }

        /// <summary>
        /// False when the reviewer marked it as optional. Default true.
        /// </summary>
        public bool Blocking { get; set; } = true;
    }
}
