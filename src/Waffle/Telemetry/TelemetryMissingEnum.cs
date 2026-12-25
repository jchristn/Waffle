namespace Waffle.Telemetry
{
    /// <summary>
    /// Why a value is missing. Names never change, so they can be stored and translated.
    /// </summary>
    public enum TelemetryMissingEnum
    {
        /// <summary>
        /// The step that ran did not supply it.
        /// </summary>
        NotRecorded,

        /// <summary>
        /// It has no meaning for this record.
        /// </summary>
        NotApplicable,

        /// <summary>
        /// No response arrived.
        /// </summary>
        NoResponse,

        /// <summary>
        /// The response had no such part.
        /// </summary>
        NotInResponse,

        /// <summary>
        /// The response was not streamed, so its parts have no times.
        /// </summary>
        EndpointDidNotStream,

        /// <summary>
        /// The provider did not state it.
        /// </summary>
        NotReportedByProvider,

        /// <summary>
        /// The harness did not state it.
        /// </summary>
        NotReportedByHarness,

        /// <summary>
        /// The HTTP transport given by the host does not report it.
        /// </summary>
        NotReportedByTransport,

        /// <summary>
        /// The subject does not measure its requests.
        /// </summary>
        NotMeasuredBySubject,

        /// <summary>
        /// The request used an open connection.
        /// </summary>
        ConnectionReused,

        /// <summary>
        /// No price was configured.
        /// </summary>
        NoPrice,

        /// <summary>
        /// This computer does not provide it.
        /// </summary>
        NotAvailableOnPlatform,

        /// <summary>
        /// Capture of content is turned off.
        /// </summary>
        CaptureDisabled,

        /// <summary>
        /// The capture level does not include it.
        /// </summary>
        CaptureLevel,

        /// <summary>
        /// The transcript setting does not keep content for this trial.
        /// </summary>
        NotRetained,

        /// <summary>
        /// The value equals the one on the request record.
        /// </summary>
        OnRequest,

        /// <summary>
        /// Storage could not keep up, so the content was dropped.
        /// </summary>
        Dropped,

        /// <summary>
        /// It was removed on request.
        /// </summary>
        Redacted
    }
}
