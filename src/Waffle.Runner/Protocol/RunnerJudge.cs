namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// The model that grades judged checks. Only API endpoints can judge.
    /// </summary>
    public class RunnerJudge : IRunnerValidated
    {
        private RunnerSubject _Subject = new RunnerSubject();
        private string? _Family = null;
        private double? _Kappa = null;

        /// <summary>
        /// How the judge is reached.
        /// </summary>
        [JsonRequired]
        public RunnerSubject Subject
        {
            get { return _Subject; }
            set { _Subject = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Model family, or null to detect it.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Family
        {
            get { return _Family; }
            set { _Family = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Measured agreement with people, or null.
        /// Limits: -1 to 1.
        /// </summary>
        public double? Kappa
        {
            get { return _Kappa; }
            set { _Kappa = RunnerGuard.Range(value, -1, 1); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            Subject.Validate();
            if (Subject.Access != RunnerAccessEnum.Api) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "A judge must use an API endpoint.");
        }
    }
}
