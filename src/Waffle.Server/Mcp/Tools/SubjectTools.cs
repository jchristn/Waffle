namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Tools about what can be evaluated, by whom it is judged and where it runs.
    /// </summary>
    internal static class SubjectTools
    {
        private const string _Group = "Subjects, judges and runners";
        private static readonly string[] _None = Array.Empty<string>();
        private static readonly string[] _Named = new string[] { "created", "name" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return McpLists.Create<SubjectFilter, Subject>(_Group, "waffle_enumerate_subjects", "List subjects",
                "Lists subjects: the model endpoints, agent harnesses and commands that can be evaluated. A run needs the id of an active subject.",
                new List<McpParameter>
                {
                    McpParameter.Choice("access", "Only subjects reached this way.", new string[] { "api", "harness", "command" }),
                    McpParameter.Choice("provider", "Only this provider.", ApiProviderNames.All.ToArray()),
                    McpParameter.Text("model", "Only this model name.", 256),
                    McpParameter.Flag("active", "Only subjects that new runs can use, or only ones they cannot.")
                }.Concat(McpLists.Common(_Named, "the name, description, model or endpoint")).ToList(), _None,
                new string[] { "id", "name", "description", "access", "provider", "endpoint", "model", "harness", "command", "hardware", "runnerOnly", "active", "lastTestSucceeded", "lastTestUtc" },
                "waffle_get_subject returns every field of a subject, with prices and labels.", false,
                (call, filter) => call.Services.Subjects.ListSubjectsAsync(call.Caller, filter, call.Token));
            yield return new McpTool(_Group, "waffle_get_subject", "Get a subject", RoleEnum.Viewer,
                "Returns one subject with its endpoint, prices, labels and last connection test. It never holds a key, only the id of the stored secret.",
                new List<McpParameter> { McpParameter.Id("subjectId", "Subject, from waffle_enumerate_subjects.") },
                async call => McpShape.Object(await call.Services.Subjects.ReadSubjectAsync(call.Caller, call.Id("subjectId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_test_subject", "Test a subject", RoleEnum.TenantAdministrator,
                "Sends one short request to the subject and reports whether it answered. Costs a few tokens. A subject that does not answer gives succeeded: false with an errorCode, not an error.",
                new List<McpParameter> { McpParameter.Id("subjectId", "Subject, from waffle_enumerate_subjects.") },
                async call => McpShape.Object(await call.Services.Subjects.TestSubjectAsync(call.Caller, call.Id("subjectId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }, Changes = true, CallsModel = true, HasContent = true
            };
            yield return McpLists.Create<JudgeFilter, Judge>(_Group, "waffle_enumerate_judges", "List judges",
                "Lists judges: subjects that grade the checks code cannot decide. Pass an id in judgeId of a run. Without a judge those checks are not graded.",
                new List<McpParameter>
                {
                    McpParameter.Id("subjectId", "Only judges that use this subject.", false),
                    McpParameter.Flag("active", "Only judges that new runs can use, or only ones they cannot.")
                }.Concat(McpLists.Common(_Named, "the name or description")).ToList(), _None, null, null, false,
                (call, filter) => call.Services.Subjects.ListJudgesAsync(call.Caller, filter, call.Token));
            yield return McpLists.Create<RunnerFilter, Runner>(_Group, "waffle_enumerate_runners", "List runners",
                "Lists runners: computers that run work for this server. Harnesses, commands and packs need a runner that is online.",
                McpLists.Common(_Named, "the name").Prepend(McpParameter.Choice("state", "Only runners in this state.", new string[] { "offline", "online", "revoked" })).ToList(), _None, null, null, false,
                (call, filter) => call.Services.Runners.ListAsync(call.Caller, filter, call.Token));
        }
    }
}
