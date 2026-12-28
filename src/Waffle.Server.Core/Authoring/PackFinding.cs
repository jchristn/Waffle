namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Something that the answer must name.
    /// </summary>
    public class PackFinding
    {
        private string? _Id = null;
        private string? _Description = null;
        private List<string>? _Keywords = null;

        /// <summary>
        /// Name of the finding, unique in the task. At most 10,000 characters.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Value(value); }
        }

        /// <summary>
        /// What it is about. At most 1,000,000 characters.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = TestLimits.Text(value); }
        }

        /// <summary>
        /// Phrases of which one must appear. At most 1,000.
        /// </summary>
        public List<string>? Keywords
        {
            get { return _Keywords; }
            set { _Keywords = TestLimits.Texts(value, TestLimits.MaxText); }
        }
    }
}
