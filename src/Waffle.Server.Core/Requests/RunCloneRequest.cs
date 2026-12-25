namespace Waffle.Server.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Start a run again.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunCloneRequest
    {
        private string? _Name = null;
        private string? _SubjectId = null;
        private string? _IdempotencyKey = null;

        /// <summary>
        /// Display name of the new run.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Different subject.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 64); }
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
