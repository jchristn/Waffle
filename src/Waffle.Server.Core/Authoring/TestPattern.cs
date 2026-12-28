namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// A regular expression of a test, explained by examples.
    /// </summary>
    public class TestPattern
    {
        private string _Pattern = "";
        private string? _Match = null;
        private List<string> _Examples = new List<string>();

        /// <summary>
        /// The pattern as the test writes it. One that starts with <c>re:</c> ignores case and the kind of quotes and dashes, and so do the patterns of the checkers <c>claims</c> and <c>nearby</c>, which get the prefix here.
        /// </summary>
        public string Pattern
        {
            get { return _Pattern; }
            set { _Pattern = value ?? ""; }
        }

        /// <summary>
        /// Whether it is a regular expression that .NET can read.
        /// </summary>
        public bool Valid { get; set; } = false;

        /// <summary>
        /// Whether it needs longer than the graders allow.
        /// </summary>
        public bool Slow { get; set; } = false;

        /// <summary>
        /// Whether the correct answer, or the sample of the request, has a text that fits.
        /// </summary>
        public bool Fits { get; set; } = false;

        /// <summary>
        /// That text. Null when nothing fits, or when what fits is empty.
        /// </summary>
        public string? Match
        {
            get { return _Match; }
            set { _Match = value; }
        }

        /// <summary>
        /// Other texts that fit, at most 5. An ellipsis stands for any text. Empty when none was found.
        /// </summary>
        public List<string> Examples
        {
            get { return _Examples; }
            set { _Examples = Require.NoNulls(value); }
        }
    }
}
