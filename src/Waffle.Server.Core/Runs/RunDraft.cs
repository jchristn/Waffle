namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Suites;

    /// <summary>
    /// A start request with everything it refers to.
    /// </summary>
    internal sealed class RunDraft
    {
        internal RunRequest Request { get; }

        internal Subject Subject { get; }

        internal Judge? Judge { get; init; }

        internal Subject? JudgeSubject { get; init; }

        /// <summary>
        /// Judges the profile refers to.
        /// </summary>
        internal Dictionary<string, RunJudge> NamedJudges { get; init; } = new Dictionary<string, RunJudge>();

        internal RunProfile? Profile { get; init; }

        internal RunSettings? Settings { get; init; }

        internal List<string> Selection { get; init; } = new List<string>();

        internal List<ISuiteSource> Suites { get; init; } = new List<ISuiteSource>();

        internal List<Pack> Packs { get; init; } = new List<Pack>();

        internal RunWork Work { get; }

        internal RunDraft(RunRequest request, Subject subject, RunWork work)
        {
            Request = Require.NotNull(request, nameof(request));
            Subject = Require.NotNull(subject, nameof(subject));
            Work = Require.NotNull(work, nameof(work));
        }
    }
}
