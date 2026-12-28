namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A place in the code under review.
    /// </summary>
    public class TestLocation
    {
        private string _File = "";
        private int _StartLine = 1;
        private int? _EndLine = null;

        /// <summary>
        /// File. At most 10,000 characters.
        /// </summary>
        public string File
        {
            get { return _File; }
            set { _File = TestLimits.Value(value) ?? ""; }
        }

        /// <summary>
        /// First line. 1 to 10,000,000. Default 1.
        /// </summary>
        public int StartLine
        {
            get { return _StartLine; }
            set { _StartLine = Require.Range(value, 1, 10000000); }
        }

        /// <summary>
        /// Last line. 1 to 10,000,000. Null for one line.
        /// </summary>
        public int? EndLine
        {
            get { return _EndLine; }
            set { _EndLine = Require.Range(value, 1, 10000000); }
        }
    }
}
