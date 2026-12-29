namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Catalog;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Subjects.Harness;
    using Waffle.Suites;

    /// <summary>
    /// waffle list dimensions | cases | harnesses.
    /// </summary>
    public class ListCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "list"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "List dimensions (with sub-dimensions and presets), case templates, or harness adapters."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "list dimensions|cases|harnesses [--dimensions <list>] [--suite-dir <dir>]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.List();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (a.Positionals.Count != 1) throw new CliUsageException("list needs one of: dimensions, cases, harnesses.");
            switch (a.Positionals[0])
            {
                case "dimensions": return await DimensionsAsync(env, a, token).ConfigureAwait(false);
                case "cases": return await CasesAsync(env, a, token).ConfigureAwait(false);
                case "harnesses": return await HarnessesAsync(env).ConfigureAwait(false);
                default: throw new CliUsageException("Unknown list target '" + a.Positionals[0] + "'. Use dimensions, cases or harnesses.");
            }
        }

        private static EvaluationRequest SuiteRequest(CliEnvironment env, ParsedArguments a)
        {
            EvaluationRequest r = new EvaluationRequest();
            r.SuiteDirectories = a.GetStrings("--suite-dir").Select(d => env.ResolvePath(d)).ToList();
            return r;
        }

        private static async Task<int> DimensionsAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            LoadedSuites? suites = null;
            try
            {
                suites = await new WaffleEvaluator().LoadSuitesAsync(SuiteRequest(env, a), token).ConfigureAwait(false);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                await env.Stderr.WriteLineAsync("Warning: suites could not be loaded, sub-dimensions are not listed: " + e.Message).ConfigureAwait(false);
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Dimensions");
            foreach (Dimension d in DimensionCatalog.Dimensions)
            {
                List<CaseTemplate> templates = suites == null ? new List<CaseTemplate>() : suites.Suites.Where(s => s.Suite.Dimension == d.Id).SelectMany(s => s.Suite.Templates).ToList();
                string access = templates.Count > 0 ? "  [needs: " + String.Join(", ", templates.SelectMany(t => t.Requires.Count > 0 ? t.Requires : new List<string> { "text" }).Distinct().OrderBy(x => x, StringComparer.Ordinal)) + "]" : "";
                sb.AppendLine("  " + d.Id.PadRight(14) + d.Description + access);
                foreach (string sub in templates.Select(t => t.SubDimension).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                    sb.AppendLine("      " + sub);
            }
            sb.AppendLine();
            sb.AppendLine("Presets");
            foreach (string p in DimensionCatalog.PresetNames)
                sb.AppendLine("  " + p.PadRight(14) + String.Join(", ", DimensionCatalog.GetPreset(p) ?? new List<string>()));
            await env.Stdout.WriteAsync(sb.ToString()).ConfigureAwait(false);
            await env.Stdout.FlushAsync(token).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<int> CasesAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            LoadedSuites suites;
            try
            {
                suites = await new WaffleEvaluator().LoadSuitesAsync(SuiteRequest(env, a), token).ConfigureAwait(false);
            }
            catch (SuiteValidationException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }

            List<CaseTemplate> all = new List<CaseTemplate>();
            Dictionary<string, string> dim = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> sub = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (LoadedSuite s in suites.Suites)
            {
                foreach (CaseTemplate t in s.Suite.Templates)
                {
                    if (dim.ContainsKey(t.Id)) continue;
                    all.Add(t);
                    dim[t.Id] = s.Suite.Dimension;
                    sub[t.Id] = t.SubDimension;
                }
            }
            List<string> selection = a.GetStrings("--dimensions");
            if (selection.Count < 1) selection.Add("full");
            Selection sel;
            try
            {
                sel = SelectionParser.Parse(selection, all.Select(t => t.Id), dim, sub);
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException(e.Message);
            }

            List<CaseTemplate> rows = all.Where(t => sel.Templates.Contains(t.Id)).OrderBy(t => DimensionCatalog.IndexOf(dim[t.Id])).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
            List<string> graderTexts = rows.Select(t => t.Graders != null && t.Graders.Count > 0 ? String.Join(",", t.Graders.Select(g => g.Type).Distinct())
                : t.Generator != null && !t.CasesOnly ? "generated:" + t.Generator
                : t.Cases != null && t.Cases.Count > 0 ? String.Join(",", t.Cases.SelectMany(c => c.Graders).Select(g => g.Type).Distinct()) : "-").ToList();
            HashSet<string> changed = new HashSet<string>(suites.Suites.SelectMany(s => s.ChangedTests), StringComparer.Ordinal);
            int idWidth = Math.Max(8, rows.Count > 0 ? rows.Max(t => t.Id.Length) : 0) + 2;
            int graderWidth = Math.Max(6, graderTexts.Count > 0 ? graderTexts.Max(g => g.Length) : 0) + 2;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Template".PadRight(idWidth) + "Kind".PadRight(9) + "Grader".PadRight(graderWidth) + "Needs");
            for (int i = 0; i < rows.Count; i++)
            {
                CaseTemplate t = rows[i];
                string needs = t.Requires.Count > 0 ? String.Join(",", t.Requires) : "text";
                List<string> notes = Notes(t, changed.Contains(t.Id));
                if (notes.Count > 0) needs += "  (" + String.Join(", ", notes) + ")";
                sb.AppendLine(t.Id.PadRight(idWidth) + t.Kind.PadRight(9) + graderTexts[i].PadRight(graderWidth) + needs);
            }
            await env.Stdout.WriteAsync(sb.ToString()).ConfigureAwait(false);
            await env.Stdout.FlushAsync(token).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        // What sets a test apart from the usual. Empty for a test without own cases and changes.
        private static List<string> Notes(CaseTemplate t, bool changed)
        {
            List<string> ret = new List<string>();
            if (!t.IsEnabled) ret.Add("off");
            if (changed) ret.Add("changed");
            int own = t.Cases == null ? 0 : t.Cases.Count;
            if (own > 0) ret.Add(own + (own == 1 ? " own case" : " own cases") + (t.CasesOnly ? " only" : ""));
            int off = t.Cases == null ? 0 : t.Cases.Count(c => !c.IsEnabled);
            if (off > 0) ret.Add(off + " of them off");
            if (t.Without != null && t.Without.Count > 0) ret.Add(t.Without.Count + " left out");
            return ret;
        }

        private static async Task<int> HarnessesAsync(CliEnvironment env)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Harness".PadRight(14) + "Executable".PadRight(16) + "Resume  " + "Found");
            foreach (IHarnessAdapter h in HarnessAdapterRegistry.All)
            {
                string? path = HarnessLocator.FindOnPath(h.DefaultExecutable);
                sb.AppendLine(h.Name.PadRight(14) + h.DefaultExecutable.PadRight(16) + (h.SupportsResume ? "yes     " : "no      ") + (path ?? "not on PATH"));
            }
            await env.Stdout.WriteAsync(sb.ToString()).ConfigureAwait(false);
            await env.Stdout.FlushAsync().ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
