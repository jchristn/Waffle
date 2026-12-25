namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// A case template.
    /// </summary>
    public class TemplateInfo
    {
        private string _Id = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "";
        private string _Suite = "";
        private int _SuiteVersion = 0;
        private string _Source = "";
        private List<string> _Requires = new List<string>();
        private List<string> _Graders = new List<string>();

        /// <summary>
        /// Template id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// <c>trap</c>, <c>control</c> or <c>standard</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Suite id.
        /// </summary>
        public string Suite
        {
            get { return _Suite; }
            set { _Suite = value ?? ""; }
        }

        /// <summary>
        /// Suite version.
        /// </summary>
        public int SuiteVersion
        {
            get { return _SuiteVersion; }
            set { _SuiteVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Where it was loaded from.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? ""; }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Capabilities the subject needs.
        /// </summary>
        public List<string> Requires
        {
            get { return _Requires; }
            set { _Requires = Require.NoNulls(value); }
        }

        /// <summary>
        /// Generator, for generated cases.
        /// </summary>
        public string? Generator { get; set; }

        /// <summary>
        /// Graders.
        /// </summary>
        public List<string> Graders
        {
            get { return _Graders; }
            set { _Graders = Require.NoNulls(value); }
        }
    }
}
