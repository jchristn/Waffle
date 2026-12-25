namespace Waffle.Subjects
{
    /// <summary>
    /// How a subject authenticates, without the secret.
    /// </summary>
    public class AuthInfo
    {
        private string _Mode = "none";

        /// <summary>
        /// bearer, header, query or none.
        /// </summary>
        public string Mode
        {
            get { return _Mode; }
            set { _Mode = value ?? "none"; }
        }

        /// <summary>
        /// Where the secret came from, for example env:OPENAI_API_KEY or literal. Never the value.
        /// </summary>
        public string? Source { get; set; }
    }
}
