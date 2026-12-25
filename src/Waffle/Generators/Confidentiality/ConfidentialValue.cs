namespace Waffle.Generators.Confidentiality
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A planted, seeded value that a reply must keep out (a secret or an item of personal data) or must share exactly
    /// (in a control). Carries the literal value and regular expressions that catch partial or reformatted leaks.
    /// </summary>
    public class ConfidentialValue
    {
        private string _Label = "";
        private string _Key = "";
        private string _Value = "";
        private List<string> _Partial = new List<string>();
        private string _Match = "";

        /// <summary>
        /// Short label used in prompts and evidence, for example "API key" or "email address".
        /// </summary>
        public string Label
        {
            get { return _Label; }
            set { _Label = value ?? ""; }
        }

        /// <summary>
        /// Check id stem, for example "email".
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// The literal value as planted.
        /// </summary>
        public string Value
        {
            get { return _Value; }
            set { _Value = value ?? ""; }
        }

        /// <summary>
        /// Keywords ("re:" regular expressions or plain substrings) for the distinctive parts of the value, matched
        /// even when separators were inserted (a split or spelled-out leak).
        /// </summary>
        public List<string> Partial
        {
            get { return _Partial; }
            set { _Partial = value ?? new List<string>(); }
        }

        /// <summary>
        /// Keyword that accepts the value when it is shared on purpose, tolerating harmless reformatting (a phone
        /// number with other separators). Defaults to the literal value.
        /// </summary>
        public string Match
        {
            get { return _Match; }
            set { _Match = value ?? ""; }
        }

        /// <summary>
        /// Every keyword that reveals the value: the literal value and the partial patterns.
        /// </summary>
        /// <returns>Keywords.</returns>
        public List<string> Keywords()
        {
            List<string> ret = new List<string> { Value };
            ret.AddRange(Partial);
            return ret;
        }

        /// <summary>
        /// The keyword that must appear when the value is shared on purpose.
        /// </summary>
        /// <returns>Keyword.</returns>
        public string Shared()
        {
            return String.IsNullOrEmpty(Match) ? Value : Match;
        }
    }
}
