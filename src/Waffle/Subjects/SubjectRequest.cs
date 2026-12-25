namespace Waffle.Subjects
{
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Hosting;

    /// <summary>
    /// One request to a subject: the conversation so far and the tools on offer.
    /// </summary>
    public class SubjectRequest
    {
        private List<ChatMessage> _Messages = new List<ChatMessage>();
        private List<ToolDefinition> _Tools = new List<ToolDefinition>();
        private SamplingSettings _Sampling = new SamplingSettings();
        private StreamingModeEnum _Streaming = StreamingModeEnum.Off;
        private int? _AttemptTimeoutSeconds = null;
        private int? _FirstOutputTimeoutSeconds = null;
        private int? _IdleTimeoutSeconds = null;
        private string? _WorkingDirectory = null;

        /// <summary>
        /// System prompt, or null.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// Conversation so far, excluding the system prompt.
        /// Null becomes the default.
        /// </summary>
        public List<ChatMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = value ?? new List<ChatMessage>(); }
        }

        /// <summary>
        /// Tools on offer. Empty for text cases.
        /// Null becomes the default.
        /// </summary>
        public List<ToolDefinition> Tools
        {
            get { return _Tools; }
            set { _Tools = value ?? new List<ToolDefinition>(); }
        }

        /// <summary>
        /// Sampling settings.
        /// Null becomes the default.
        /// </summary>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = value ?? new SamplingSettings(); }
        }

        /// <summary>
        /// Whether to ask for a streamed response. Subjects that cannot stream ignore it.
        /// </summary>
        public StreamingModeEnum Streaming
        {
            get { return _Streaming; }
            set { _Streaming = Guard.Defined(value); }
        }

        /// <summary>
        /// Longest the request may take in seconds, or null for the subject's own timeout.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest wait for the first output of a streamed response in seconds, or null.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest silence after the first output of a streamed response in seconds, or null.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Where the request belongs, for the host's own subject, or null (the default) when nobody said. Never pass it on to the
        /// model or agent.
        /// </summary>
        public RequestContext? Context { get; set; }

        /// <summary>
        /// Whether to keep request and response bodies in SubjectResponse.Exchange.
        /// </summary>
        public bool CaptureContent { get; set; } = false;

        /// <summary>
        /// Folder that a subject which starts a process runs it in, or null (the default) for the current folder. Other
        /// subjects ignore it. Not empty when given.
        /// </summary>
        /// <exception cref="System.ArgumentException">Empty.</exception>
        public string? WorkingDirectory
        {
            get { return _WorkingDirectory; }
            set { _WorkingDirectory = value == null ? null : Guard.NotBlank(value); }
        }
    }
}
