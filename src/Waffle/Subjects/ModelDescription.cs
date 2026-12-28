namespace Waffle.Subjects
{
    /// <summary>
    /// The build of a model that an endpoint serves. Two builds of one model can score differently.
    /// </summary>
    public class ModelDescription
    {
        private const int _MaxLength = 64;
        private string? _Quantization = null;
        private string? _ParameterSize = null;
        private int? _ContextTokens = null;
        private string? _WeightsDigest = null;

        /// <summary>
        /// How the weights were made smaller, for example <c>Q4_K_M</c>, or null when it is not known. Cut to 64 characters.
        /// </summary>
        public string? Quantization
        {
            get { return _Quantization; }
            set { _Quantization = Short(value); }
        }

        /// <summary>
        /// Number of parameters as the endpoint writes it, for example <c>30.5B</c>, or null when it is not known. Cut to 64 characters.
        /// </summary>
        public string? ParameterSize
        {
            get { return _ParameterSize; }
            set { _ParameterSize = Short(value); }
        }

        /// <summary>
        /// Context window that the endpoint gives the model, in tokens, or null when it is not known. Minimum 0.
        /// </summary>
        public int? ContextTokens
        {
            get { return _ContextTokens; }
            set { _ContextTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of the file with the weights in hexadecimal digits, or null when the server does not say it.
        /// </summary>
        public string? WeightsDigest
        {
            get { return _WeightsDigest; }
            set { _WeightsDigest = Short(value); }
        }

        private static string? Short(string? value)
        {
            string? text = value?.Trim();
            if (System.String.IsNullOrEmpty(text) || text == "unknown") return null;
            return text.Length > _MaxLength ? text.Substring(0, _MaxLength) : text;
        }
    }
}
