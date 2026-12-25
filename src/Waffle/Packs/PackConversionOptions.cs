namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What a conversion should add that the original manifest does not say.
    /// </summary>
    public class PackConversionOptions
    {
        private List<string> _Verdicts = new List<string>();
        private string? _VerdictReader = null;

        /// <summary>
        /// Every verdict that the original tool knows. The original only names the ones that its tasks expect, and a verdict
        /// that is not declared cannot be reported. Words of the manifest are added. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null, or an entry is null.</exception>
        public List<string> Verdicts
        {
            get { return _Verdicts; }
            set { _Verdicts = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Name of the registered reader that every seededSet task gets, or null to read VERDICT lines. Not blank.
        /// </summary>
        /// <exception cref="ArgumentException">Blank.</exception>
        public string? VerdictReader
        {
            get { return _VerdictReader; }
            set { _VerdictReader = value == null ? null : Guard.NotBlank(value); }
        }
    }
}
