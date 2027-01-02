namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Serialization;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Suites;

    /// <summary>
    /// Turns a generated case into a written test that asks and scores the same.
    /// </summary>
    internal sealed class TestCopier
    {
        private const string _Braces = "braces";
        private static readonly Regex _Placeholder = new Regex(@"\{\{(\s*[A-Za-z0-9_]+\s*\}\})", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private readonly TestChecker _Checker;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="checker">Tries the copy.</param>
        internal TestCopier(TestChecker checker)
        {
            _Checker = Require.NotNull(checker, nameof(checker));
        }

        /// <summary>
        /// Everything that decides what a case asks and how it is scored, as text. Hints for test models are left out.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>JSON.</returns>
        internal static string Content(CaseInstance c)
        {
            Require.NotNull(c, nameof(c));
            JsonArray sessions = new JsonArray();
            foreach (SessionScript session in c.Sessions)
            {
                JsonArray turns = new JsonArray();
                foreach (TurnScript turn in session.Turns)
                    turns.Add(new JsonObject { ["user"] = turn.User, ["tag"] = turn.Tag, ["given"] = turn.Given, ["reference"] = turn.Reference.Text, ["calls"] = JsonSerializer.SerializeToNode(turn.Reference.ToolCalls, WaffleJsonContext.Default.ListToolCallPlan), ["branches"] = TestText.Branches(turn) == null ? null : JsonSerializer.SerializeToNode(TestText.Branches(turn)) });
                sessions.Add(new JsonObject { ["system"] = String.IsNullOrEmpty(session.System) ? null : session.System, ["turns"] = turns, ["tools"] = session.Tools == null ? null : JsonSerializer.SerializeToNode(session.Tools) });
            }
            return new JsonObject { ["sessions"] = sessions, ["graders"] = JsonSerializer.SerializeToNode(c.Graders, WaffleJsonContext.Default.ListGraderSpec) }.ToJsonString();
        }

        /// <summary>
        /// Copy a case.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <param name="description">Description of its template, or null.</param>
        /// <param name="place">Phrase lists it uses.</param>
        /// <param name="answer">Gets the definition or the reason why there is none.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task CopyAsync(CaseInstance c, string? description, TestPlace place, TestCopyResponse answer, CancellationToken token)
        {
            Require.NotNull(c, nameof(c));
            Require.NotNull(place, nameof(place));
            Require.NotNull(answer, nameof(answer));
            answer.Copyable = false;
            answer.Definition = null;
            answer.CopyBlock = TestCopyBlocks.TooLarge;
            try
            {
                answer.Definition = await WrittenAsync(c, description, place, token).ConfigureAwait(false) ?? Several(new List<CaseInstance> { c }, description);
            }
            catch (FieldException)
            {
                return;
            }
            answer.CopyBlock = null;
            answer.Copyable = true;
        }

        /// <summary>
        /// Cases as a test that has only them.
        /// </summary>
        /// <param name="cases">Cases of one test, 1 or more.</param>
        /// <param name="description">Description, or null.</param>
        /// <returns>Definition without an id.</returns>
        /// <exception cref="FieldException">It is beyond the limits of a written test.</exception>
        internal static TestDefinition Several(IReadOnlyList<CaseInstance> cases, string? description)
        {
            Require.NotNull(cases, nameof(cases));
            CaseInstance first = cases[0];
            TestDefinition ret = new TestDefinition
            {
                Dimension = first.Dimension, SubDimension = first.SubDimension, Kind = ServerJson.EnumText(first.Kind), Requires = first.Requires.Select(r => ServerJson.EnumText(r)).ToList(), Description = description,
                CasesOnly = true, Cases = new List<TestCaseDefinition>()
            };
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            List<TestCaseDefinition> written = new List<TestCaseDefinition>();
            foreach (CaseInstance c in cases)
            {
                string id = NewId(CaseKeys.Of(c.TemplateId, c.CaseId) ?? "case", ids.Contains);
                ids.Add(id);
                written.Add(Case(c, id, null));
            }
            ret.Cases = written;
            return ret;
        }

        /// <summary>
        /// Write a case out.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <param name="id">Id of the written case.</param>
        /// <param name="replaces">Key of the generated case whose place it takes, or null.</param>
        /// <returns>Definition.</returns>
        /// <exception cref="FieldException">It is beyond the limits of a written case.</exception>
        internal static TestCaseDefinition Case(CaseInstance c, string id, string? replaces)
        {
            Require.NotNull(c, nameof(c));
            Require.NotBlank(id, nameof(id));
            return TestText.ReadCase(JsonSerializer.SerializeToNode(TemplateCase.From(c, id, replaces), WaffleJsonContext.Default.TemplateCase)!);
        }

        /// <summary>
        /// A free id for a written case.
        /// </summary>
        /// <param name="wanted">Text to make it from, for example the key of a generated case.</param>
        /// <param name="taken">Whether an id is in use.</param>
        /// <returns>Id.</returns>
        internal static string NewId(string wanted, Func<string, bool> taken)
        {
            Require.NotNull(wanted, nameof(wanted));
            Require.NotNull(taken, nameof(taken));
            string start = wanted.StartsWith(CaseKeys.OwnPrefix, StringComparison.Ordinal) ? wanted.Substring(CaseKeys.OwnPrefix.Length) : wanted;
            return NewIds.Free(NewIds.Slug(start, "case"), "", taken);
        }

        // As a test of its own with the usual fields. Null when these cannot say the same.
        private async Task<TestDefinition?> WrittenAsync(CaseInstance c, string? description, TestPlace place, CancellationToken token)
        {
            JsonObject template;
            TestDefinition definition;
            List<CaseInstance> copies;
            try
            {
                template = Escape(TestText.Write(Definition(c, description), Id(c)));
                definition = TestText.Read(JsonSerializer.SerializeToElement(template), c.Dimension, out string? error);
                if (error != null) throw new FieldException("definition", "tooLong", error);
                copies = _Checker.Generate(template, c.Dimension, place, 1, 1);
            }
            catch (WaffleException)
            {
                return null;
            }
            TestCheckResponse tried = new TestCheckResponse { Seed = 1 };
            await _Checker.RunAsync(definition, template, place, null, 0, tried, token).ConfigureAwait(false);
            // The copy must also be the same test, not only one that agrees with itself.
            if (!tried.Valid || copies.Count != 1 || Content(copies[0]) != Content(c)) return null;
            definition.Id = null;
            return definition;
        }

        private static string Id(CaseInstance c)
        {
            return c.Dimension + ".copy";
        }

        private static TestDefinition Definition(CaseInstance c, string? description)
        {
            SessionScript session = c.Sessions[0];
            TestDefinition ret = new TestDefinition
            {
                Dimension = c.Dimension,
                SubDimension = c.SubDimension,
                Kind = ServerJson.EnumText(c.Kind),
                Requires = c.Requires.Select(r => ServerJson.EnumText(r)).ToList(),
                Description = description,
                Graders = TestText.Graders(c.Graders),
                ToolIterations = c.ToolIterations
            };
            if (c.Sessions.Count > 1)
            {
                ret.Sessions = c.Sessions.Select(s => new TestSession { System = s.System, Turns = Turns(s), Tools = Tools(s.Tools), CarriedFiles = s.CarriedFiles == null ? null : new List<string>(s.CarriedFiles) }).ToList();
                return ret;
            }
            ret.System = session.System;
            ret.Tools = Tools(session.Tools);
            if (session.Turns.Count > 1 || session.Turns[0].Tag != null || session.Turns[0].Branches != null)
            {
                ret.Turns = Turns(session);
                return ret;
            }
            ret.Prompt = session.Turns[0].User;
            ret.Reference = session.Turns[0].Reference.Text;
            if (session.Turns[0].Reference.ToolCalls.Count > 0) ret.ReferenceToolCalls = TestText.Calls(session.Turns[0].Reference.ToolCalls);
            return ret;
        }

        private static List<TestTurn> Turns(SessionScript session)
        {
            return session.Turns.Select(t => new TestTurn { User = t.User, Tag = t.Tag, Given = t.Given, Reference = t.Given == null ? t.Reference.Text : null, ReferenceToolCalls = t.Reference.ToolCalls.Count < 1 ? null : TestText.Calls(t.Reference.ToolCalls), Branches = TestText.Branches(t) }).ToList();
        }

        // Without the lists that are empty.
        private static TestTools? Tools(ToolEnvironment? tools)
        {
            TestTools? ret = TestText.Tools(tools);
            if (ret == null) return null;
            if (ret.Tools?.Count < 1) ret.Tools = null;
            if (ret.CustomTools?.Count < 1) ret.CustomTools = null;
            if (ret.Files?.Count < 1) ret.Files = null;
            if (ret.Scripted?.Count < 1) ret.Scripted = null;
            if (ret.Actions?.Count < 1) ret.Actions = null;
            if (ret.FailWrites?.Count < 1) ret.FailWrites = null;
            return ret;
        }

        // Text that looks like a placeholder gets one for its braces, because the format has no other way to write it.
        private static JsonObject Escape(JsonObject template)
        {
            string json = template.ToJsonString();
            string escaped = _Placeholder.Replace(json, "{{" + _Braces + "}}$1");
            if (escaped == json) return template;
            JsonObject ret = (JsonObject)JsonNode.Parse(escaped)!;
            ret["parameters"] = new JsonObject { [_Braces] = new JsonObject { ["pick"] = new JsonArray("{{") } };
            return ret;
        }
    }
}
