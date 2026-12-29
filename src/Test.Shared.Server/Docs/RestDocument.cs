namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Http;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Writes <c>REST_API.md</c> from the route table, the contract document and recorded examples.
    /// </summary>
    internal sealed class RestDocument
    {
        private const string _Contracts = "docs/contracts/rest-contracts.md";
        private static readonly HashSet<string> _Common = new HashSet<string>(QueryBinder.Properties(typeof(EnumerationQuery)).Select(p => p.Key)) { QueryBinder.TenantParameter };

        /// <summary>Query parameters that a handler reads itself, by route: name, type and description.</summary>
        private static readonly Dictionary<string, List<string[]>> _Queries = new Dictionary<string, List<string[]>>
        {
            { "POST /api/v1/imports", new List<string[]> { new string[] { "name", "string", "Name of the run. At most 256 characters. Default: the name in the report." } } },
            { "POST /api/v1/suites/upload", new List<string[]> { new string[] { "name", "string", "Display name. Required. At most 128 characters." }, new string[] { "description", "string", "Description. At most 1024 characters." } } },
            { "DELETE /api/v1/suites/{id}/tests/{testId}", new List<string[]> { new string[] { "suiteHash", "string", "`suiteHash` of the test when it was read. Required. When the suite changed since then, the answer is 409 `conflict`." } } },
            { "GET /api/v1/suites/{id}/tests/{testId}/cases/{key}", new List<string[]> { new string[] { "seed", "integer", "Seed of a generated case. Default 1." } } },
            { "DELETE /api/v1/suites/{id}/tests/{testId}/cases/{key}", new List<string[]> { new string[] { "testHash", "string", "`testHash` that was read. Required. When the test changed since then, the answer is 409 `conflict`." }, new string[] { "restore", "boolean", "Bring the generated case back instead of leaving it out. Default false." } } },
            { "DELETE /api/v1/suites/{id}/tests/{testId}/changes", new List<string[]> { new string[] { "testHash", "string", "`testHash` that was read. Required. When the test changed since then, the answer is 409 `conflict`." } } },
            { "DELETE /api/v1/tests/changes", new List<string[]> { new string[] { "changesHash", "string", "`changesHash` from the summary. Required. When something changed since then, the answer is 409 `conflict`." } } },
            { "POST /api/v1/packs/upload", new List<string[]> { new string[] { "name", "string", "Display name. At most 128 characters. Default: the name in `waffle-pack.json`." }, new string[] { "description", "string", "Description. At most 1024 characters." } } },
            { "GET /api/v1/comparisons/{id}/content", new List<string[]> { new string[] { "format", "`ExportFormat`", "Format of the file. Default `json`." } } },
            { "GET /api/v1/payloads/{id}/content", new List<string[]> { new string[] { "offset", "integer", "First byte. At least 0. Default 0." }, new string[] { "length", "integer", "Bytes to return. 1 to 1048576. Default 1048576." } } }
        };

        private static readonly Dictionary<string, string> _Areas = new Dictionary<string, string>
        {
            { "System", "Health, metrics and settings of the server." },
            { "Sessions", "Sign in and out. Programs can use a credential instead of a session." },
            { "Identity", "Tenants, users, credentials and the audit log." },
            { "Subjects", "Models and agents to evaluate, the judges that grade them, and stored keys." },
            { "Catalog", "Dimensions, templates and graders of the built-in suites, and stored suites, packs and profiles." },
            { "Runs", "Plan, start and control evaluations. The server runs evaluations of models behind an API. Harnesses, commands and task packs need a runner. A run can also measure the performance of a model: name the step in `steps`, or turn it on in the profile." },
            { "Results", "Scores and settings of a run." },
            { "Trace", "What happened inside a run. How much a run records depends on its telemetry level: `summary` records trials and checks, `standard` adds model requests, attempts and tool calls with the content of failed trials, and `full` keeps all content. Commands and harness events exist only for runs with an agent on a runner. The examples of those lists, and of file changes and judge votes, show sample records that were put into the database." },
            { "Analysis", "Baselines, comparisons and trends. The example of an error group comes from a sample record that was put into the database." },
            { "Transfer", "Imports, exports and the jobs that do the work." },
            { "Runners", "Computers that run agents and packs for the server. The runner examples show sample records that were put into the database." },
            { "History", "Requests that the server received. The setting `requestHistory.enabled` turns the recording on or off." }
        };

        private readonly ContractFile _Contract;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="contract">Contract document.</param>
        public RestDocument(ContractFile contract)
        {
            ArgumentNullException.ThrowIfNull(contract);
            _Contract = contract;
        }

        /// <summary>
        /// Write the document.
        /// </summary>
        /// <param name="examples">Examples by route key.</param>
        /// <returns>Markdown.</returns>
        public string Render(IReadOnlyDictionary<string, ApiExample> examples)
        {
            ArgumentNullException.ThrowIfNull(examples);
            StringBuilder ret = new StringBuilder(_Intro.Replace("\r\n", "\n", StringComparison.Ordinal));
            foreach (string area in RouteTable.All.Select(r => r.Area).Distinct()) ret.Append("  - [" + area + "](#" + area.ToLowerInvariant() + ")\n");
            ret.Append("- [Events](#events)\n\n" + _QuickStart.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n" + Relink(_Contract.Conventions) + "\n\n## Routes\n\nEach section names the role a caller needs, the parameters and the errors beside the [common ones](#errors). Request and response examples come from a real server. Lists in them are cut to the first record and long texts end in `...`. Every field of a record is described in [" + _Contracts + "](" + _Contracts + ").\n");
            foreach (IGrouping<string, ApiRoute> area in RouteTable.All.GroupBy(r => r.Area))
            {
                ret.Append("\n### " + area.Key + "\n\n" + _Areas[area.Key] + "\n");
                foreach (ApiRoute route in area.Where(r => !IsBodyForm(r)))
                {
                    ApiRoute? body = route.Method == "GET" ? RouteTable.All.FirstOrDefault(r => r.Method == "POST" && r.Path == route.Path + "/enumerate") : null;
                    Section(ret, route, body, examples);
                }
            }
            return ret.Append('\n').Append(Relink(_Contract.Events)).Append('\n').ToString();
        }

        // The contract is in docs/contracts, and this document is in the root.
        private static string Relink(string markdown)
        {
            return markdown.Replace("](../", "](docs/", StringComparison.Ordinal);
        }

        /// <summary>
        /// Read the examples back out of the document.
        /// </summary>
        /// <param name="markdown">Document.</param>
        /// <returns>Examples by route key.</returns>
        public static Dictionary<string, ApiExample> Extract(string markdown)
        {
            ArgumentNullException.ThrowIfNull(markdown);
            Dictionary<string, ApiExample> ret = new Dictionary<string, ApiExample>();
            foreach (Match match in Regex.Matches(markdown.Replace("\r\n", "\n", StringComparison.Ordinal), "```http\n(.*?)\n```\n\nAnswer: `(\\d+)`(?:, [^\n]*)?\n(?:\n```\\w+\n(.*?)\n```\n)?", RegexOptions.Singleline))
            {
                string request = match.Groups[1].Value;
                string[] first = request.Split('\n')[0].Split(' ');
                ApiRoute? route = first.Length == 2 ? ApiStep.RouteOf(first[0], first[1]) : null;
                if (route != null) ret[ApiStep.Key(route)] = new ApiExample(request, Int32.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), match.Groups[3].Value);
            }
            return ret;
        }

        /// <summary>
        /// Role, parameters and errors of a route in Markdown.
        /// </summary>
        /// <param name="route">Route.</param>
        /// <param name="link">Whether to link to other documents.</param>
        /// <returns>Markdown.</returns>
        public string Describe(ApiRoute route, bool link)
        {
            ArgumentNullException.ThrowIfNull(route);
            StringBuilder ret = new StringBuilder();
            string? description = _Contract.Route(ApiStep.Key(route)) ?? (IsBodyForm(route) ? route.Description : throw new InvalidOperationException("The contract document has no route " + ApiStep.Key(route) + "."));
            ret.Append((link ? Relink(description) : description) + "\n\nRole: " + (route.Role == null ? "none, no sign-in needed" : "`" + ServerJson.EnumText(route.Role.Value) + "`") + ".\n");
            List<string[]> query = _Queries.GetValueOrDefault(ApiStep.Key(route)) ?? new List<string[]>();
            Type? filter = route.QueryType ?? (IsBodyForm(route) ? route.BodyType : null);
            if (filter != null)
            {
                IReadOnlyList<string[]> known = _Contract.Fields(filter.Name);
                ApiRoute get = IsBodyForm(route) ? RouteTable.All.First(r => r.Method == "GET" && r.Path == route.Path.Substring(0, route.Path.Length - 10)) : route;
                foreach (OpenApiParameterMetadata parameter in OpenApiDescriber.Describe(get).Parameters.Where(p => p.In == ParameterLocation.Query))
                {
                    if (typeof(EnumerationQuery).IsAssignableFrom(filter) ? _Common.Contains(parameter.Name) : parameter.Name == QueryBinder.TenantParameter) continue;
                    string[]? row = known.FirstOrDefault(k => k[0] == parameter.Name);
                    query.Add(row ?? new string[] { parameter.Name, Kind(filter, parameter), Short(parameter.Description ?? "") });
                }
            }
            if (query.Count > 0) Table(ret, IsBodyForm(route) ? "Fields of the body, beside those of every list. Each keeps only the records with its value" : typeof(EnumerationQuery).IsAssignableFrom(route.QueryType) ? "Query parameters, beside those of every [list]. Each keeps only the records with its value" : "Query parameters", query, link);
            else if (typeof(EnumerationQuery).IsAssignableFrom(filter)) ret.Append("\nIt takes the parameters of every [list].\n".Replace("[list]", link ? "[list](#lists)" : "list", StringComparison.Ordinal));
            string? sorts = filter == null ? null : _Contract.Filter(filter.Name);
            if (sorts != null) ret.Append("\n" + sorts + "\n");
            if (route.BodyType != null && !IsBodyForm(route)) Table(ret, "Body (JSON)", _Contract.Fields(route.BodyType.Name), link);
            if (route.BodyMediaType != null) ret.Append("\nBody: a file, `" + route.BodyMediaType + "`.\n");
            List<string> errors = route.Errors.Distinct().ToList();
            if (errors.Count > 0) ret.Append("\nErrors: " + String.Join(", ", errors.Select(e => "`" + e + "` (" + Waffle.Server.Core.Errors.ErrorCodes.Statuses[e] + ")")) + ".\n");
            return ret.ToString();
        }

        /// <summary>
        /// Whether a route is the form of a list that takes its filter in the body.
        /// </summary>
        /// <param name="route">Route.</param>
        /// <returns>True when it is.</returns>
        public static bool IsBodyForm(ApiRoute route)
        {
            ArgumentNullException.ThrowIfNull(route);
            return route.Method == "POST" && route.Path.EndsWith("/enumerate", StringComparison.Ordinal);
        }

        private static string Short(string description)
        {
            // The heading of the table already says that a filter keeps the records with its value.
            const string prefix = "Only records with this value: ";
            if (description.StartsWith(prefix + "openai", StringComparison.Ordinal)) return "The provider: " + description.Substring(prefix.Length);
            return description.StartsWith(prefix, StringComparison.Ordinal) ? Char.ToUpperInvariant(description[prefix.Length]) + description.Substring(prefix.Length + 1) : description;
        }

        private static string Kind(Type filter, OpenApiParameterMetadata parameter)
        {
            Type type = QueryBinder.Properties(filter).First(p => p.Key == parameter.Name).Value.PropertyType;
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsEnum) return "`" + OpenApiDescriber.Name(type) + "`";
            return type == typeof(bool) ? "boolean" : type == typeof(int) || type == typeof(long) ? "integer" : type == typeof(double) ? "number" : type == typeof(DateTime) ? "time" : "string";
        }

        private static void Table(StringBuilder ret, string title, IReadOnlyList<string[]> rows, bool link)
        {
            if (rows.Count < 1) throw new InvalidOperationException("The contract document has no fields for: " + title + ".");
            ret.Append("\n" + title.Replace("[list]", link ? "[list](#lists)" : "list", StringComparison.Ordinal) + ":\n\n| Name | Type | Description |\n|---|---|---|\n");
            foreach (string[] row in rows) ret.Append("| `" + row[0] + "` | " + row[1] + " | " + row[2] + " |\n");
        }

        private static string Title(ApiRoute route)
        {
            return "`" + ApiStep.Key(route) + "`";
        }

        private void Section(StringBuilder ret, ApiRoute route, ApiRoute? body, IReadOnlyDictionary<string, ApiExample> examples)
        {
            ret.Append("\n#### " + Title(route) + "\n\n");
            if (body != null) ret.Append("Also " + Title(body) + " with the filter in the body.\n\n");
            ret.Append(Describe(route, true));
            string? type = route.ResponseType == null ? null : route.ResponseType.IsGenericType ? route.ResponseType.GetGenericArguments()[0].Name : route.ResponseType.Name;
            ret.Append("\nReturns `" + route.Status + "`" + (type == null ? route.ResponseMediaType == null ? " without a body" : " with a body of type `" + route.ResponseMediaType + "`" : (route.ResponseType!.IsGenericType ? " and a page of " : " and ") + "[" + type + "](" + _Contracts + "#" + type.ToLowerInvariant() + ")") + ".\n");
            Example(ret, route, examples);
            if (body != null) Example(ret, body, examples);
        }

        private static void Example(StringBuilder ret, ApiRoute route, IReadOnlyDictionary<string, ApiExample> examples)
        {
            ApiExample example = examples.TryGetValue(ApiStep.Key(route), out ApiExample? found) ? found : throw new InvalidOperationException("There is no example for " + ApiStep.Key(route) + ".");
            ret.Append("\n```http\n" + example.Request + "\n```\n\nAnswer: `" + example.Status + "`" + (IsBodyForm(route) ? ", the same page" : example.Response.Length < 1 ? ", no body" : "") + "\n");
            if (example.Response.Length > 0 && !IsBodyForm(route)) ret.Append("\n```" + (example.Response.StartsWith('{') ? "json" : "text") + "\n" + example.Response + "\n```\n");
        }

        private const string _Intro = @"# REST API

