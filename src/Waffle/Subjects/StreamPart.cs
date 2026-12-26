namespace Waffle.Subjects
{
    using System;
    /// <summary>
    /// One part of a streamed response that carried model output.
    /// </summary>
    public class StreamPart
    {
        private double _OffsetMs = 0;
        private int _Characters = 0;
        private StreamPartEnum _Kind = StreamPartEnum.None;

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
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public StreamPartEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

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
