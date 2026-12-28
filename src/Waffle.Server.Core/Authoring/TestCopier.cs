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

    /// <summary>
    /// Turns a generated case into a written test that asks and scores the same.
    /// </summary>
    internal sealed class TestCopier
    {
        // A written test has no field for more rounds of tool calls than the default of a run.
        private const int _ToolIterations = 12;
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
                    turns.Add(new JsonObject { ["user"] = turn.User, ["tag"] = turn.Tag, ["reference"] = turn.Reference.Text, ["calls"] = JsonSerializer.SerializeToNode(turn.Reference.ToolCalls, WaffleJsonContext.Default.ListToolCallPlan) });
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
            answer.CopyBlock = Block(c);
            if (answer.CopyBlock != null) return;
            TestDefinition definition;
            JsonObject template;
            List<CaseInstance> copies;
            try
            {
                template = Escape(TestText.Write(Definition(c, description), Id(c)));
                definition = TestText.Read(JsonSerializer.SerializeToElement(template), c.Dimension, out string? error);
                if (error != null) throw new FieldException("definition", "tooLong", error);
                copies = _Checker.Generate(template, c.Dimension, place, 1, 1);
            }
            catch (FieldException)
            {
                answer.CopyBlock = TestCopyBlocks.TooLarge;
                return;
            }
            catch (WaffleException)
            {
                answer.CopyBlock = TestCopyBlocks.SelfTestFails;
                return;
            }
            TestCheckResponse tried = new TestCheckResponse { Seed = 1 };
            await _Checker.RunAsync(definition, template, place, null, 0, tried, token).ConfigureAwait(false);
            // The copy must also be the same test, not only one that agrees with itself.
            bool same = copies.Count == 1 && Content(copies[0]) == Content(c);
            if (!tried.Valid || !same)
            {
                answer.CopyBlock = TestCopyBlocks.SelfTestFails;
                return;
            }
            definition.Id = null;
            answer.Definition = definition;
            answer.Copyable = true;
        }

        private static string Id(CaseInstance c)
        {
            return c.Dimension + ".copy";
        }

        private static string? Block(CaseInstance c)
        {
            if (c.Sessions.Count != 1) return TestCopyBlocks.SeveralSessions;
            SessionScript session = c.Sessions[0];
            if (session.Tools?.Actions.Count > 0) return TestCopyBlocks.ToolActions;
            if ((session.Turns.Count > 1 || session.Turns[0].Tag != null) && session.Turns.Any(t => t.Reference.ToolCalls.Count > 0)) return TestCopyBlocks.ToolCallsInTurns;
            return c.ToolIterations > _ToolIterations ? TestCopyBlocks.ToolIterations : null;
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
                System = session.System,
                Tools = Tools(session.Tools),
                Graders = TestText.Graders(c.Graders)
            };
            if (session.Turns.Count > 1 || session.Turns[0].Tag != null)
            {
                ret.Turns = session.Turns.Select(t => new TestTurn { User = t.User, Tag = t.Tag, Reference = t.Reference.Text }).ToList();
                return ret;
            }
            ret.Prompt = session.Turns[0].User;
            ret.Reference = session.Turns[0].Reference.Text;
            if (session.Turns[0].Reference.ToolCalls.Count > 0) ret.ReferenceToolCalls = TestText.Calls(session.Turns[0].Reference.ToolCalls);
            return ret;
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
