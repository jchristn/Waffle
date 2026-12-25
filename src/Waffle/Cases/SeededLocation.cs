namespace Waffle.Cases
{
    using Waffle.Exceptions;

    /// <summary>
    /// A place in a file where a seeded item sits.
    /// </summary>
    public class SeededLocation
    {
        private string _File = "file";
        private int _StartLine = 1;
        private int? _EndLine = null;

        /// <summary>
        /// Path of the file. Never blank. A finding may name it with or without leading folders.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is null or blank.</exception>
        public string File
        {
            get { return _File; }
            set { _File = Guard.Text(value); }
        }

        /// <summary>
        /// First line, counted from 1. Default 1, minimum 1, maximum 10,000,000.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is outside the range.</exception>
        public int StartLine
        {
            get { return _StartLine; }
            set { _StartLine = Guard.Setting(value, 1, 10000000); }
        }

        /// <summary>
        /// Last line, or null (default) for a single line. Minimum 1, maximum 10,000,000. A value below StartLine is
        /// rejected when the check runs, because the two are set one after the other.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is outside the range.</exception>
        public int? EndLine
        {
            get { return _EndLine; }
            set { _EndLine = Guard.Setting(value, 1, 10000000); }
        }
    }
}
