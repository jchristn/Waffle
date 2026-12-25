namespace Waffle.Execution
{
    using Waffle.Subjects;

    /// <summary>
    /// How the requests of one trial or one judge are sent: retries, time limits, streaming and the limits that apply before
    /// each attempt. Shared by every trial of a template.
    /// </summary>
    public class RequestPolicy
    {
        private int? _MaxRetries = null;
        private int? _RetryBaseDelayMs = null;
        private int? _AttemptTimeoutSeconds = null;
        private int? _FirstOutputTimeoutSeconds = null;
        private int? _IdleTimeoutSeconds = null;
        private StreamingModeEnum _Streaming = StreamingModeEnum.Off;

        /// <summary>
        /// Retries for transient errors, or null (the default) to use the sender's own number.
        /// Minimum 0, maximum 20.
        /// </summary>
        public int? MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Guard.Range(value, 0, 20); }
        }

        /// <summary>
        /// First retry delay in milliseconds, or null (the default) to use the sender's own.
        /// Minimum 0, maximum 60000.
        /// </summary>
        public int? RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = Guard.Range(value, 0, 60000); }
        }

        /// <summary>
        /// Longest one attempt may take, or null (the default) for the subject's own timeout.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest wait for the first output of a streamed response, or null (the default) for no limit.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest silence in a streamed response, or null (the default) for no limit.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Streaming. Default Off.
        /// </summary>
        public StreamingModeEnum Streaming
        {
            get { return _Streaming; }
            set { _Streaming = Guard.Defined(value); }
        }

        /// <summary>
        /// Keep request and response bodies in the exchange. Default false.
        /// </summary>
        public bool CaptureContent { get; set; } = false;

        /// <summary>
        /// Sampling values that replace the judge's own, or null. Not used for the subject.
        /// </summary>
        public SamplingSettings? JudgeSampling { get; set; }

        /// <summary>
        /// How this step is recorded, or null for the way the run is recorded.
        /// </summary>
        internal Waffle.Telemetry.TelemetryPolicy? Telemetry { get; set; }

        /// <summary>
        /// Rate limits and the shared limiter, or null (the default) for none.
        /// </summary>
        public RequestPacer? Pacer { get; set; }

        /// <summary>
        /// Copy the streaming mode, time limits and capture setting to a request.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        public void Apply(SubjectRequest request)
        {
            System.ArgumentNullException.ThrowIfNull(request);
            request.Streaming = Streaming;
            request.AttemptTimeoutSeconds = AttemptTimeoutSeconds;
            request.FirstOutputTimeoutSeconds = FirstOutputTimeoutSeconds;
            request.IdleTimeoutSeconds = IdleTimeoutSeconds;
            request.CaptureContent = CaptureContent;
        }
    }
}
