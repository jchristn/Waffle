namespace Waffle.Judging
{
    using System;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Adds up what the judges of a plan would use, as if every answer were the reference. Not thread safe.
    /// </summary>
    internal sealed class JudgeEstimate
    {
        // Two short lines.
        private const long _VerdictTokens = 64;
        private long _Requests = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal _CostUsd = 0;
        private bool _Unpriced = false;

        /// <summary>
        /// Checks of a case that a judge decides.
        /// </summary>
        internal static long Checks(CaseInstance testCase)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            return testCase.Graders.Where(g => g.Type == "rubric").Sum(g => (long)g.Checks.Count);
        }

        internal static bool Priced(IJudge judge)
        {
            ArgumentNullException.ThrowIfNull(judge);
            return judge.Pricing != null && (judge.Pricing.InputPerMillionTokens != null || judge.Pricing.OutputPerMillionTokens != null);
        }

        internal void Add(CaseInstance testCase, TemplateSettings template)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(template);
            long checks = Checks(testCase);
            if (template.Judge == null || checks < 1) return;
            // The judge reads the conversation and the answer, which is about what the case holds.
            long read = RequestGateway.EstimateTokens(JudgePrompts.System) + RequestGateway.EstimateTokens(JudgePrompts.Build(new JudgeRequest()));
            foreach (SessionScript session in testCase.Sessions)
                foreach (TurnScript turn in session.Turns) read = Guard.Add(read, Guard.Add(RequestGateway.EstimateTokens(turn.User), RequestGateway.EstimateTokens(turn.Reference.Text)));
            long requests = checks * (template.Judging.Votes ?? 1) * template.Trials;
            long criteria = testCase.Graders.Where(g => g.Type == "rubric").SelectMany(g => g.Checks).Sum(k => RequestGateway.EstimateTokens(k.Criterion));
            long input = Guard.Add(requests * read, criteria * (template.Judging.Votes ?? 1) * template.Trials);
            long output = requests * _VerdictTokens;
            _Requests = Guard.Add(_Requests, requests);
            _InputTokens = Guard.Add(_InputTokens, input);
            _OutputTokens = Guard.Add(_OutputTokens, output);
            decimal? cost = RunBudget.Cost(input, output, template.Judge.Pricing?.InputPerMillionTokens, template.Judge.Pricing?.OutputPerMillionTokens);
            if (cost == null) _Unpriced = true;
            else _CostUsd = Guard.Add(_CostUsd, cost.Value);
        }

        internal void WriteTo(EvaluationPlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);
            plan.EstimatedJudgeRequests = _Requests;
            plan.EstimatedJudgeInputTokens = _InputTokens;
            plan.EstimatedJudgeOutputTokens = _OutputTokens;
            plan.EstimatedJudgeCostUsd = _Unpriced || _Requests < 1 ? null : _CostUsd;
        }
    }
}
