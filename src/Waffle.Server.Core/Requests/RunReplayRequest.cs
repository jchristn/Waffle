namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Repeat judging over stored transcripts.
    /// </summary>
    public class RunReplayRequest
    {
        private string? _JudgeId = null;
        private string? _Name = null;
        private string? _IdempotencyKey = null;

        /// <summary>
        /// Judge. Required.
        /// </summary>
        public string? JudgeId
        {
            get { return _JudgeId; }
            set { _JudgeId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Display name of the new run.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// As in <c>RunRequest</c>.
        /// </summary>
        public string? IdempotencyKey
        {
            get { return _IdempotencyKey; }
            set { _IdempotencyKey = Require.MaxLength(value, 128); }
        }
    }
}
