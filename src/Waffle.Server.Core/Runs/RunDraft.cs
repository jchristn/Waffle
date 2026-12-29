namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;

    /// <summary>
    /// A start request with everything it refers to.
    /// </summary>
    internal sealed class RunDraft
    {
        private Dictionary<string, RunJudge> _NamedJudges = new Dictionary<string, RunJudge>();
        private List<string> _Selection = new List<string>();
        private RunTests _Tests = new RunTests();
        private List<Pack> _Packs = new List<Pack>();
        private Dictionary<string, string> _Names = new Dictionary<string, string>();
        private List<PackOutline> _Outlines = new List<PackOutline>();

        internal RunRequest Request { get; }

        internal Subject Subject { get; }

        internal Judge? Judge { get; init; }

        internal Subject? JudgeSubject { get; init; }

        /// <summary>
        /// Judges the profile refers to.
        /// Not null.
        /// </summary>
        internal Dictionary<string, RunJudge> NamedJudges
        {
            get { return _NamedJudges; }
            init { _NamedJudges = Require.NotNull(value); }
        }

        internal RunProfile? Profile { get; init; }

        internal RunSettings? Settings { get; init; }

        internal List<string> Selection
        {
            get { return _Selection; }
            init { _Selection = Require.NoNulls(value); }
        }

        /// <summary>
        /// Own suites and changed tests, as the run will keep them.
        /// </summary>
        internal RunTests Tests
        {
            get { return _Tests; }
            init { _Tests = Require.NotNull(value); }
        }

        internal List<Pack> Packs
        {
            get { return _Packs; }
            init { _Packs = Require.NoNulls(value); }
        }

        /// <summary>
        /// The tasks of the packs, in the same order.
        /// </summary>
        internal List<PackOutline> Outlines
        {
            get { return _Outlines; }
            init { _Outlines = Require.NoNulls(value); }
        }

        /// <summary>
        /// Names of the records the request names, by id.
        /// </summary>
        internal Dictionary<string, string> Names
        {
            get { return _Names; }
            init { _Names = Require.NoNulls(value); }
        }

        internal RunWork Work { get; }

        internal RunDraft(RunRequest request, Subject subject, RunWork work)
        {
            Request = Require.NotNull(request, nameof(request));
            Subject = Require.NotNull(subject, nameof(subject));
            Work = Require.NotNull(work, nameof(work));
        }
    }
}
