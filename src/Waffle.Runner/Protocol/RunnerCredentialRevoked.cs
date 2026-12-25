namespace Waffle.Runner.Protocol
{
    /// <summary>
    /// The credential is no longer valid. The server closes the link after it. The runner cancels its runs. Sent by
    /// the server.
    /// </summary>
    public class RunnerCredentialRevoked : RunnerMessage
    {
        private string? _Reason = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.CredentialRevoked; }
        }

        /// <summary>
        /// Why, for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Reason
        {
            get { return _Reason; }
            set { _Reason = RunnerGuard.Clip(value, 1024); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
        }
    }
}
