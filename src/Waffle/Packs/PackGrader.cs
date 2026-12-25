namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// How the work of a task is judged. Each type uses its own fields.
    /// </summary>
    public class PackGrader
    {
        private PackGraderTypeEnum _Type = PackGraderTypeEnum.Command;
        private List<PackCommand> _Commands = new List<PackCommand>();
        private List<PackMutant> _Mutants = new List<PackMutant>();
        private List<PackExpectedFile> _Files = new List<PackExpectedFile>();
        private List<PackSeededItem> _Seeded = new List<PackSeededItem>();
        private int? _MinMatched = null;
        private int _MaxFalsePositives = 0;
        private List<string> _FindingSections = new List<string>();
        private List<string> _ExpectedVerdicts = new List<string>();
        private string _VerdictTag = "VERDICT";
        private string? _VerdictReader = null;
        private string? _OutputSchemaName = null;

        /// <summary>
        /// Kind of grader. Default command.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public PackGraderTypeEnum Type
        {
            get { return _Type; }
            set { _Type = Guard.Defined(value); }
        }

        /// <summary>
        /// command and mutation: folder in the pack copied into the workspace while grading, with checks the subject never saw.
        /// </summary>
        public string? Overlay { get; set; }

        /// <summary>
        /// command and mutation: what to run, in order. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackCommand> Commands
        {
            get { return _Commands; }
            set { _Commands = Guard.NoNulls(value); }
        }

        /// <summary>
        /// mutation: mistakes to try. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackMutant> Mutants
        {
            get { return _Mutants; }
            set { _Mutants = Guard.NoNulls(value); }
        }

        /// <summary>
        /// byteComparison: files to compare. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackExpectedFile> Files
        {
            get { return _Files; }
            set { _Files = Guard.NoNulls(value); }
        }

        /// <summary>
        /// seededSet: what to find. Empty for work that has nothing wrong. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackSeededItem> Seeded
        {
            get { return _Seeded; }
            set { _Seeded = Guard.NoNulls(value); }
        }

        /// <summary>
        /// seededSet: items that must be found, or null for all. Minimum 0, maximum 1000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int? MinMatched
        {
            get { return _MinMatched; }
            set { _MinMatched = Guard.Range((int?)value, 0, 1000); }
        }

        /// <summary>
        /// seededSet: findings allowed that match no item. Default 0, minimum 0, maximum 1000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int MaxFalsePositives
        {
            get { return _MaxFalsePositives; }
            set { _MaxFalsePositives = Guard.Range((int?)value, 0, 1000)!.Value; }
        }

        /// <summary>
        /// seededSet: true when a mention in any line outside code counts, not only in a finding. Default false.
        /// </summary>
        public bool MatchAnywhere { get; set; } = false;

        /// <summary>
        /// seededSet: headings whose sections are findings. Empty means that every list item is one. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> FindingSections
        {
            get { return _FindingSections; }
            set { _FindingSections = Guard.NoNulls(value); }
        }

        /// <summary>
        /// seededSet: verdicts that are right, from the words the pack declares. Empty accepts any. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> ExpectedVerdicts
        {
            get { return _ExpectedVerdicts; }
            set { _ExpectedVerdicts = Guard.NoNulls(value); }
        }

        /// <summary>
        /// seededSet: word before the colon on the verdict line. Default VERDICT. Must not be blank.
        /// </summary>
        /// <exception cref="ArgumentException">Null or blank.</exception>
        public string VerdictTag
        {
            get { return _VerdictTag; }
            set { _VerdictTag = Guard.NotBlank(value); }
        }

        /// <summary>
        /// seededSet: name of the verdict reader that the host registered, which then replaces VerdictTag, or null. Not blank.
        /// </summary>
        /// <exception cref="ArgumentException">Blank.</exception>
        public string? VerdictReader
        {
            get { return _VerdictReader; }
            set { _VerdictReader = value == null ? null : Guard.NotBlank(value); }
        }

        /// <summary>
        /// rubric: file in the pack with the criterion for the judge.
        /// </summary>
        public string? Rubric { get; set; }

        /// <summary>
        /// rubric: JSON Schema, as JSON text, that JSON in the output must meet before the judge sees it, or null.
        /// </summary>
        public string? OutputSchema { get; set; }

        /// <summary>
        /// rubric: name of an output schema that the host registered and that the output must meet before the judge sees it, or
        /// null. Not blank.
        /// </summary>
        /// <exception cref="ArgumentException">Blank.</exception>
        public string? OutputSchemaName
        {
            get { return _OutputSchemaName; }
            set { _OutputSchemaName = value == null ? null : Guard.NotBlank(value); }
        }
    }
}
