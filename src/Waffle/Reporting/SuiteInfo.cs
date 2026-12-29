namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A suite used by a run.
    /// </summary>
    public class SuiteInfo
    {
        private string _Id = "";
        private int _Version = 0;
        private string _Sha256 = "";
        private string _Source = "embedded";
        private List<string>? _ChangedTests = null;
        private string? _ChangesHash = null;
        private List<string>? _ChangesSources = null;
        private string? _PhrasesHash = null;
        private List<string>? _PhrasesSources = null;

        /// <summary>
        /// Suite id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Suite version.
        /// </summary>
        public int Version
        {
            get { return _Version; }
            set { _Version = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of the normalized suite file and its fixtures. It covers the changes and the added phrases too.
        /// </summary>
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = value ?? ""; }
        }

        /// <summary>
        /// embedded or the folder it came from.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? "embedded"; }
        }

        /// <summary>
        /// Ids of the tests of a built-in suite that were changed, in ordinal order. Null (default) when none was; an empty list
        /// becomes null.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? ChangedTests
        {
            get { return _ChangedTests; }
            set { _ChangedTests = value == null || value.Count < 1 ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// SHA-256 of the changes, or null (default) when there are none. Blank becomes null. Results with another value must not be
        /// pooled or ranked together.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ChangesHash
        {
            get { return _ChangesHash; }
            set { _ChangesHash = String.IsNullOrWhiteSpace(value) ? null : value; }
        }

        /// <summary>
        /// Sources of the changes, for example a folder, so that a replay finds them. Null (default) when there are none; an empty
        /// list becomes null.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? ChangesSources
        {
            get { return _ChangesSources; }
            set { _ChangesSources = value == null || value.Count < 1 ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// SHA-256 of the entries that phrase lists of other sources added to lists which this built-in suite uses, or null (default)
        /// when there are none. Blank becomes null. Results with another value must not be pooled or ranked together.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PhrasesHash
        {
            get { return _PhrasesHash; }
            set { _PhrasesHash = String.IsNullOrWhiteSpace(value) ? null : value; }
        }

        /// <summary>
        /// Sources of these entries, for example a folder, so that a replay finds them. Null (default) when there are none; an empty
        /// list becomes null.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? PhrasesSources
        {
            get { return _PhrasesSources; }
            set { _PhrasesSources = value == null || value.Count < 1 ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// What must be equal for results of this suite to be pooled or ranked together: version, hash and, when there are
        /// any, the hashes of the changes and of the added phrases.
        /// </summary>
        /// <returns>Key.</returns>
        public string VersionKey()
        {
            return Version.ToString(CultureInfo.InvariantCulture) + " " + Sha256 + (ChangesHash == null ? "" : " " + ChangesHash) + (PhrasesHash == null ? "" : " phrases " + PhrasesHash);
        }
    }
}
