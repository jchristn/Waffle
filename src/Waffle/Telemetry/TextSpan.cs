namespace Waffle.Telemetry
{
    /// <summary>
    /// A stretch of text, counted in UTF-16 characters.
    /// </summary>
    public class TextSpan
    {
        private int _Start = 0;
        private int _Length = 0;

        /// <summary>
        /// Zero-based position of the first character. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Start
        {
            get { return _Start; }
            set { _Start = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Characters in the stretch. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Length
        {
            get { return _Length; }
            set { _Length = Guard.AtLeastZero(value); }
        }
    }
}
