namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The result of converting a pack.
    /// </summary>
    public class PackConversionResult
    {
        private string _Directory = "";
        private List<PackUnmappedField> _Unmapped = new List<PackUnmappedField>();
        private List<PackProblem> _Problems = new List<PackProblem>();

        /// <summary>
        /// Folder of the new pack. Never null.
        /// </summary>
        public string Directory
        {
            get { return _Directory; }
            set { _Directory = value ?? ""; }
        }

        /// <summary>
        /// Fields that were left out. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackUnmappedField> Unmapped
        {
            get { return _Unmapped; }
            set { _Unmapped = Guard.NoNulls(value); }
        }

        /// <summary>
        /// What is still wrong with the new pack. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackProblem> Problems
        {
            get { return _Problems; }
            set { _Problems = Guard.NoNulls(value); }
        }
    }
}
