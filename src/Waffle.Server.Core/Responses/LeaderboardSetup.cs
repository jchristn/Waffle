namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What was measured, and how. A score belongs to this build of a model under these settings, not to its name.
    /// </summary>
    public class LeaderboardSetup
    {
        private string? _Hardware = null;
        private int? _ContextTokens = null;
        private int _Trials = 0;
        private int? _MaxContextTokens = null;
        private int? _MaxToolIterations = null;
        private double? _Temperature = null;
        private double? _TopP = null;
        private int? _MaxTokens = null;
        private Dictionary<string, string> _SuiteVersions = new Dictionary<string, string>();

        /// <summary>
        /// What the model ran on: hardware or a service. Speeds on different hardware say little about the models. Null when it is not known.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// How the weights of the model were made smaller, such as <c>Q4_K_M</c>. Null when the endpoint does not tell.
        /// </summary>
        public string? Quantization { get; set; }

        /// <summary>
        /// Number of parameters of the model as the endpoint writes it, such as <c>30.5B</c>. Null when it does not tell.
        /// </summary>
        public string? ParameterSize { get; set; }

        /// <summary>
        /// Context window that the endpoint gives the model, in tokens. Null when it does not tell.
        /// </summary>
        public int? ContextTokens
        {
            get { return _ContextTokens; }
            set { _ContextTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials of each case.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Seed of the cases. Null when it is not known. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Largest context of a case, in tokens. Null when it is not known.
        /// </summary>
        public int? MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Most rounds of tool calls in a turn. Null when it is not known.
        /// </summary>
        public int? MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Sampling temperature. Null for the default of the endpoint.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = value == null || !System.Double.IsFinite(value.Value) ? null : value; }
        }

        /// <summary>
        /// Nucleus sampling. Null for the default of the endpoint.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = value == null || !System.Double.IsFinite(value.Value) ? null : value; }
        }

        /// <summary>
        /// Limit on the tokens of a reply. Null for the default of the endpoint.
        /// </summary>
        public int? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Reasoning effort that was asked for. Null for the default of the model.
        /// </summary>
        public string? ReasoningEffort { get; set; }

        /// <summary>
        /// Suite id to its version. Empty when the versions are not known.
        /// </summary>
        public Dictionary<string, string> SuiteVersions
        {
            get { return _SuiteVersions; }
            set { _SuiteVersions = value ?? new Dictionary<string, string>(); }
        }
    }
}
