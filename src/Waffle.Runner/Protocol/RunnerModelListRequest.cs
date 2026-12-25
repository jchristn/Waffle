namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Lists the models of an API endpoint. Needs a correlationId. Sent by the server.
    /// </summary>
    public class RunnerModelListRequest : RunnerMessage
    {
        private RunnerSubject _Subject = new RunnerSubject();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.ModelList; }
        }

        /// <summary>
        /// The endpoint to ask.
        /// </summary>
        [JsonRequired]
        public RunnerSubject Subject
        {
            get { return _Subject; }
            set { _Subject = RunnerGuard.NotNull(value); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            Subject.Validate();
            RunnerGuard.Required(CorrelationId, "correlationId");
            if (Subject.Access != RunnerAccessEnum.Api) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "Only API endpoints can list models.");
        }
    }
}
