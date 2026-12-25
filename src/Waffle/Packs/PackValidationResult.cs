namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The result of validating a pack.
    /// </summary>
    public class PackValidationResult
    {
        private string _Pack = "";
        private string _ContentHash = "";
        private List<PackProblem> _Problems = new List<PackProblem>();
        private List<PackTaskValidation> _Tasks = new List<PackTaskValidation>();

        /// <summary>
        /// Pack id. Never null.
        /// </summary>
        public string Pack
        {
            get { return _Pack; }
            set { _Pack = value ?? ""; }
        }

        /// <summary>
        /// Hash of the pack. Never null.
        /// </summary>
        public string ContentHash
        {
            get { return _ContentHash; }
            set { _ContentHash = value ?? ""; }
        }

        /// <summary>
        /// Everything wrong with the pack. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackProblem> Problems
        {
            get { return _Problems; }
            set { _Problems = Guard.NoNulls(value); }
        }

        /// <summary>
        /// What each task did. Empty when the manifest is invalid. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackTaskValidation> Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Why the pack's own checks could not run, or null. That is not a problem of the pack.
        /// </summary>
        public string? ChecksCouldNotRun { get; set; }

        /// <summary>
        /// True when no problem was found. Tasks that could not run on this computer are not problems; see
        /// <see cref="Complete"/>.
        /// </summary>
        public bool Valid
        {
            get { return Problems.Count < 1; }
        }

        /// <summary>
        /// True when the checks could run and every task was tried with its untouched fixture and its reference.
        /// </summary>
        public bool Complete
        {
            get { return ChecksCouldNotRun == null && Tasks.Count > 0 && Tasks.TrueForAll(t => !t.Skipped && t.CouldNotRun == null && t.Baseline != null && t.Reference != null); }
        }
    }
}
