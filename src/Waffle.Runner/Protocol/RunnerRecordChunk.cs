namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A part of a record that is too large to send whole.
    /// </summary>
    public class RunnerRecordChunk : IRunnerValidated
    {
        private int _Index = 0;
        private int _Count = 1;
        private string _Content = "";

        /// <summary>
        /// Position of the part, from 0.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int Index
        {
            get { return _Index; }
            set { _Index = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Number of parts.
        /// Limits: 1 to 100000.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public int Count
        {
            get { return _Count; }
            set { _Count = RunnerGuard.Range(value, 1, 100000); }
        }

        /// <summary>
        /// Part of the base64 text. All parts joined are the gzip-compressed UTF-8 JSON of the record.
        /// Limits: 1 to 1400000 characters.
        /// </summary>
        [JsonRequired]
        public string Content
        {
            get { return _Content; }
            set { _Content = RunnerGuard.Text(value, 1400000); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Content, "content");
            if (Index >= Count) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "A chunk index must be below the chunk count.");
        }
    }
}
