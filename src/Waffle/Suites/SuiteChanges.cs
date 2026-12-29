namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Changes of the tests of one built-in suite: a document that any suite source can hold beside its suite files. Each template
    /// takes the place of the built-in one with its id. A suite can have several documents, but each test may be changed once.
    /// </summary>
    public class SuiteChanges
    {
        /// <summary>
        /// The version of the format that this version of Waffle reads.
        /// </summary>
        public const int CurrentVersion = 1;

        private int _Changes = CurrentVersion;
        private string _Suite = "";
        private int _BaseVersion = 0;
        private List<CaseTemplate> _Templates = new List<CaseTemplate>();

        /// <summary>
        /// Version of the format. The field also tells a document with changes from a suite file. Currently 1.
        /// Minimum 0; lower values are raised to it.
        /// </summary>
        public int Changes
        {
            get { return _Changes; }
            set { _Changes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Id of the built-in suite. Null becomes empty.
        /// </summary>
        public string Suite
        {
            get { return _Suite; }
            set { _Suite = value ?? ""; }
        }

        /// <summary>
        /// Version of the suite that the changes were made for. Another version gives a warning. Must be at least 1.
        /// Minimum 0; lower values are raised to it.
        /// </summary>
        public int BaseVersion
        {
            get { return _BaseVersion; }
            set { _BaseVersion = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The changed templates, each complete. Null becomes empty; an entry must not be null.
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<CaseTemplate> Templates
        {
            get { return _Templates; }
            set { _Templates = value == null ? new List<CaseTemplate>() : Guard.NoNulls(value); }
        }
    }
}
