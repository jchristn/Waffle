namespace Waffle.Subjects
{
    /// <summary>
    /// One part of a streamed response that carried model output.
    /// </summary>
    public class StreamPart
    {
        private double _OffsetMs = 0;
        private int _Characters = 0;

        /// <summary>
        /// Milliseconds after the request was sent.
        /// </summary>
        public double OffsetMs
        {
            get { return _OffsetMs; }
            set { _OffsetMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// What it carried.
        /// </summary>
        public StreamPartEnum Kind { get; set; } = StreamPartEnum.None;

        /// <summary>
        /// Size of the event in characters.
        /// </summary>
        public int Characters
        {
            get { return _Characters; }
            set { _Characters = Guard.AtLeastZero(value); }
        }
    }
}
