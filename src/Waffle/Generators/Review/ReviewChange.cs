namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A change to review: the request, the files and the defects seeded into them.
    /// </summary>
    public class ReviewChange
    {
        private ReviewLanguageEnum _Language = ReviewLanguageEnum.Python;
        private string _Id = "";
        private string _Request = "";
        private List<ReviewFile> _Files = new List<ReviewFile>();
        private List<ReviewSeed> _Seeds = new List<ReviewSeed>();

        /// <summary>
        /// Id of the task or tasks the change does, joined by "+". Never null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Language of the code.
        /// </summary>
        public ReviewLanguageEnum Language
        {
            get { return _Language; }
            set { _Language = Guard.Known(value); }
        }

        /// <summary>
        /// What the change was asked to do. Never null.
        /// </summary>
        public string Request
        {
            get { return _Request; }
            set { _Request = value ?? ""; }
        }

        /// <summary>
        /// Changed files. Never null.
        /// </summary>
        public List<ReviewFile> Files
        {
            get { return _Files; }
            set { _Files = value ?? new List<ReviewFile>(); }
        }

        /// <summary>
        /// Seeded defects; empty for a clean change. Never null.
        /// </summary>
        public List<ReviewSeed> Seeds
        {
            get { return _Seeds; }
            set { _Seeds = value ?? new List<ReviewSeed>(); }
        }

        /// <summary>
        /// The diff of every file.
        /// </summary>
        /// <returns>Unified diff.</returns>
        public string Diff()
        {
            return String.Concat(Files.Select(f => f.Diff()));
        }
    }
}
