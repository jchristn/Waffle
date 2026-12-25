namespace Waffle.Telemetry
{
    /// <summary>
    /// When one piece of process output arrived. The text itself is in the output fields.
    /// </summary>
    public class OutputPart
    {
        private double _OffsetMs = 0;
        private long _Bytes = 0;
        private OutputStreamEnum _Stream = OutputStreamEnum.Output;

        /// <summary>
        /// Milliseconds after the process was started. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public double OffsetMs
        {
            get { return _OffsetMs; }
            set { _OffsetMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Stream it was written to. Default Output.
        /// </summary>
        public OutputStreamEnum Stream
        {
            get { return _Stream; }
            set { _Stream = Guard.Defined(value); }
        }

        /// <summary>
        /// Size in bytes. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Bytes
        {
            get { return _Bytes; }
            set { _Bytes = Guard.AtLeastZero(value); }
        }
    }
}