The HTTP interface of the Waffle server. The dashboard uses the same routes. An AI client can use the [MCP API](MCP_API.md) instead.

- `Waffle.postman_collection.json` has every request of this document, ready to send.
- `GET /openapi.json` returns the interface in OpenAPI format.
- A test compares this file with the routes in the code. After a change to a route, run `WAFFLE_UPDATE_API_DOCS=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite ServerDocumentsSqlite` to write it again.

## Contents

- [Quick start](#quick-start)
- [Conventions](#conventions): [sign-in](#signing-in), [roles](#roles), [lists](#lists), [errors](#errors)
- [Routes](#routes)
";

        private const string _QuickStart = @"## Quick start

A new server listens on `http://127.0.0.1:8840` and has one user, `admin@waffle` with the password `password`. Change that password before you let other computers reach the server. Nothing in the server asks you to.

Sign in and keep the token:

```sh
curl -s http://127.0.0.1:8840/api/v1/auth/login \
  -H 'content-type: application/json' \
  -d '{""email"": ""admin@waffle"", ""password"": ""password""}'
```

Send it with every other request:

```sh
curl -s http://127.0.0.1:8840/api/v1/auth/me -H ""authorization: Bearer $TOKEN""
```

To evaluate a model:

1. `POST /api/v1/secrets` stores the key of the endpoint, if it needs one.
2. `POST /api/v1/subjects` adds the model.
3. `POST /api/v1/runs/plan` shows the requests, tokens and cost to expect.
4. `POST /api/v1/runs` starts the run. Set `settings.limits.maxTokens`, so that a run cannot use more than you want.
5. `GET /api/v1/runs/{id}` shows the progress. The [event socket](#events) sends it without asking.
6. `GET /api/v1/runs/{id}/dimensions` returns the scores.

For a program, create a credential with `POST /api/v1/credentials` and send its two keys instead of a token.
";
    }
}
