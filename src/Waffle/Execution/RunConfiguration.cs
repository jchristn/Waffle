namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// The settings of one run, resolved for every selected template from the built-in defaults, the run profile and the
    /// request. Planning, running, reporting and hashing all read from here, so they cannot disagree.
    /// </summary>
    internal sealed class RunConfiguration
    {
        private readonly EvaluationRequest _Request;
        private readonly RunProfile _Profile;
        private readonly RunSettings _RequestBehavior;
        private readonly RunSettings _RequestJudging;
        private readonly Dictionary<string, TemplateSettings> _Templates = new Dictionary<string, TemplateSettings>(StringComparer.Ordinal);
        private readonly Dictionary<string, RunSettings> _Dimensions = new Dictionary<string, RunSettings>(StringComparer.Ordinal);
        private readonly Dictionary<string, RunSettings> _SubDimensions = new Dictionary<string, RunSettings>(StringComparer.Ordinal);
        private readonly SortedSet<string> _MissingJudges = new SortedSet<string>(StringComparer.Ordinal);

        internal RunSettings Behavior { get; }

        internal RunSettings Judging { get; }

        internal Selection Selection { get; }

        internal IJudge? Judge { get; }

        internal List<IJudge> Judges { get; } = new List<IJudge>();

        internal Dictionary<string, IJudge> NamedJudges { get; } = new Dictionary<string, IJudge>(StringComparer.Ordinal);

        internal List<ResolvedSettingInfo> Rows { get; } = new List<ResolvedSettingInfo>();

        internal MessageLog Warnings { get; } = new MessageLog();

        internal RunProfile Profile
        {
            get { return _Profile; }
        }

        internal bool JudgeConfigured
        {
            get { return Judges.Count > 0; }
        }

        internal double? JudgeKappa
        {
            get { return Judges.Count == 0 || Judges.Any(j => j.Info.Kappa == null) ? null : Judges.Min(j => j.Info.Kappa); }
        }

        internal RunConfiguration(EvaluationRequest request, LoadedSuites loaded, bool requireJudges)
        {
            _Request = Guard.NotNull(request, nameof(request));
            ArgumentNullException.ThrowIfNull(loaded);
            _Profile = request.Profile ?? new RunProfile { Name = "none" };
            Check(loaded);
            _RequestBehavior = request.ExplicitSettings(RunStepEnum.Behavior);
            _RequestJudging = request.ExplicitSettings(RunStepEnum.Judging);

            ResolvedSettings behavior = RunProfileResolver.Resolve(_Profile, _RequestBehavior, RunStepEnum.Behavior, null);
            ResolvedSettings judging = RunProfileResolver.Resolve(_Profile, _RequestJudging, RunStepEnum.Judging, null);
            Behavior = behavior.Values;
            Judging = judging.Values;
            Judge = JudgeOf(Judging);

            IEnumerable<string> items = request.DimensionsGiven || _Profile.Selection == null || _Profile.Selection.Count < 1 ? request.Dimensions : _Profile.Selection;
            Selection selected = WaffleEvaluator.Select(loaded, items);
            HashSet<string> wanted = new HashSet<string>(selected.Templates, StringComparer.Ordinal);
            // A note about the phrases of a suite that the run does not use would only distract.
            HashSet<string> unused = new HashSet<string>(loaded.Suites.Where(s => !s.Suite.Templates.Any(t => wanted.Contains(t.Id))).Select(s => s.Suite.Id), StringComparer.Ordinal);
            foreach (ReportMessage message in loaded.Messages.Where(m => m.Code != ReportMessageCodes.SuitePhrasesAdded || !unused.Contains(m.Parameters["suite"]))) MessageLog.Add(Warnings, message);
            List<ResolvedSettingInfo> judgingRows = new List<ResolvedSettingInfo>();
            Rows.AddRange(ResolvedSettingTable.StepRows(RunStepEnum.Behavior, behavior));
            judgingRows.AddRange(ResolvedSettingTable.StepRows(RunStepEnum.Judging, judging));
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (LoadedSuite suite in loaded.Suites.OrderBy(s => DimensionCatalog.IndexOf(s.Suite.Dimension)).ThenBy(s => s.Path, StringComparer.Ordinal))
            {
                foreach (CaseTemplate t in suite.Suite.Templates.Where(x => wanted.Contains(x.Id)))
                {
                    List<SettingScopeRef> scopes = RunProfileResolver.CaseScopes(suite.Suite.Dimension, t.SubDimension, t.Id);
                    ResolvedSettings b = Narrow(RunStepEnum.Behavior, behavior, scopes, seen, Rows);
                    ResolvedSettings j = Narrow(RunStepEnum.Judging, judging, scopes, seen, judgingRows);
                    IJudge? judge = b.Values.Enabled == false ? null : JudgeOf(j.Values);
                    bool configured = judge != null || (j.Values.Enabled != false && j.Values.Judge != null);
                    if (judge != null && !Judges.Contains(judge)) Judges.Add(judge);
                    if (judge != null && j.Values.Judge != null) NamedJudges[j.Values.Judge] = judge;
                    _Templates[t.Id] = new TemplateSettings(t.Id, suite.Suite.Dimension, t.SubDimension, b.Values, j.Values, judge, configured);
                }
            }
            if (_MissingJudges.Count > 0)
            {
                ReportMessage message = ReportMessages.JudgesMissing(String.Join(", ", _MissingJudges));
                if (requireJudges) throw new WaffleConfigurationException(message.Text);
                MessageLog.Add(Warnings, message);
            }
            if (Judges.Count == 0 && Judge != null) Judges.Add(Judge);
            if (Judges.Count > 0) Rows.AddRange(judgingRows);

            Selection = new Selection
            {
                Requested = selected.Requested,
                SubDimensions = selected.SubDimensions,
                Templates = selected.Templates.Where(t => _Templates[t].Enabled).ToList(),
                Dimensions = selected.Dimensions.Where(d => _Templates.Values.Any(t => t.Dimension == d && t.Enabled)).ToList()
            };
            // A run that only measures or only runs task packs has no cases on purpose.
            if (Selection.Templates.Count < 1 && !(Behavior.Enabled == false && (Runs(RunStepEnum.Performance) || Runs(RunStepEnum.Packs)))) MessageLog.Add(Warnings, ReportMessages.NothingEnabled());
            if (request.Subject != null && !request.Subject.Capabilities.Sampling) WarnSampling();
            WarnSeed();
            if (request.MaxCostUsd == null && Caps().Any(c => c.Limits.MaxCostUsd != null)) RequirePrices();
        }

        private bool Runs(RunStepEnum extra)
        {
            StepProfile? step;
            return _Profile.Steps.TryGetValue(extra, out step) && step != null && step.Settings.Enabled != false;
        }

        internal TemplateSettings For(string template)
        {
            ArgumentNullException.ThrowIfNull(template);
            TemplateSettings? ret;
            return _Templates.TryGetValue(template, out ret) ? ret
                : new TemplateSettings(template, "", "", Behavior, Judging, Judge, Judge != null);
        }

        internal int MinCases(string dimension)
        {
            RunSettings? s;
            return (_Dimensions.TryGetValue(dimension, out s) ? s.MinCases : Behavior.MinCases) ?? 60;
        }

        internal int MinCasesPerSubDimension(string subDimension)
        {
            RunSettings? s;
            return (_SubDimensions.TryGetValue(subDimension, out s) ? s.MinCasesPerSubDimension : Behavior.MinCasesPerSubDimension) ?? 0;
        }

        // A value of the request replaces both the run and the step limit; otherwise both apply.
        internal List<BudgetCap> Caps()
        {
            List<BudgetCap> ret = new List<BudgetCap>();
            RunLimits given = _RequestBehavior.Limits ?? new RunLimits();
            ret.Add(new BudgetCap("", new RunLimits { MaxTokens = given.MaxTokens, MaxCostUsd = given.MaxCostUsd, MaxRequests = given.MaxRequests, IncludeJudge = Behavior.Limits?.IncludeJudge }));
            StepProfile? step;
            _Profile.Steps.TryGetValue(RunStepEnum.Behavior, out step);
            bool? whole = _Profile.Defaults.Limits?.IncludeJudge;
            AddCap(ret, "run limit of the profile", "run", _Profile.Defaults.Limits, given, whole);
            AddCap(ret, "behavior limit of the profile", "behavior", step?.Settings.Limits, given, step?.Settings.Limits?.IncludeJudge ?? whole);
            return ret;
        }

        // The judges whose cost a limit should count and cannot, because their prices are not known.
        internal List<ReportMessage> UnpricedJudges(IEnumerable<Cases.CaseInstance> cases)
        {
            ArgumentNullException.ThrowIfNull(cases);
            List<ReportMessage> ret = new List<ReportMessage>();
            if (!Caps().Any(c => c.Limits.MaxCostUsd != null && c.CountsJudge)) return ret;
            foreach (IJudge judge in cases.Where(c => JudgeEstimate.Checks(c) > 0).Select(c => For(c.TemplateId).Judge).Where(j => j != null).Select(j => j!).Distinct())
                if (!JudgeEstimate.Priced(judge)) ret.Add(ReportMessages.JudgeUnpriced(judge.Info.Model));
            return ret;
        }

        internal string? Applicability(Cases.CaseInstance testCase, SubjectCapabilities? capabilities)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            TemplateSettings t = For(testCase.TemplateId);
            return CaseApplicability.Check(testCase, capabilities, t.ToolMode, t.JudgeConfigured, t.MaxContextTokens);
        }

        private static void AddCap(List<BudgetCap> caps, string label, string scope, RunLimits? limits, RunLimits given, bool? includeJudge)
        {
            if (limits == null) return;
            caps.Add(new BudgetCap(label, new RunLimits
            {
                MaxTokens = given.MaxTokens == null ? limits.MaxTokens : null,
                MaxCostUsd = given.MaxCostUsd == null ? limits.MaxCostUsd : null,
                MaxRequests = given.MaxRequests == null ? limits.MaxRequests : null,
                IncludeJudge = given.IncludeJudge ?? includeJudge
            }, scope));
        }

        private ResolvedSettings Narrow(RunStepEnum step, ResolvedSettings wider, List<SettingScopeRef> scopes, HashSet<string> seen, List<ResolvedSettingInfo> rows)
        {
            ResolvedSettings current = wider;
            for (int i = 0; i < scopes.Count; i++)
            {
                SettingScopeRef scope = scopes[i];
                RunSettings given = step == RunStepEnum.Behavior ? _RequestBehavior : _RequestJudging;
                ResolvedSettings next = RunProfileResolver.Resolve(_Profile, given, step, scopes.Take(i + 1).ToList());
                if (step == RunStepEnum.Behavior && scope.Scope == SettingScopeEnum.Dimension) _Dimensions[scope.Name] = next.Values;
                if (step == RunStepEnum.Behavior && scope.Scope == SettingScopeEnum.SubDimension) _SubDimensions[scope.Name] = next.Values;
                if (seen.Add(step + "|" + scope.Scope + "|" + scope.Name)) rows.AddRange(ResolvedSettingTable.ScopeRows(step, scope, current, next));
                current = next;
            }
            return current;
        }

        private IJudge? JudgeOf(RunSettings judging)
        {
            if (judging.Enabled == false) return null;
            if (judging.Judge == null) return _Request.Judge;
            IJudge? named;
            if (_Request.Judges.TryGetValue(judging.Judge, out named) && named != null) return named;
            _MissingJudges.Add(judging.Judge);
            return null;
        }

        private void RequirePrices()
        {
            if (_Request.Pricing.InputPerMillionTokens == null && _Request.Pricing.OutputPerMillionTokens == null)
                throw new WaffleConfigurationException("limits.maxCostUsd in the run profile needs prices (PricingSettings) to estimate cost.");
        }

        private void WarnSampling()
        {
            List<string> given = Rows.Where(r => r.Step == "behavior" && r.Value != null && r.Value != r.Replaces && (r.Setting == "temperature" || r.Setting == "topP"))
                .Select(r => r.Setting + " " + r.Value + " (" + r.Origin + ")").Distinct(StringComparer.Ordinal).ToList();
            if (given.Count > 0)
                MessageLog.Add(Warnings, ReportMessages.SamplingUnsupported(_Request.Subject!.Info.Model, String.Join(", ", given)));
        }

        private void WarnSeed()
        {
            if (_Request.Subject != null && !_Request.Subject.Capabilities.SamplingSeed && _Templates.Values.Any(t => t.Enabled && t.Behavior.SamplingSeed != null))
                MessageLog.Add(Warnings, ReportMessages.SeedUnsupported(_Request.Subject.Info.Model, false));
            foreach (string judge in _Templates.Values.Where(t => t.Enabled && t.Judging.SamplingSeed != null && t.Judge is SubjectJudge s && !s.HonorsSeed).Select(t => t.Judge!.Info.Model).Distinct(StringComparer.Ordinal))
                MessageLog.Add(Warnings, ReportMessages.SeedUnsupported(judge, true));
        }

        private void Check(LoadedSuites loaded)
        {
            if (_Request.Profile == null) return;
            List<string> problems = RunProfileJson.Validate(_Profile);
            HashSet<string> dimensions = new HashSet<string>(loaded.Suites.Select(s => s.Suite.Dimension), StringComparer.Ordinal);
            HashSet<string> subs = new HashSet<string>(loaded.Suites.SelectMany(s => s.Suite.Templates.Select(t => t.SubDimension)), StringComparer.Ordinal);
            HashSet<string> templates = new HashSet<string>(loaded.Suites.SelectMany(s => s.Suite.Templates.Select(t => t.Id)), StringComparer.Ordinal);
            foreach (RunStepEnum step in new[] { RunStepEnum.Behavior, RunStepEnum.Judging })
            {
                StepProfile? given;
                if (!_Profile.Steps.TryGetValue(step, out given) || given == null) continue;
                Unknown(given, step, SettingScopeEnum.Dimension, n => dimensions.Contains(n) || DimensionCatalog.Get(n) != null, problems);
                Unknown(given, step, SettingScopeEnum.SubDimension, n => subs.Contains(n), problems);
                Unknown(given, step, SettingScopeEnum.Template, n => templates.Contains(n), problems);
            }
            if (problems.Count > 0)
                throw new WaffleConfigurationException("The run profile '" + _Profile.Name + "' is invalid: " + String.Join("; ", problems));
        }

        private static void Unknown(StepProfile step, RunStepEnum name, SettingScopeEnum scope, Func<string, bool> known, List<string> problems)
        {
            Dictionary<string, RunSettings>? named;
            if (!step.Scopes.TryGetValue(scope, out named) || named == null) return;
            foreach (string key in named.Keys.Where(k => !known(k)).OrderBy(k => k, StringComparer.Ordinal))
                problems.Add("$.steps." + RunProfileResolver.StepName(name) + "." + RunProfileJson.ScopeProperty(name, scope) + "['" + key + "']: no loaded suite has this " + ResolvedSettingTable.ScopeName(scope));
        }
    }
}
