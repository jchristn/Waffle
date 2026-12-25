namespace Waffle.Telemetry
{
    /// <summary>
    /// Size and hash of a content field. They remain when the content itself is not kept.
    /// </summary>
    public class TelemetryContent
    {
        private long _Bytes = 0;
        private string _Sha256 = "";

        /// <summary>
        /// Size in UTF-8 bytes, after secret values were replaced. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Bytes
        {
            get { return _Bytes; }
            set { _Bytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of the UTF-8 text in lowercase hexadecimal, after secret values were replaced. A list is hashed with a
        /// line feed after each item. Null becomes empty.
        /// </summary>
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = value ?? ""; }
        }
    }
}
