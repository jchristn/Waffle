namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;

    /// <summary>
    /// A judge with the subject that answers for it.
    /// </summary>
    public sealed class RunJudge
    {
        /// <summary>
        /// Judge.
        /// </summary>
        public Judge Judge { get; }

        /// <summary>
        /// Subject of the judge.
        /// </summary>
        public Subject Subject { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="judge">Judge.</param>
        /// <param name="subject">Subject of the judge.</param>
        public RunJudge(Judge judge, Subject subject)
        {
            Judge = Require.NotNull(judge, nameof(judge));
            Subject = Require.NotNull(subject, nameof(subject));
        }

        /// <summary>
        /// Names of judges that the judging step of a profile refers to.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <returns>Names or ids, each once.</returns>
        public static List<string> Names(RunProfile? profile)
        {
            if (profile == null) return new List<string>();
            List<string?> names = new List<string?> { profile.Defaults.Judge };
            if (profile.Steps.TryGetValue(RunStepEnum.Judging, out StepProfile? step) && step != null)
            {
                names.Add(step.Settings.Judge);
                names.AddRange(step.Scopes.Values.SelectMany(s => s.Values).Select(s => s.Judge));
            }
            return names.Where(n => !String.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Find the judges a profile refers to, by id or by name.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Judges by the name in the profile. A name without an active judge is left out.</returns>
        public static async Task<Dictionary<string, RunJudge>> FindAsync(IDatabase database, string tenantId, RunProfile? profile, CancellationToken token = default)
        {
            Require.NotNull(database, nameof(database));
            TenantScope scope = TenantScope.For(Require.NotBlank(tenantId, nameof(tenantId)));
            Dictionary<string, RunJudge> ret = new Dictionary<string, RunJudge>(StringComparer.Ordinal);
            foreach (string name in Names(profile))
            {
                Judge? judge = await database.Judges.ReadAsync(scope, name, token).ConfigureAwait(false)
                    ?? (await database.Judges.EnumerateAsync(scope, new JudgeFilter { Search = name, MaxResults = EnumerationQuery.MaxPageSize }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault(j => j.Name == name);
                if (judge == null || !judge.Active) continue;
                Subject? subject = await database.Subjects.ReadAsync(scope, judge.SubjectId, token).ConfigureAwait(false);
                if (subject != null) ret[name] = new RunJudge(judge, subject);
            }
            return ret;
        }
    }
}
