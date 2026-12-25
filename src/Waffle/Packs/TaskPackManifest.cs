namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The content of waffle-pack.json.
    /// </summary>
    public class TaskPackManifest
    {
        private string _Id = "";
        private string _Name = "";
        private int _Version = 1;
        private PackFixture _Fixture = new PackFixture();
        private Dictionary<string, string> _Environment = new Dictionary<string, string>(StringComparer.Ordinal);
        private List<PackTool> _Toolchain = new List<PackTool>();
        private PackChecks _Checks = new PackChecks();
        private List<string> _Verdicts = new List<string>();
        private List<PackTask> _Tasks = new List<PackTask>();

        /// <summary>
        /// Lowercase letters, digits and dashes. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotNull(value); }
        }

        /// <summary>
        /// Name for people. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotNull(value); }
        }

        /// <summary>
        /// Raise it when the fixture, a task or a grader changes. Default 1, minimum 1, maximum 1000000.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int Version
        {
            get { return _Version; }
            set { _Version = Guard.Range((int?)value, 1, 1000000)!.Value; }
        }

        /// <summary>
        /// Such as code or documentation, or null.
        /// </summary>
        public string? Domain { get; set; }

        /// <summary>
        /// What the pack is about, or null.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Files every task starts from. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public PackFixture Fixture
        {
            get { return _Fixture; }
            set { _Fixture = Guard.NotNull(value); }
        }

        /// <summary>
        /// Variables set for every command of the pack. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Environment
        {
            get { return _Environment; }
            set { _Environment = Guard.NotNull(value); }
        }

        /// <summary>
        /// Programs the pack needs. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackTool> Toolchain
        {
            get { return _Toolchain; }
            set { _Toolchain = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Commands that must succeed on the untouched fixture. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public PackChecks Checks
        {
            get { return _Checks; }
            set { _Checks = Guard.NotNull(value); }
        }

        /// <summary>
        /// Words a verdict may be, such as APPROVE and REJECT. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Verdicts
        {
            get { return _Verdicts; }
            set { _Verdicts = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Tasks, in order. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackTask> Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Guard.NoNulls(value); }
        }
    }
}
