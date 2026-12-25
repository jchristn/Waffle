namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Filter and paging for recorded fields.
    /// </summary>
    public class TelemetryFieldFilter : EnumerationQuery
    {
        private string? _RecordKind = null;

        /// <summary>
        /// Only fields of this kind of record.
        /// </summary>
        public string? RecordKind
        {
            get { return _RecordKind; }
            set { _RecordKind = Require.MaxLength(value, 512); }
        }
    }
}
