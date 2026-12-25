namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// What a recorder keeps and how it delivers it. The recorder copies the options, so later changes have no effect.
    /// </summary>
    public class TelemetryOptions
    {
        private TelemetryLevelEnum? _Level = null;
        private TranscriptRetentionEnum? _Transcripts = null;
        private List<string> _SecretValues = new List<string>();
        private PricingSettings _Pricing = new PricingSettings();
        private int _QueueCapacity = 100000;
        private long _MaxQueuedContentBytes = 67108864;
        private int _BatchSize = 256;
        private int _FlushIntervalMs = 1000;
        private long _MaxSpoolBytes = 536870912;
        private int _DrainTimeoutSeconds = 30;
        private int _SinkRetries = 3;
        private int _SinkRetryDelayMs = 200;
        private int _Part = 0;
        private TimeProvider _Clock = TimeProvider.System;

        /// <summary>
        /// Capture level. Default Standard.
        /// </summary>
        public TelemetryLevelEnum Level
        {
            get { return _Level ?? TelemetryLevelEnum.Standard; }
            set { _Level = Guard.Defined(value); }
        }

        /// <summary>
        /// Whether prompts, replies and other content are kept. False keeps none; sizes, hashes and timing remain. True keeps
        /// all of it, bodies included, at the Standard and Full levels. Null, the default, keeps everything at the Full level
        /// and follows Transcripts at the Standard level. The Summary level never keeps content.
        /// </summary>
        public bool? CaptureContent { get; set; } = null;

        /// <summary>
        /// The run's transcript setting. At the Standard level content is kept for all trials, for trials that did not pass or
        /// for none. Default Failed.
        /// </summary>
        public TranscriptRetentionEnum Transcripts
        {
            get { return _Transcripts ?? TranscriptRetentionEnum.Failed; }
            set { _Transcripts = Guard.Defined(value); }
        }

        /// <summary>
        /// Values that must never be recorded, such as API keys. Values shorter than four characters are ignored. Default empty.
        /// </summary>
        public List<string> SecretValues
        {
            get { return _SecretValues; }
            set { _SecretValues = Guard.NotNull(value); }
        }

        /// <summary>
        /// Whether endpoint hosts are left out. Default false.
        /// </summary>
        public bool RedactEndpoint { get; set; } = false;

        /// <summary>
        /// Prices for requests to the subject. Default none.
        /// </summary>
        public PricingSettings Pricing
        {
            get { return _Pricing; }
            set { _Pricing = Guard.NotNull(value); }
        }

        /// <summary>
        /// Records that may wait between the run and the background task. Records beyond it are lost. At most this many, and
        /// never more than 10000, then wait in memory for the sink; the others wait on disk. Default 100000, minimum 1,
        /// maximum 1000000.
        /// </summary>
        public int QueueCapacity
        {
            get { return _QueueCapacity; }
            set { _QueueCapacity = Guard.Setting(value, 1, 1000000); }
        }

        /// <summary>
        /// Content held in memory at each of those steps, in bytes. Default 67108864 (64 MB), minimum 0, maximum 17179869184.
        /// </summary>
        public long MaxQueuedContentBytes
        {
            get { return _MaxQueuedContentBytes; }
            set { _MaxQueuedContentBytes = Guard.Setting(value, 0, 17179869184)!.Value; }
        }

        /// <summary>
        /// Most records given to the sink at once. Default 256, minimum 1, maximum 10000.
        /// </summary>
        public int BatchSize
        {
            get { return _BatchSize; }
            set { _BatchSize = Guard.Setting(value, 1, 10000); }
        }

        /// <summary>
        /// Longest a record waits for others before it is given to the sink, in milliseconds. Default 1000, minimum 0, maximum
        /// 60000.
        /// </summary>
        public int FlushIntervalMs
        {
            get { return _FlushIntervalMs; }
            set { _FlushIntervalMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Largest size of the files that hold records while the sink is behind. Default 536870912 (512 MB), minimum 0, which
        /// turns them off, maximum 1099511627776.
        /// </summary>
        public long MaxSpoolBytes
        {
            get { return _MaxSpoolBytes; }
            set { _MaxSpoolBytes = Guard.Setting(value, 0, 1099511627776)!.Value; }
        }

        /// <summary>
        /// Folder for those files. Null, the default, uses the temporary folder.
        /// </summary>
        public string? SpoolDirectory { get; set; } = null;

        /// <summary>
        /// Longest the end of a run waits for the sink, in seconds. Default 30, minimum 0, maximum 3600.
        /// </summary>
        public int DrainTimeoutSeconds
        {
            get { return _DrainTimeoutSeconds; }
            set { _DrainTimeoutSeconds = Guard.Setting(value, 0, 3600); }
        }

        /// <summary>
        /// Times a failed delivery is repeated before its records are given up. Default 3, minimum 0, maximum 100.
        /// </summary>
        public int SinkRetries
        {
            get { return _SinkRetries; }
            set { _SinkRetries = Guard.Setting(value, 0, 100); }
        }

        /// <summary>
        /// Wait before a delivery is first repeated, in milliseconds. It doubles each time, up to 30 seconds. Default 200,
        /// minimum 0, maximum 30000.
        /// </summary>
        public int SinkRetryDelayMs
        {
            get { return _SinkRetryDelayMs; }
            set { _SinkRetryDelayMs = Guard.Setting(value, 0, 30000); }
        }

        /// <summary>
        /// 0 for a new run. A run that is resumed gives 1, 2 and so on, which keeps its new ids apart from those already
        /// written. Default 0, minimum 0, maximum 1000000.
        /// </summary>
        public int Part
        {
            get { return _Part; }
            set { _Part = Guard.Setting(value, 0, 1000000); }
        }

        /// <summary>
        /// Clock. Default the system clock. Tests replace it.
        /// </summary>
        public TimeProvider Clock
        {
            get { return _Clock; }
            set { _Clock = Guard.NotNull(value); }
        }

        /// <summary>
        /// Whether subjects should be asked for request and response bodies (SubjectRequest.CaptureContent).
        /// </summary>
        public bool WantsBodies
        {
            get { return CaptureContent != false && (Level == TelemetryLevelEnum.Full || (Level == TelemetryLevelEnum.Standard && CaptureContent == true)); }
        }

        internal TelemetryLevelEnum? GivenLevel
        {
            get { return _Level; }
        }

        internal TranscriptRetentionEnum? GivenTranscripts
        {
            get { return _Transcripts; }
        }

        internal TelemetryOptions Copy()
        {
            TelemetryOptions ret = (TelemetryOptions)MemberwiseClone();
            ret._SecretValues = new List<string>(_SecretValues);
            ret._Pricing = new PricingSettings { InputPerMillionTokens = _Pricing.InputPerMillionTokens, OutputPerMillionTokens = _Pricing.OutputPerMillionTokens };
            return ret;
        }
    }
}
