namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cli.Commands;
    using Waffle.Configuration;
    using Waffle.Performance;

    /// <summary>
    /// Options of the perf command and their mapping to run settings. Ranges come from the setting catalog. Thread safe
    /// (stateless).
    /// </summary>
    public static class PerfOptions
    {
        private static readonly string[] _SubjectOptions = new string[]
        {
            "--profile", "--model", "--access", "--provider", "--endpoint", "--api-key-env", "--api-key", "--auth", "--auth-header", "--header", "--header-env",
            "--command", "--command-arg", "--command-input", "--command-output", "--command-output-path", "--timeout"
        };

        // Option name, then setting name.
        private static readonly KeyValuePair<string, string>[] _Settings = new KeyValuePair<string, string>[]
        {
            new KeyValuePair<string, string>("--repetitions", "repetitions"),
            new KeyValuePair<string, string>("--warmup", "warmupIterations"),
            new KeyValuePair<string, string>("--input-tokens", "inputTokens"),
            new KeyValuePair<string, string>("--output-tokens", "outputTokens"),
            new KeyValuePair<string, string>("--concurrency-levels", "concurrencyLevels"),
            new KeyValuePair<string, string>("--streaming", "streaming"),
            new KeyValuePair<string, string>("--max-context", "maxContextTokens"),
            new KeyValuePair<string, string>("--temperature", "temperature"),
            new KeyValuePair<string, string>("--top-p", "topP"),
            new KeyValuePair<string, string>("--reasoning-effort", "reasoningEffort"),
            new KeyValuePair<string, string>("--first-output-timeout", "firstOutputTimeoutSeconds"),
            new KeyValuePair<string, string>("--idle-timeout", "idleTimeoutSeconds"),
            new KeyValuePair<string, string>("--step-timeout", "stepTimeoutSeconds"),
            new KeyValuePair<string, string>("--rpm", "requestsPerMinute"),
            new KeyValuePair<string, string>("--pause", "pauseBetweenTrialsMs"),
            new KeyValuePair<string, string>("--max-retries", "maxRetries"),
            new KeyValuePair<string, string>("--max-requests", "limits.maxRequests"),
            new KeyValuePair<string, string>("--max-tokens-total", "limits.maxTokens"),
            new KeyValuePair<string, string>("--max-cost-usd", "limits.maxCostUsd")
        };

        /// <summary>
        /// The option table.
        /// </summary>
        /// <returns>New definitions.</returns>
        public static List<OptionDefinition> All()
        {
            List<OptionDefinition> list = OptionTables.Subject().Where(o => _SubjectOptions.Contains(o.Name, StringComparer.Ordinal)).ToList();
            // A harness runs whole agent episodes, so single requests cannot be timed through it.
            OptionDefinition access = list.First(o => o.Name == "--access");
            access.Allowed = new List<string> { "api", "command" };
            list.Add(OptionDefinition.Str("--probes", "<list>", "Comma-separated probes: " + String.Join(", ", PerformanceProbes.All) + ".", "all but cached", null, true));
            list.Add(OptionDefinition.Str("--run-profile", "<file>", "Run profile (JSON) with settings for the performance step and its probes."));
            foreach (KeyValuePair<string, string> s in _Settings) list.Add(Define(s.Key, Descriptor(s.Value)));
            list.Add(OptionDefinition.Num("--seed", OptionKindEnum.Int, "<n>", "Seed of the prompts. Give one only to repeat the exact prompts.", 0, Int32.MaxValue, "random, recorded"));
            list.Add(OptionDefinition.Num("--price-input", OptionKindEnum.Decimal, "<usd per MTok>", "Input price, enables cost estimates.", 0, null, "none"));
            list.Add(OptionDefinition.Num("--price-output", OptionKindEnum.Decimal, "<usd per MTok>", "Output price, enables cost estimates.", 0, null, "none"));
            list.Add(OptionDefinition.Str("--format", "<fmt>", "Format printed to stdout.", "text", new List<string> { "text", "json" }));
            list.Add(OptionDefinition.Str("--output", "<file>", "Also write the JSON result to a file."));
            list.Add(OptionDefinition.Flag("--redact-endpoint", "Hide the endpoint host in the result."));
            list.Add(OptionDefinition.Flag("--dry-run", "Print the workloads and the request and token estimate, then exit."));
            list.Add(OptionDefinition.Flag("--quiet", "No progress on stderr."));
            list.AddRange(OptionTables.Tracing(""));
            return list;
        }

        /// <summary>
        /// The run settings given on the command line.
        /// </summary>
        /// <param name="a">Parsed arguments. Not null.</param>
        /// <returns>Settings; null for each one that was not given.</returns>
        /// <exception cref="CliUsageException">A value is invalid.</exception>
        public static RunSettings ToSettings(ParsedArguments a)
        {
            ArgumentNullException.ThrowIfNull(a);
            RunSettings ret = new RunSettings();
            foreach (KeyValuePair<string, string> s in _Settings)
            {
                if (!a.Has(s.Key)) continue;
                RunSettingDescriptor d = Descriptor(s.Value);
                try
                {
                    d.Set(ret, Value(a, s.Key, d));
                }
                catch (ArgumentException e)
                {
                    throw new CliUsageException("Option " + s.Key + ": " + CliText.WithoutParameterName(e));
                }
            }
            return ret;
        }

        /// <summary>
        /// The probes given on the command line.
        /// </summary>
        /// <param name="a">Parsed arguments. Not null.</param>
        /// <returns>Probe names, or null when none were given.</returns>
        /// <exception cref="CliUsageException">A probe is not known.</exception>
        public static List<string>? ToProbes(ParsedArguments a)
        {
            ArgumentNullException.ThrowIfNull(a);
            if (!a.Has("--probes")) return null;
            List<string> ret = a.GetStrings("--probes").SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Distinct(StringComparer.Ordinal).ToList();
            if (ret.Count < 1) throw new CliUsageException("--probes needs at least one probe.");
            foreach (string p in ret)
                if (!PerformanceProbes.IsKnown(p)) throw new CliUsageException("Unknown probe '" + p + "'. Probes: " + String.Join(", ", PerformanceProbes.All) + ".");
            return ret;
        }

        private static object Value(ParsedArguments a, string option, RunSettingDescriptor d)
        {
            // Both limits hold large counts; every other integer setting is an int.
            if (d.Name == "limits.maxCostUsd") return a.GetDecimal(option)!.Value;
            if (d.Name.StartsWith("limits.", StringComparison.Ordinal)) return a.GetLong(option)!.Value;
            switch (d.Type)
            {
                case SettingValueTypeEnum.Integer: return a.GetInt(option)!.Value;
                case SettingValueTypeEnum.Number: return a.GetDouble(option)!.Value;
                case SettingValueTypeEnum.IntegerList: return Numbers(option, a.GetString(option)!);
                default: return a.GetString(option)!;
            }
        }

        private static List<int> Numbers(string option, string text)
        {
            List<int> ret = new List<int>();
            foreach (string part in text.Split(',', StringSplitOptions.TrimEntries))
            {
                int n;
                if (!Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out n))
                    throw new CliUsageException("Option " + option + " needs whole numbers separated by commas, got '" + text + "'.");
                ret.Add(n);
            }
            return ret;
        }

        private static OptionDefinition Define(string option, RunSettingDescriptor d)
        {
            string standard = d.Name == "streaming" ? "auto" : d.DefaultText ?? (d.Name.StartsWith("limits.", StringComparison.Ordinal) || d.Name.EndsWith("TimeoutSeconds", StringComparison.Ordinal) || d.Name == "requestsPerMinute" ? "none" : "provider default");
            string help = d.Description;
            if (d.Name == "repetitions" || d.Name == "warmupIterations") help += " Each simultaneous client sends this many.";
            switch (d.Type)
            {
                case SettingValueTypeEnum.Integer:
                    OptionKindEnum kind = d.Name.StartsWith("limits.", StringComparison.Ordinal) ? OptionKindEnum.Long : OptionKindEnum.Int;
                    string unit = d.Unit == "seconds" ? "<s>" : d.Unit == "ms" || d.Unit == "tokens" ? "<" + d.Unit + ">" : "<n>";
                    return OptionDefinition.Num(option, kind, unit, help, d.Minimum, d.Maximum, standard);
                case SettingValueTypeEnum.Number:
                    return OptionDefinition.Num(option, d.Name == "limits.maxCostUsd" ? OptionKindEnum.Decimal : OptionKindEnum.Double, "<x>", help, d.Minimum, d.Maximum, standard);
                case SettingValueTypeEnum.IntegerList:
                    return OptionDefinition.Str(option, "<n,n,...>", help + " Each from " + d.Minimum!.Value.ToString(CultureInfo.InvariantCulture) + " to " + d.Maximum!.Value.ToString(CultureInfo.InvariantCulture) + ".", standard);
                default:
                    return OptionDefinition.Str(option, "<value>", help, standard, d.AllowedValues.Count > 0 ? d.AllowedValues.ToList() : null);
            }
        }

        private static RunSettingDescriptor Descriptor(string setting)
        {
            return RunSettingCatalog.Find(setting) ?? throw new InvalidOperationException("Unknown setting " + setting + ".");
        }
    }
}
