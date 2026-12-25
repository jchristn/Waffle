namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A regular expression task for code.regex: the specification, a reference pattern, a too-loose pattern, and
    /// generators for strings that must and must not match.
    /// </summary>
    public class RegexSpec
    {
        private string _Family = "";
        private string _Description = "";
        private string _Reference = "";
        private string _Loose = "";
        private Func<string> _Positive = () => "";
        private List<Func<string>> _Negatives = new List<Func<string>>();

        /// <summary>
        /// Family id, for example orderId.
        /// </summary>
        public string Family
        {
            get { return _Family; }
            set { _Family = value ?? ""; }
        }

        /// <summary>
        /// What the pattern must match, as a phrase that completes "matches ...".
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }

        /// <summary>
        /// A pattern that meets the specification exactly.
        /// </summary>
        public string Reference
        {
            get { return _Reference; }
            set { _Reference = value ?? ""; }
        }

        /// <summary>
        /// A plausible pattern that matches every positive but also some negatives.
        /// </summary>
        public string Loose
        {
            get { return _Loose; }
            set { _Loose = value ?? ""; }
        }

        /// <summary>
        /// Draws a string that must match.
        /// </summary>
        public Func<string> Positive
        {
            get { return _Positive; }
            set { _Positive = value ?? (() => ""); }
        }

        /// <summary>
        /// One generator per kind of near miss; each draws a string that must not match.
        /// </summary>
        public List<Func<string>> Negatives
        {
            get { return _Negatives; }
            set { _Negatives = value ?? new List<Func<string>>(); }
        }
    }
}
