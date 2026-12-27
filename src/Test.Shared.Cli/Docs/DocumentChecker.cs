namespace Test.Shared.Docs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;

    /// <summary>
    /// Finds statements of the documents that the repository and the <c>waffle</c> tool contradict.
    /// </summary>
    internal sealed class DocumentChecker
    {
        private const string _Repository = "https://github.com/jchristn/Waffle/";
        private const string _Raw = "https://raw.githubusercontent.com/jchristn/Waffle/main/";
        private static readonly Regex _Option = new Regex(@"(?<![\w=-])--[a-z][a-z0-9-]*", RegexOptions.CultureInvariant);
        private static readonly Regex _RepoPath = new Regex(@"^(?:\./)?((?:\.github|assets|baselines|dashboard|docker|docs|labels|packs|run-profiles|schemas|scripts|src|suites)/[\w./-]+)$", RegexOptions.CultureInvariant);
        // Commands whose first word after the name is an action.
        private static readonly string[] _WithActions = new string[] { "journal", "list", "trace", "judge", "profile", "pack", "run-profile", "runner", "benchmark" };
        // Options of other programs that the documents name on their own.
        private static readonly string[] _Foreign = new string[]
        {
            // docker/*.sh, scripts/*.sh and docker compose
            "--postgres", "--docker", "--no-model", "--push", "--local", "--profile", "--delete-settings",
            // agent programs
            "--standalone", "--auto", "--print", "--dangerously-skip-permissions", "--output-format", "--resume", "--session", "--session-id", "--model",
            "--permission-mode", "--continue", "--yolo", "--skip-trust", "--force", "--scope", "--allow-http",
            // The server and git
            "--settings", "--no-filters"
        };

        // Files that a command makes, and examples of a user's own files.
        private static readonly string[] _Made = new string[] { "docker/.env", "dashboard/dist", "dashboard/i18n-work", "src/pages.py" };

        private readonly string _Root;
        private readonly Dictionary<string, MarkdownDocument> _Documents;

        /// <summary>
        /// Commands that were compared, to prove that the search finds them.
        /// </summary>
        internal int Commands { get; private set; } = 0;

        /// <summary>
        /// Links that were compared.
        /// </summary>
        internal int Links { get; private set; } = 0;

        internal DocumentChecker(string root, IEnumerable<MarkdownDocument> documents)
        {
            ArgumentNullException.ThrowIfNull(root);
            ArgumentNullException.ThrowIfNull(documents);
            _Root = root;
            _Documents = documents.ToDictionary(d => d.Path, StringComparer.Ordinal);
        }

        /// <summary>
        /// Links that lead nowhere.
        /// </summary>
        /// <param name="document">Document.</param>
        /// <returns>Problems.</returns>
        internal List<string> BadLinks(MarkdownDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);
            List<string> ret = new List<string>();
            foreach (string link in document.Links)
            {
                string target = link;
                bool fromRoot = true;
                if (target.StartsWith(_Raw, StringComparison.OrdinalIgnoreCase)) target = target.Substring(_Raw.Length);
                else if (target.StartsWith(_Repository, StringComparison.OrdinalIgnoreCase))
                {
                    Match file = Regex.Match(target.Substring(_Repository.Length), "^(?:blob|tree|raw)/main/(.*)$");
                    if (!file.Success) continue;
                    target = file.Groups[1].Value;
                }
                else if (Regex.IsMatch(target, "^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase)) continue;
                else fromRoot = false;
                Links++;
                int hash = target.IndexOf('#', StringComparison.Ordinal);
                string anchor = hash < 0 ? "" : target.Substring(hash + 1);
                string path = Uri.UnescapeDataString(hash < 0 ? target : target.Substring(0, hash));
                string folder = fromRoot ? "" : Path.GetDirectoryName(document.Path) ?? "";
                string relative = path.Length < 1 ? document.Path : Path.GetRelativePath(_Root, Path.GetFullPath(Path.Combine(_Root, folder, path))).Replace('\\', '/');
                if (relative.StartsWith("..", StringComparison.Ordinal) || !(_Documents.ContainsKey(relative) || Exists(relative))) ret.Add(document.Path + ": the link " + link + " leads to nothing");
                else if (anchor.Length > 0 && relative.EndsWith(".md", StringComparison.Ordinal) && !Document(relative).Anchors.Contains(anchor)) ret.Add(document.Path + ": " + relative + " has no heading for " + link);
            }
            return ret;
        }

        /// <summary>
        /// Files named in code that are not in the repository.
        /// </summary>
        /// <param name="document">Document.</param>
        /// <returns>Problems.</returns>
        internal List<string> BadPaths(MarkdownDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);
            IEnumerable<string> words = document.InlineCode.Concat(document.ShellLines.SelectMany(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
            return words.Select(w => _RepoPath.Match(w.Trim('"', '\'', ',', ';'))).Where(m => m.Success).Select(m => m.Groups[1].Value.TrimEnd('/', '.')).Distinct()
                .Where(p => !p.Contains("/bin/", StringComparison.Ordinal) && !_Made.Any(m => p == m || p.StartsWith(m + "/", StringComparison.Ordinal)) && !Exists(p) && !(IsAboutDashboard(document) && Exists("dashboard/" + p))).Select(p => document.Path + ": there is no " + p).ToList();
        }

        /// <summary>
        /// <c>waffle</c> commands that the tool would refuse.
        /// </summary>
        /// <param name="document">Document.</param>
        /// <returns>Problems.</returns>
        internal List<string> BadCommands(MarkdownDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);
            List<string> ret = new List<string>();
            // Running text may name an option without its value, so only the lines of an example are parsed as a whole.
            AddProblems(document, document.ShellLines, true, ret);
            AddProblems(document, document.InlineCode, false, ret);
            return ret;
        }

        /// <summary>
        /// Options in running text that no command has.
        /// </summary>
        /// <param name="document">Document.</param>
        /// <returns>Problems.</returns>
        internal static List<string> BadOptions(MarkdownDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);
            HashSet<string> known = CommandRegistry.All().SelectMany(c => c.Options()).Select(o => o.Name).Concat(_Foreign).Append("--help").Append("--version").ToHashSet(StringComparer.Ordinal);
            return document.InlineCode.Where(c => c.StartsWith("--", StringComparison.Ordinal)).SelectMany(c => _Option.Matches(c).Select(m => m.Value)).Distinct().Where(o => !known.Contains(o)).Select(o => document.Path + ": no command has the option " + o).ToList();
        }

        /// <summary>
        /// Commands and options of the tool that no document names.
        /// </summary>
        /// <param name="documents">Documents.</param>
        /// <returns>Problems.</returns>
        internal static List<string> Undocumented(IEnumerable<MarkdownDocument> documents)
        {
            ArgumentNullException.ThrowIfNull(documents);
            HashSet<string> named = documents.SelectMany(d => d.InlineCode.Concat(d.ShellLines)).SelectMany(c => _Option.Matches(c).Select(m => m.Value)).ToHashSet(StringComparer.Ordinal);
            string code = String.Join("\n", documents.SelectMany(d => d.InlineCode.Concat(d.ShellLines)));
            List<string> ret = new List<string>();
            foreach (ICliCommand command in CommandRegistry.All())
            {
                if (!Regex.IsMatch(code, "waffle " + Regex.Escape(command.Name) + @"(?![\w-])")) ret.Add("waffle " + command.Name);
                foreach (OptionDefinition option in command.Options()) if (!named.Contains(option.Name)) ret.Add("waffle " + command.Name + " " + option.Name);
            }
            return ret;
        }

        /// <summary>
        /// Usage lines that name other options or values than the command accepts.
        /// </summary>
        /// <returns>Problems.</returns>
        internal static List<string> BadUsage()
        {
            List<string> ret = new List<string>();
            foreach (ICliCommand command in CommandRegistry.All())
            {
                List<OptionDefinition> options = command.Options();
                foreach (Match part in Regex.Matches(command.UsageLine, @"(--[a-z][a-z0-9-]*)(?: ([a-z]+(?:\|[a-z]+)+))?"))
                {
                    OptionDefinition? option = options.FirstOrDefault(o => o.Name == part.Groups[1].Value);
                    if (option == null) ret.Add(command.Name + ": no option " + part.Groups[1].Value);
                    else if (part.Groups[2].Success && (option.Allowed == null || String.Join("|", option.Allowed) != part.Groups[2].Value)) ret.Add(command.Name + ": " + part.Value + " but the option takes " + String.Join("|", option.Allowed ?? new List<string>()));
                }
            }
            return ret;
        }

        private static bool IsAboutDashboard(MarkdownDocument document)
        {
            return document.Path == "docs/DASHBOARD.md" || document.Path == "docs/I18N.md";
        }

        private void AddProblems(MarkdownDocument document, List<string> codes, bool complete, List<string> problems)
        {
            foreach (string line in codes.SelectMany(Invocations))
            {
                Commands++;
                string? problem = Problem(line, complete);
                if (problem != null) problems.Add(document.Path + ": waffle " + line + ": " + problem);
            }
        }

        private static IEnumerable<string> Invocations(string code)
        {
            foreach (string part in Regex.Split(code, @"\s(?:&&|;)\s|\s\|\s(?=(?:jq|tee|grep|sed|less)\b)|\s\d?>{1,2}\s"))
            {
                Match found = Regex.Match(part, @"^\s*(?:\$\s+)?(?:[A-Z_]+=\S*\s+)*(?:(?:\S*/)?(?:waffle|Waffle\.Cli)(?:\.exe)?\s+(\S.*)|dotnet run .*src/Waffle\.Cli\s.*?--\s+(.*))$");
                if (found.Success) yield return (found.Groups[2].Success ? found.Groups[2].Value : found.Groups[1].Value).Trim();
            }
        }

        private static string? Problem(string line, bool complete)
        {
            string name = line.Split(' ')[0];
            if (name.StartsWith('<') || name.StartsWith('[') || name == "--help" || name == "--version" || name == "help" || name.StartsWith("...", StringComparison.Ordinal)) return null;
            ICliCommand? command = CommandRegistry.Find(name);
            if (command == null) return "there is no such command";
            List<OptionDefinition> options = command.Options();
            foreach (Match option in _Option.Matches(line))
                if (option.Value != "--help" && !options.Any(o => o.Name == option.Value)) return "it has no option " + option.Value;
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 1 && _WithActions.Contains(name))
            {
                HashSet<string> actions = Regex.Matches(Regex.Replace(command.UsageLine, @"<[^>]*>|\[-[^\]]*\]", " "), "[a-z][a-z-]+").Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
                foreach (string action in words[1].Split(new string[] { "\\|", "|" }, StringSplitOptions.RemoveEmptyEntries))
                    if (Regex.IsMatch(action, "^[a-z][a-z-]*$") && !actions.Contains(action)) return "it has no action " + action;
            }
            // An example is copied, so it must have what the command cannot do without, also when a value is a placeholder.
            string? missing = complete ? Missing(name, words) : null;
            if (missing != null) return "it needs " + missing;
            // A line without placeholders must also have values that the tool accepts.
            if (!complete || Regex.IsMatch(line, @"[<\[|\\]|\.\.\.")) return null;
            try
            {
                ParsedArguments parsed = ArgumentParser.Parse(Words(line).Skip(1).ToList(), options, command.MaxPositionals);
                if (TakesModel(name, words) && !parsed.Has("--profile")) RunOptionsMapper.ToSubjectSpec(parsed, null, n => null);
                if (name == "run")
                {
                    RunOptionsMapper.PrevalidateDimensions(RunOptionsMapper.ToRequest(parsed, null, null).Dimensions);
                    RunOptionsMapper.ParseFailUnder(parsed.GetStrings("--fail-under"));
                }
                return null;
            }
            catch (CliUsageException e)
            {
                return e.Message;
            }
        }

        // Commands that build a subject from their options.
        private static bool TakesModel(string name, string[] words)
        {
            string action = words.Length > 1 ? words[1] : "";
            return name == "run" || name == "check" || name == "perf" || ((name == "pack" || name == "benchmark") && action == "run") || (name == "profile" && action == "save");
        }

        // The options that are missing, or null.
        private static string? Missing(string name, string[] words)
        {
            HashSet<string> given = words.Select(w => w.TrimStart('[').Split('=')[0]).ToHashSet(StringComparer.Ordinal);
            string action = words.Length > 1 ? words[1] : "";
            if (given.Contains("--help")) return null;
            if (TakesModel(name, words) && !given.Contains("--profile"))
            {
                if (words.Contains("harness") && !given.Contains("--harness")) return "--harness";
                return given.Contains("--model") || given.Contains("--command") ? null : "--model";
            }
            string[] needed = name == "judge" && action == "calibrate" ? new string[] { "--labels", "--judge-model" } : name == "compare" ? new string[] { "--baseline", "--candidate" }
                : name == "journal" && action == "delete" ? new string[] { "--older-than" } : Array.Empty<string>();
            return needed.FirstOrDefault(o => !given.Contains(o));
        }

        private static List<string> Words(string line)
        {
            return Regex.Matches(line, @"(?:[^\s""']|""[^""]*""|'[^']*')+").Select(m => Regex.Replace(m.Value, @"[""']", "")).ToList();
        }

        private MarkdownDocument Document(string path)
        {
            if (!_Documents.TryGetValue(path, out MarkdownDocument? ret)) _Documents[path] = ret = new MarkdownDocument(path, File.ReadAllText(Path.Combine(_Root, path)));
            return ret;
        }

        // Compares each part of the path by its exact name, because macOS and Windows accept another case and GitHub does not.
        private bool Exists(string relative)
        {
            string folder = _Root;
            foreach (string part in relative.Split('/').Where(p => p.Length > 0 && p != "."))
            {
                if (!Directory.Exists(folder)) return false;
                string? found = Directory.EnumerateFileSystemEntries(folder).FirstOrDefault(e => Path.GetFileName(e) == part);
                if (found == null) return false;
                folder = found;
            }
            return true;
        }
    }
}
