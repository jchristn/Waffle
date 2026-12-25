namespace Waffle.Cli.Profiles
{
    using System.Collections.Generic;
    using Waffle.Subjects;

    /// <summary>
    /// The profiles.json document: saved subjects by name.
    /// </summary>
    public class ProfileFile
    {
        private int _SchemaVersion = 1;
        private Dictionary<string, SubjectSpec> _Profiles = new Dictionary<string, SubjectSpec>();

        /// <summary>
        /// Format version.
        /// Minimum 1, maximum 1000. Default 1.
        /// </summary>
        public int SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = CliGuard.Range(value, 1, 1000); }
        }

        /// <summary>
        /// Profiles by name.
        /// Not null.
        /// </summary>
        public Dictionary<string, SubjectSpec> Profiles
        {
            get { return _Profiles; }
            set { _Profiles = CliGuard.NotNull(value); }
        }
    }
}
