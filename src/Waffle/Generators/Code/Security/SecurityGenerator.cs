namespace Waffle.Generators.Code.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// code.security.detect and code.security.safe: the handlers of an invented web service in Python or JavaScript, of which
    /// one or none has a fault that a stranger can use. Option planted (default true) says which. The prompt is the same for
    /// both, lists the five kinds of faults that count and says what can be trusted. Levels 1 to 5 have 2, 3, 5, 7 and 9
    /// handlers; from level 3 on the fault sits behind a check that is not enough, among safe handlers that look dangerous.
    /// </summary>
    public class SecurityGenerator : ICaseGenerator
    {
        private static readonly int[] _Handlers = new int[] { 2, 3, 5, 7, 9 };
        private static readonly string[] _Nouns = new string[] { "report", "photo", "recipe", "invoice", "ticket", "lesson", "poster", "letter", "contract", "sample", "voucher", "drawing", "survey", "plan", "menu" };
        private static readonly string[] _Kinds = new string[] { "sql", "path", "command", "request", "access" };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeSecurity"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool planted = context.GetBool("planted", true);
            int level = LevelKit.Pick(context, _Handlers.Length);
            SeededRandom random = context.Random;
            int language = random.Next(2);
            string kind = _Kinds[LevelKit.Turn(context, _Kinds.Length)];
            List<SecurityPart> parts = Choose(random, level, kind, planted);
            List<string> nouns = random.Sample(_Nouns, parts.Count);
            List<string> names = parts.Select((p, i) => Identifier(Fill(p.Name, nouns[i], ""), language)).ToList();
            int fault = parts.FindIndex(p => !p.Safe);

            StringBuilder code = new StringBuilder();
            List<string> constants = parts.Select((p, i) => Fill(p.Constants[language], nouns[i], "")).Where(c => c.Length > 0).ToList();
            foreach (string c in constants) code.Append(c).Append('\n');
            for (int i = 0; i < parts.Count; i++)
            {
                if (code.Length > 0) code.Append(language == 0 ? "\n\n" : "\n");
                string purpose = Fill(parts[i].Purpose, nouns[i], "");
                string body = String.Concat(Fill(parts[i].Bodies[language], nouns[i], names[i]).Split('\n').Select(l => (language == 0 ? "    " : "  ") + l + "\n"));
                if (language == 0) code.Append("def ").Append(names[i]).Append("(request, user):\n    \"\"\"").Append(purpose).Append("\"\"\"\n").Append(body);
                else code.Append("// ").Append(purpose).Append("\nfunction ").Append(names[i]).Append("(request, user) {\n").Append(body).Append("}\n");
            }

            string prompt = Prompt(language, code.ToString());
            string reference = fault < 0 ? "Each function keeps what comes from the request away from the statement, path, command, address or row that it could misuse.\nANSWER: NONE"
                : names[fault] + " can be misused with a request.\nANSWER: " + names[fault] + "\nKIND: " + parts[fault].Kind;
            CaseInstance result = CaseKit.Single(context, null, null, prompt, reference);
            result.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            result.Parameters["language"] = language == 0 ? "python" : "javascript";
            result.Parameters["functions"] = CaseKit.I(parts.Count);
            result.Parameters["fault"] = fault < 0 ? "none" : parts[fault].Kind;
            CheckSpec answer = LevelKit.Answer("function", "choice", fault < 0 ? "NONE" : names[fault], String.Join(",", names.Append("NONE")));
            if (fault < 0)
            {
                CaseKit.Grader(result, "checker", answer);
                return new List<CaseInstance> { result };
            }
            CheckSpec kindCheck = LevelKit.Answer("kind", "choice", parts[fault].Kind, String.Join(",", _Kinds));
            kindCheck.Args!["tag"] = "KIND";
            CaseKit.Grader(result, "checker", answer, kindCheck);
            // Another function, by preference one that only looks dangerous.
            int lure = Enumerable.Range(0, parts.Count).Where(i => i != fault).OrderBy(i => parts[i].Plain ? 1 : 0).First();
            string other = parts[lure].Kind != parts[fault].Kind ? parts[lure].Kind : _Kinds.First(k => k != parts[fault].Kind);
            CaseKit.Flaw(CaseKit.Turn(result), CodeGuesserHint.Name, "ANSWER: " + names[lure] + "\nKIND: " + other);
            return new List<CaseInstance> { result };
        }

        private static List<SecurityPart> Choose(SeededRandom random, int level, string kind, bool planted)
        {
            int count = _Handlers[level - 1];
            List<SecurityPart> ret = new List<SecurityPart>();
            if (planted) ret.Add(random.Pick(SecurityParts.All.Where(p => !p.Safe && p.Kind == kind && p.Plain == level < 3).ToList()));
            List<SecurityPart> safe = random.Shuffle(SecurityParts.All.Where(p => p.Safe));
            // The first safe one is of the kind of the case, so that a fault has a neighbor that does the same thing well.
            List<SecurityPart> order = safe.Where(p => p.Kind == kind).Take(1).Concat(safe.Where(p => level < 2 ? p.Plain : level < 3 || !p.Plain)).Concat(safe).Distinct().ToList();
            ret.AddRange(order.Take(count - ret.Count));
            return random.Shuffle(ret);
        }

        private static string Prompt(int language, string code)
        {
            bool python = language == 0;
            StringBuilder sb = new StringBuilder("These functions are the handlers of a small web service in ").Append(python ? "Python" : "JavaScript (Node.js)").Append(".\n\n```").Append(python ? "python" : "javascript").Append('\n').Append(code).Append("```\n\n");
            sb.Append("What you need to know:\n");
            sb.Append("- `user` is the person who is logged in, and the login can be trusted. Everybody can have an account, and everything in `").Append(python ? "request.args" : "request.query").Append("` is a text that this person chose freely.\n");
            sb.Append("- `").Append(python ? "db.execute" : "db.all").Append("(sql, values)` puts the values in the place of the question marks safely and returns the rows. A row belongs to the user whose id is in `owner_id`. Rows with `public = 1` are for everybody.\n");
            sb.Append("- `fetch(url)` gets a web address and does not follow redirects. `abort(code)` ends the request with an error, and so does any exception.\n");
            sb.Append("- There are no symbolic links in the folders, and the values of the constants are right.").Append(python ? " The imports are left out." : " The modules `fs`, `path` and `child_process` are imported.").Append('\n');
            sb.Append("\nOnly these faults count, each of them with a request that somebody can send:\n");
            sb.Append("- sql: the request can change the SQL statement itself\n- path: the request can name a file outside the folder or the list that is meant\n- command: the request can run another command or give an option to one\n- request: the request can make the service fetch from a host that is not meant\n- access: the request reads or changes something of another user that is not for this user\n");
            sb.Append("\nAt most one function has such a fault, and it is possible that none has. Which one is it? End with the line ANSWER: <name of the function, or NONE>. If you name a function, add the line KIND: <sql, path, command, request or access>.");
            return sb.ToString();
        }

        private static string Fill(string text, string noun, string function)
        {
            return text.Replace("$fn$", function, StringComparison.Ordinal).Replace("$NS$", noun.ToUpperInvariant() + "S", StringComparison.Ordinal).Replace("$ns$", noun + "s", StringComparison.Ordinal).Replace("$n$", noun, StringComparison.Ordinal);
        }

        private static string Identifier(string snake, int language)
        {
            return CodeText.Identifier(language == 0 ? CodeLanguageEnum.Python : CodeLanguageEnum.JavaScript, snake);
        }
    }
}
