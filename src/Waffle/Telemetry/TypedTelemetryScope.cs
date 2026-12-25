namespace Waffle.Telemetry
{
    /// <summary>
    /// A scope whose record has a known kind.
    /// </summary>
    /// <typeparam name="T">Kind of record.</typeparam>
    public sealed class TelemetryScope<T> : TelemetryScope where T : TelemetryRecord
    {
        /// <summary>
        /// The record. Fill it in before the scope ends; later changes are not recorded.
        /// </summary>
        public new T Record
        {
            get { return (T)base.Record; }
        }

        internal TelemetryScope(TelemetryRecorder? recorder, TelemetryScope? parent, T record, TelemetryPolicy? policy = null) : base(recorder, parent, record, policy)
        {
        }
    }
}
