namespace Waffle.Generators.Code.Edits
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Generators.Text;
    using Waffle.Serialization;

    /// <summary>
    /// code.blocks: two files whose functions are nearly the same, and two or three exactly described changes. The answer
    /// is the changes in a required format: find and replace blocks with seeded markers, or a unified diff. Every line to
    /// change is in its file more than once. Known-flaw hint: that line alone as the text to find.
    /// </summary>
    public class CodeBlocksGenerator : ICaseGenerator
    {
        private static readonly string[] _Folders = new string[] { "shop", "billing", "library", "clinic", "depot", "garden", "museum", "harbor", "studio", "bakery" };
        private static readonly string[] _Files = new string[] { "live", "archive", "import", "export", "nightly", "backup", "staging", "partner", "mobile", "kiosk" };
        private static readonly string[] _Things = new string[] { "orders", "invoices", "customers", "tickets", "parcels", "visits", "rentals", "refunds", "members", "suppliers", "bookings", "payments" };
        private static readonly string[] _Signs = new string[] { "::", "%%", "&&", "!!", "~~", "^^", ";;" };
        private static readonly string[] _Words = new string[] { "QUARRY", "LANTERN", "HARBOR", "WILLOW", "COPPER", "MEADOW", "TIMBER", "SADDLE", "VELVET", "PEBBLE", "ORCHARD", "THIMBLE", "BEACON", "GRAVEL", "FALCON", "MUSTARD" };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeBlocks"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CodeLanguageEnum language = CodeText.PickLanguage(context.Random);
            bool diff = context.Variant % 2 == 1;
            bool write = context.Random.Next(2) == 1;
            string extension = language == CodeLanguageEnum.Python ? ".py" : ".js";
            string folder = context.Random.Pick(_Folders);
            List<string> paths = context.Random.Sample(_Files, 2).Select(f => folder + "/" + f + extension).OrderBy(p => p, StringComparer.Ordinal).ToList();
            List<int> numbers = new List<int> { context.Random.Range(2, 11) * 5, context.Random.Range(3, 12) * 10, context.Random.Range(2, 9) * 50 };
            List<string> things = context.Random.Sample(_Things, 4);
            Dictionary<string, List<string>> before = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            Dictionary<string, List<string>> after = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            List<FileEdit> edits = new List<FileEdit>();
            List<FileEdit> careless = new List<FileEdit>();
            List<string> wishes = new List<string>();
            int count = context.Random.Range(2, 3);
            List<int> kinds = context.Random.Shuffle(new int[] { 0, 1, 2 });
            // Both files change, and the same function is never changed twice.
            List<string> targets = context.Random.Sample(things, count);
            foreach (string path in paths)
            {
                List<string> lines = new List<string>();
                foreach (string thing in context.Random.Shuffle(things))
                {
                    if (lines.Count > 0) lines.AddRange(new string[] { "", "" }.Take(language == CodeLanguageEnum.Python ? 2 : 1));
                    lines.AddRange(Function(language, write, thing, numbers));
                }
                before[path] = lines;
                after[path] = new List<string>(lines);
            }
            for (int i = 0; i < count; i++)
            {
                string path = paths[i % 2];
                string function = CodeText.Identifier(language, (write ? "save_" : "load_") + targets[i]);
                Change(context, language, write, before[path], after[path], path, function, targets[i], kinds[i], numbers, edits, careless, wishes);
            }

            string[] words = context.Random.Sample(_Words, 3).ToArray();
            string sign = context.Random.Pick(_Signs);
            EditBlockFormat format = new EditBlockFormat(sign + " " + words[0], sign + " " + words[1], sign + " " + words[2]);
            StringBuilder sb = new StringBuilder();
            sb.Append("Change two ").Append(CodeText.LanguageName(language)).Append(" files. Many of their lines are the same, so take care that each change goes to the right place.\n");
            foreach (string path in paths) sb.Append('\n').Append(path).Append('\n').Append(CodeText.Fence(language, String.Join("\n", before[path]) + "\n")).Append('\n');
            sb.Append("\nChanges:\n");
            for (int i = 0; i < wishes.Count; i++) sb.Append(i + 1).Append(". ").Append(wishes[i]).Append('\n');
            sb.Append("Change nothing else.\n\n");
            if (diff)
            {
                sb.Append("Reply with one unified diff for both files: `--- a/<path>` and `+++ b/<path>` lines, then hunks that start with an `@@` line. ");
                sb.Append("Lines of context and removed lines must be copied exactly, and each hunk needs enough of them to fit exactly one place in the file. The line numbers in the `@@` lines are not graded.");
            }
            else
            {
                sb.Append("Reply with edit blocks in exactly this format, one or more per file:\n\n```\n").Append(format.Open).Append(" <path>\n<lines to find>\n").Append(format.Middle).Append("\n<lines to put in their place>\n").Append(format.Close).Append("\n```\n\n");
                sb.Append("The lines to find must be one or more whole lines, copied exactly with their indentation, and must be in the file exactly once. The blocks are applied in order. Write every marker on a line of its own.");
            }

            string reference = diff ? String.Concat(paths.Select(p => Diff(p, before[p], after[p]))) : format.Write(edits);
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "```\n" + reference + "```");
            c.Parameters["language"] = CodeText.FenceTag(language);
            c.Parameters["shape"] = (write ? "save" : "load") + "-" + (diff ? "diff" : "blocks");
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "format", diff ? "diff" : "blocks" },
                { "files", Json(before) },
                { "expected", Json(after) }
            };
            if (!diff)
            {
                args["open"] = format.Open;
                args["middle"] = format.Middle;
                args["close"] = format.Close;
            }
            CaseKit.Grader(c, "checker", CaseKit.Checker("edits", EditBlocksChecker.CheckerName, args));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "```\n" + (diff ? Careless(careless) : format.Write(careless)) + "```");
            return new List<CaseInstance> { c };
        }

        private static List<string> Function(CodeLanguageEnum language, bool write, string thing, List<int> numbers)
        {
            string name = CodeText.Identifier(language, (write ? "save_" : "load_") + thing);
            string a = CodeText.I(numbers[0]);
            string b = CodeText.I(numbers[1]);
            string c = CodeText.I(numbers[2]);
            if (language == CodeLanguageEnum.Python)
            {
                return write
                    ? new List<string> { "def " + name + "(client, rows):", "    batch = " + c, "    client.open(\"" + thing + "\")", "    for start in range(0, len(rows), batch):", "        client.send(rows[start:start + batch])", "        client.pause(ms=" + b + ")", "    client.flush(wait=" + a + ")", "    return len(rows)" }
                    : new List<string> { "def " + name + "(client):", "    options = {\"timeout\": " + a + "}", "    rows = client.fetch(\"" + thing + "\", options)", "    if len(rows) == 0:", "        return []", "    rows = drop_older(rows, days=" + b + ")", "    rows.sort(key=by_date)", "    return rows[:" + c + "]" };
            }
            return write
                ? new List<string> { "function " + name + "(client, rows) {", "  const batch = " + c + ";", "  client.open(\"" + thing + "\");", "  for (let start = 0; start < rows.length; start += batch) {", "    client.send(rows.slice(start, start + batch));", "    client.pause(" + b + ");", "  }", "  client.flush(" + a + ");", "  return rows.length;", "}" }
                : new List<string> { "function " + name + "(client) {", "  const options = { timeout: " + a + " };", "  let rows = client.fetch(\"" + thing + "\", options);", "  if (rows.length === 0) {", "    return [];", "  }", "  rows = dropOlder(rows, " + b + ");", "  rows.sort(byDate);", "  return rows.slice(0, " + c + ");", "}" };
        }

        private static void Change(GeneratorContext context, CodeLanguageEnum language, bool write, List<string> before, List<string> after, string path, string function, string thing, int kind, List<int> numbers, List<FileEdit> edits, List<FileEdit> careless, List<string> wishes)
        {
            bool python = language == CodeLanguageEnum.Python;
            string head = (python ? "def " : "function ") + function + "(";
            string where = "In `" + function + "` in `" + path + "`, ";
            int which = context.Random.Next(3);
            // The last line of the text to look for in each of the three places with a number.
            string[] marks = write
                ? new string[] { "client.flush(", "client.pause(", "batch = " }
                : new string[] { "timeout", python ? "drop_older(" : "dropOlder(", python ? "return rows[" : "return rows.slice(" };
            string mark = kind == 0 ? marks[which] : write ? "client.flush(" : python ? "rows.sort(" : "rows.sort(";
            int start = after.FindIndex(l => l.StartsWith(head, StringComparison.Ordinal));
            int line = after.FindIndex(start, l => l.Contains(mark, StringComparison.Ordinal));
            string old = after[line];
            string pad = old.Substring(0, old.Length - old.TrimStart().Length);
            List<string> now = new List<string>();
            if (kind == 0)
            {
                int number = numbers[which];
                int next = number + context.Random.Range(1, 9) * (which == 2 ? 50 : 5);
                now.Add(old.Replace(CodeText.I(number), CodeText.I(next), StringComparison.Ordinal));
                wishes.Add(where + "replace the number " + CodeText.I(number) + " in the line `" + old.Trim() + "` with " + CodeText.I(next) + ".");
            }
            else if (kind == 1)
            {
                string added = context.Random.Pick(new string[] { "audit", "notify", "record", "measure" }) + "(\"" + thing + "\", " + CodeText.I(context.Random.Range(2, 99)) + ")" + (python ? "" : ";");
                now.Add(pad + added);
                now.Add(old);
                wishes.Add(where + "add the line `" + added + "` directly before the line `" + old.Trim() + "`, with the same indentation as that line.");
            }
            else wishes.Add(where + "delete the line `" + old.Trim() + "`.");

            FileEdit edit = new FileEdit { Path = path };
            edit.Find.AddRange(after.GetRange(start, line - start + 1));
            edit.Replace.AddRange(after.GetRange(start, line - start));
            edit.Replace.AddRange(now);
            edits.Add(edit);
            FileEdit loose = new FileEdit { Path = path };
            loose.Find.Add(old);
            loose.Replace.AddRange(now);
            careless.Add(loose);
            if (before.Count(l => l == old) < 2) throw new InvalidOperationException("code.blocks: the line to change must be in the file more than once.");
            after.RemoveAt(line);
            after.InsertRange(line, now);
        }

        // The usual three lines of context are the same in several functions, so the context grows until every hunk fits
        // one place only, as the prompt asks.
        private static string Diff(string path, List<string> before, List<string> after)
        {
            for (int context = 3; ; context++)
            {
                string diff = UnifiedDiff.Write(path, before, after, context);
                if (context >= before.Count || UnifiedDiff.Read(diff.Split('\n')).Edits.All(e => EditBlocksChecker.Places(before, e.Find).Count == 1)) return diff;
            }
        }

        private static string Careless(List<FileEdit> edits)
        {
            StringBuilder sb = new StringBuilder();
            foreach (FileEdit e in edits.OrderBy(e => e.Path, StringComparer.Ordinal))
            {
                sb.Append("--- a/").Append(e.Path).Append("\n+++ b/").Append(e.Path).Append("\n@@ -1 +1 @@\n");
                foreach (string l in e.Find) sb.Append('-').Append(l).Append('\n');
                foreach (string l in e.Replace) sb.Append('+').Append(l).Append('\n');
            }
            return sb.ToString();
        }

        private static string Json(Dictionary<string, List<string>> files)
        {
            return JsonSerializer.Serialize(files.ToDictionary(f => f.Key, f => String.Join("\n", f.Value) + "\n", StringComparer.Ordinal), WaffleJsonContext.Default.DictionaryStringString);
        }
    }
}
