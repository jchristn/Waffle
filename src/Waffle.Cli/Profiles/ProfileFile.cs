namespace Waffle.Cli.Profiles
{
    using System.Collections.Generic;
    using Waffle.Subjects;

    /// <summary>
    /// The profiles.json document: saved subjects by name.
    /// </summary>
    public class ProfileFile
    {
        /// <summary>
        /// Format version.
        /// </summary>
        public int SchemaVersion { get; set; } = 1;

        /// <summary>
        /// Profiles by name.
        /// </summary>
        public Dictionary<string, SubjectSpec> Profiles { get; set; } = new Dictionary<string, SubjectSpec>();
    }
}
