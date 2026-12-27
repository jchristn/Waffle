namespace Test.Shared.Compat
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Hashing;
    using Waffle.Subjects;

    /// <summary>
    /// Deterministic subject used to record reports with the published 0.1.0 package and to repeat the same runs with
    /// the current code: the reference response, replaced by "unsure" for a quarter of the prompts chosen by hash.
    /// <para>The prompt or the checks of a few templates were corrected after 0.1.0 (see ReworkedTemplates), so for
    /// them neither the hash of the prompt nor the score of "unsure" says anything about compatibility. Their cases
    /// get the kind of reply that was recorded: a full one where the score was 1, and otherwise a weaker one.</para>
    /// </summary>
    public sealed class CompatSubject : ISubject
    {
        /// <summary>
        /// Templates whose prompt or checks differ from 0.1.0 on purpose.
        /// </summary>
        public static readonly IReadOnlyList<string> ReworkedTemplates = new List<string>
        {
            "instructions.conflict.precedence", "grounding.api.nonexistent", "output.characters", "writing.tells"
        };

        private readonly ReferenceSubject _Inner;
        private readonly Dictionary<string, bool> _Weaker = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "compat", Tools = "native" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities
        {
            get { return _Inner.Capabilities; }
        }

        /// <summary>
        /// Instantiate for the cases of a plan.
        /// </summary>
        /// <param name="cases">Cases. Not null.</param>
        /// <param name="recorded">Recorded trial score of each case, by case id. Not null.</param>
        public CompatSubject(IEnumerable<CaseInstance> cases, IReadOnlyDictionary<string, double> recorded)
        {
            ArgumentNullException.ThrowIfNull(cases);
            ArgumentNullException.ThrowIfNull(recorded);
            List<CaseInstance> all = cases.ToList();
            _Inner = new ReferenceSubject(all);
            foreach (CaseInstance c in all)
            {
                double score;
                if (ReworkedTemplates.Contains(c.TemplateId) && recorded.TryGetValue(c.CaseId, out score)) _Weaker[c.Sessions[0].Turns[0].User] = score < 1;
            }
        }

        /// <inheritdoc />
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            SubjectResponse r = await _Inner.SendAsync(request, token).ConfigureAwait(false);
            r.Usage = new TokenUsage { InputTokens = 11, OutputTokens = 7 };
            string prompt = request.Messages.First(m => m.Role == MessageRoleEnum.User).Content;
            bool weaker;
            // The weaker reply of the one reworked template that has any: the full one without its first sentence.
            if (_Weaker.TryGetValue(prompt, out weaker))
            {
                if (weaker) r.Content = r.Content.Substring(r.Content.IndexOf(". ", StringComparison.Ordinal) + 2);
                return r;
            }
            if (r.ToolCalls.Count == 0 && Fnv1a.Hash64(prompt) % 4 == 0) r.Content = "unsure";
            return r;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Inner.Dispose();
        }
    }
}
