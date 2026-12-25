namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Sends one small request to a model. Needs a correlationId. Sent by the server.
    /// </summary>
    public class RunnerSubjectTestRequest : RunnerMessage
    {
        private RunnerSubject _Subject = new RunnerSubject();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.SubjectTest; }
        }

        /// <summary>
        /// The model to try.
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
        }
    }
}
