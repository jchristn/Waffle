namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Validates a task pack on the runner. Needs a correlationId. Sent by the server.
    /// </summary>
    public class RunnerPackValidateRequest : RunnerMessage
    {
        private RunnerPackRef _Pack = new RunnerPackRef();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.PackValidate; }
        }

        /// <summary>
        /// The pack.
        /// </summary>
        [JsonRequired]
        public RunnerPackRef Pack
        {
            get { return _Pack; }
            set { _Pack = RunnerGuard.NotNull(value); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            Pack.Validate();
            RunnerGuard.Required(CorrelationId, "correlationId");
        }
    }
}
