namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Workspaces;

    /// <summary>
    /// Checks a manifest against the files of its pack: ids, names that refer to each other, and files that must exist.
    /// Fields that the reader already reported as missing are not reported again. Not thread safe; use one per pack.
    /// </summary>
    internal sealed class PackManifestValidator
    {
        private static readonly Regex _Id = new Regex("^[a-z0-9][a-z0-9-]{0,63}$", RegexOptions.CultureInvariant);
        private static readonly Regex _Word = new Regex("^[A-Za-z][A-Za-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);
        private readonly IReadOnlyDictionary<string, byte[]> _Files;
        private readonly List<PackProblem> _Problems;

        internal PackManifestValidator(IReadOnlyDictionary<string, byte[]> files, List<PackProblem> problems)
        {
            ArgumentNullException.ThrowIfNull(files);
            ArgumentNullException.ThrowIfNull(problems);
            _Files = files;
            _Problems = problems;
        }

        internal static bool IsName(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            return _Word.IsMatch(name);
        }

        internal void Check(TaskPackManifest m)
        {
            ArgumentNullException.ThrowIfNull(m);
            if (m.Id.Length > 0 && !_Id.IsMatch(m.Id)) Add("$.id", PackProblemCodes.IdInvalid, "must be 1 to 64 lowercase letters, digits and dashes");
            foreach (string name in m.Environment.Keys)
                if (name.Contains('=') || name.Any(Char.IsControl) || m.Environment[name].Contains('\0')) Add("$.environment." + name, PackProblemCodes.VariableInvalid, "is not a valid variable", "value", name);
            Folder(m.Fixture.Path, "$.fixture.path");

            HashSet<string> tools = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < m.Toolchain.Count; i++)
            {
                string path = "$.toolchain" + Index(i);
                if (m.Toolchain[i].Name.Length > 0 && !tools.Add(m.Toolchain[i].Name)) Add(path + ".name", PackProblemCodes.UsedTwice, "'" + m.Toolchain[i].Name + "' is used twice", "value", m.Toolchain[i].Name);
                Executable(m.Toolchain[i].Probe, path);
            }
            for (int i = 0; i < m.Checks.Build.Count; i++) Executable(m.Checks.Build[i], "$.checks.build" + Index(i));
            for (int i = 0; i < m.Checks.Test.Count; i++) Executable(m.Checks.Test[i], "$.checks.test" + Index(i));
            HashSet<string> verdicts = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < m.Verdicts.Count; i++)
            {
                if (!_Word.IsMatch(m.Verdicts[i])) Add("$.verdicts" + Index(i), PackProblemCodes.WordInvalid, "must be a word of letters, digits, dashes and underscores");
                else if (!verdicts.Add(PackVerdict.Normalize(m.Verdicts[i]))) Add("$.verdicts" + Index(i), PackProblemCodes.UsedTwice, "'" + m.Verdicts[i] + "' is given twice", "value", m.Verdicts[i]);
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < m.Tasks.Count; i++)
            {
                PackTask task = m.Tasks[i];
                string path = "$.tasks" + Index(i);
                if (task.Id.Length > 0)
                {
                    if (!_Id.IsMatch(task.Id)) Add(path + ".id", PackProblemCodes.IdInvalid, "must be 1 to 64 lowercase letters, digits and dashes");
                    else if (!ids.Add(task.Id)) Add(path + ".id", PackProblemCodes.UsedTwice, "'" + task.Id + "' is used twice", "value", task.Id);
                }
                for (int a = 0; a < task.Attachments.Count; a++) File(task.Attachments[a], path + ".attachments" + Index(a), true);
                if (task.Setup != null) Folder(task.Setup, path + ".setup");
                for (int t = 0; task.Toolchain != null && t < task.Toolchain.Count; t++)
                    if (!tools.Contains(task.Toolchain[t])) Add(path + ".toolchain" + Index(t), PackProblemCodes.ToolUnknown, "'" + task.Toolchain[t] + "' is not in the pack's toolchain", "value", task.Toolchain[t]);
                if (task.Reference?.Overlay != null) Folder(task.Reference.Overlay, path + ".reference.overlay");
                if (task.Reference?.Output != null) File(task.Reference.Output, path + ".reference.output", true);
                Grader(m, task, path + ".grader", verdicts);
            }
        }

        private void Grader(TaskPackManifest m, PackTask task, string path, HashSet<string> verdicts)
        {
            PackGrader g = task.Grader;
            for (int i = 0; i < g.Commands.Count; i++) Executable(g.Commands[i], path + ".commands" + Index(i));
            if (g.Overlay != null) Folder(g.Overlay, path + ".overlay");
            if (g.Rubric != null) File(g.Rubric, path + ".rubric", true);
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < g.Files.Count; i++)
            {
                string at = path + ".files" + Index(i);
                string? file = WorkspaceFile(g.Files[i].Path, at + ".path");
                if (file != null && !paths.Add(file)) Add(at + ".path", PackProblemCodes.UsedTwice, "'" + file + "' is listed twice", "value", file);
                if (g.Files[i].Expected.Length > 0) File(g.Files[i].Expected, at + ".expected", false);
            }
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < g.Mutants.Count; i++)
            {
                PackMutant mutant = g.Mutants[i];
                string at = path + ".mutants" + Index(i);
                if (mutant.Id.Length > 0 && !ids.Add(mutant.Id)) Add(at + ".id", PackProblemCodes.UsedTwice, "'" + mutant.Id + "' is used twice", "value", mutant.Id);
                string? file = WorkspaceFile(mutant.File, at + ".file");
                if (file == null || mutant.Find.Length < 1) continue;
                byte[]? content = StartingContent(m, task, file);
                if (content == null) Add(at + ".file", PackProblemCodes.ChangedFileMissing, "'" + file + "' is not in the fixture, the setup, the overlay or the reference", "value", file);
                else if (PackText.Find(content, mutant.Find) == null) Add(at + ".find", PackProblemCodes.TextMissing, "the text is not in " + file, "file", file);
            }
            ids.Clear();
            for (int i = 0; i < g.Seeded.Count; i++)
            {
                string at = path + ".seeded" + Index(i);
                if (g.Seeded[i].Id.Length > 0 && !ids.Add(g.Seeded[i].Id)) Add(at + ".id", PackProblemCodes.UsedTwice, "'" + g.Seeded[i].Id + "' is used twice", "value", g.Seeded[i].Id);
                for (int k = 0; k < g.Seeded[i].Keywords.Count; k++) if (String.IsNullOrWhiteSpace(g.Seeded[i].Keywords[k])) Add(at + ".keywords" + Index(k), PackProblemCodes.Blank, "must not be empty");
            }
            if (g.OutputSchemaName != null && !IsName(g.OutputSchemaName)) Add(path + ".outputSchemaName", PackProblemCodes.WordInvalid, "must be a word of letters, digits, dashes and underscores");
            if (g.Type != PackGraderTypeEnum.SeededSet) return;
            if (g.VerdictReader != null && !IsName(g.VerdictReader)) Add(path + ".verdictReader", PackProblemCodes.WordInvalid, "must be a word of letters, digits, dashes and underscores");
            if (g.Seeded.Count < 1 && g.ExpectedVerdicts.Count < 1) Add(path, PackProblemCodes.PassesAlways, "needs seeded items or expectedVerdicts, or every answer would pass");
            if (g.MinMatched > g.Seeded.Count) Add(path + ".minMatched", PackProblemCodes.TooManyNeeded, "is more than the number of seeded items", "max", g.Seeded.Count.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < g.FindingSections.Count; i++) if (String.IsNullOrWhiteSpace(g.FindingSections[i])) Add(path + ".findingSections" + Index(i), PackProblemCodes.Blank, "must not be empty");
            for (int i = 0; i < g.ExpectedVerdicts.Count; i++)
                if (!verdicts.Contains(PackVerdict.Normalize(g.ExpectedVerdicts[i]))) Add(path + ".expectedVerdicts" + Index(i), PackProblemCodes.VerdictUnknown, "'" + g.ExpectedVerdicts[i] + "' is not in the pack's verdicts", "value", g.ExpectedVerdicts[i]);
            if (!_Word.IsMatch(g.VerdictTag)) Add(path + ".verdictTag", PackProblemCodes.WordInvalid, "must be a word of letters, digits, dashes and underscores");
        }

        private byte[]? StartingContent(TaskPackManifest m, PackTask task, string file)
        {
            foreach (string? folder in new string?[] { task.Grader.Overlay, task.Setup, m.Fixture.Path, task.Reference?.Overlay })
            {
                byte[]? content;
                if (folder != null && WorkspacePath.Problem(folder) == null && _Files.TryGetValue(WorkspacePath.Normalize(folder) + "/" + file, out content)) return content;
            }
            return null;
        }

        private void Executable(PackCommand command, string path)
        {
            string exe = command.Executable;
            if (exe.Length < 1) return;
            if (Path.IsPathRooted(exe) || exe.Contains('/') || exe.Contains('\\') || exe.Contains(':') || exe.Any(Char.IsControl))
            {
                string? problem = WorkspacePath.Problem(exe);
                if (problem != null) Add(path + ".executable", PackProblemCodes.ProgramPath, "must be a program name or a path inside the workspace; it " + problem, "value", exe);
            }
            for (int i = 0; i < command.Arguments.Count; i++) if (command.Arguments[i].Contains('\0')) Add(path + ".arguments" + Index(i), PackProblemCodes.ZeroCharacter, "contains a zero character");
        }

        private string? WorkspaceFile(string value, string path)
        {
            if (value.Length < 1) return null;
            string? problem = WorkspacePath.Problem(value);
            if (problem == null) return WorkspacePath.Normalize(value);
            Add(path, PackProblemCodes.PathUnsafe, "'" + value + "' " + problem, "value", value);
            return null;
        }

        private void File(string value, string path, bool text)
        {
            string? file = WorkspaceFile(value, path);
            if (file == null) return;
            byte[]? content;
            if (!_Files.TryGetValue(file, out content))
            {
                Add(path, PackProblemCodes.FileMissing, "'" + value + "' is not a file in the pack", "value", value);
                return;
            }
            if (!text) return;
            try
            {
                new UTF8Encoding(false, true).GetCharCount(content);
            }
            catch (DecoderFallbackException)
            {
                Add(path, PackProblemCodes.FileNotText, "'" + value + "' is not UTF-8 text", "value", value);
            }
        }

        private void Folder(string value, string path)
        {
            string? folder = WorkspaceFile(value, path);
            if (folder != null && !_Files.Keys.Any(f => f.StartsWith(folder + "/", StringComparison.Ordinal))) Add(path, PackProblemCodes.FolderMissing, "'" + value + "' is not a folder with files in the pack", "value", value);
        }

        private static string Index(int i)
        {
            return "[" + i.ToString(CultureInfo.InvariantCulture) + "]";
        }

        private void Add(string path, string code, string message, params string[] parameters)
        {
            _Problems.Add(PackProblem.Of(path, code, message, parameters));
        }
    }
}
