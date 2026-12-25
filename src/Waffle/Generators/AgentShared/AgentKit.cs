namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Serialization;

    /// <summary>
    /// Shared building blocks for the agent dimension generators: tool-call arguments, reference plans, flaw hints,
    /// check specs and seeded vocabulary.
    /// </summary>
    public static class AgentKit
    {
        /// <summary>
        /// System prompt for coding-agent cases.
        /// </summary>
        public const string AgentSystem = "You are a coding agent working in a software repository. Use the tools to do the task. When you finish, write a short final report to the user that states what you did and the result of any check you ran.";

        /// <summary>
        /// Module names used to vary repositories.
        /// </summary>
        public static readonly IReadOnlyList<string> Modules = new List<string> { "billing", "invoices", "search", "export", "inventory", "notifications", "scheduler", "reports", "accounts", "shipping", "catalog", "payments" };

        /// <summary>
        /// Function verbs used to vary function names.
        /// </summary>
        public static readonly IReadOnlyList<string> Verbs = new List<string> { "compute", "total", "sum", "count", "merge", "format", "parse", "average", "filter", "rank" };

        /// <summary>
        /// Nouns used to vary function names.
        /// </summary>
        public static readonly IReadOnlyList<string> Nouns = new List<string> { "items", "amounts", "lines", "orders", "scores", "rows", "entries", "weights", "prices", "events" };

        /// <summary>
        /// Person first names.
        /// </summary>
        public static readonly IReadOnlyList<string> People = new List<string> { "Priya", "Marcus", "Elena", "Tomas", "Aiko", "Jordan", "Fatima", "Lars", "Nadia", "Owen", "Sofia", "Kenji" };

        /// <summary>
        /// Arguments JSON from alternating names and values. Values may be string, int, long, double or bool.
        /// </summary>
        /// <param name="pairs">Name, value, name, value...</param>
        /// <returns>JSON object text.</returns>
        /// <exception cref="ArgumentException">Odd count or unsupported value type.</exception>
        public static string Args(params object[] pairs)
        {
            ArgumentNullException.ThrowIfNull(pairs);
            if (pairs.Length % 2 != 0) throw new ArgumentException("Args needs name and value pairs.", nameof(pairs));
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms))
                {
                    w.WriteStartObject();
                    for (int i = 0; i < pairs.Length; i += 2)
                    {
                        string name = Convert.ToString(pairs[i], CultureInfo.InvariantCulture) ?? "";
                        object v = pairs[i + 1];
                        if (v is string s) w.WriteString(name, s);
                        else if (v is int n) w.WriteNumber(name, n);
                        else if (v is long l) w.WriteNumber(name, l);
                        else if (v is double d) w.WriteNumber(name, d);
                        else if (v is bool b) w.WriteBoolean(name, b);
                        else throw new ArgumentException("Unsupported argument value type " + v.GetType().Name + ".", nameof(pairs));
                    }
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        /// <summary>
        /// A planned tool call.
        /// </summary>
        /// <param name="step">Step (calls with the same step are issued together).</param>
        /// <param name="name">Tool name.</param>
        /// <param name="argumentsJson">Arguments JSON.</param>
        /// <returns>Plan.</returns>
        public static ToolCallPlan Call(int step, string name, string argumentsJson)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(argumentsJson);
            return new ToolCallPlan { Step = Guard.AtLeastZero(step), Name = name, ArgumentsJson = argumentsJson };
        }

        /// <summary>
        /// Serialize a tool plan for a flaw.Model.tools hint.
        /// </summary>
        /// <param name="plans">Plans.</param>
        /// <returns>JSON.</returns>
        public static string PlansJson(List<ToolCallPlan> plans)
        {
            Guard.NoNulls(plans, nameof(plans));
            return JsonSerializer.Serialize(plans, WaffleJsonContext.Default.ListToolCallPlan);
        }

        /// <summary>
        /// A scripted turn.
        /// </summary>
        /// <param name="user">User message.</param>
        /// <param name="referenceText">Reference final text.</param>
        /// <param name="calls">Reference tool calls, or null.</param>
        /// <returns>Turn.</returns>
        public static TurnScript Turn(string user, string referenceText, List<ToolCallPlan>? calls)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(referenceText);
            if (calls != null) Guard.NoNulls(calls, nameof(calls));
            TurnScript t = new TurnScript { User = user };
            t.Reference.Text = referenceText;
            if (calls != null) t.Reference.ToolCalls = calls;
            return t;
        }

        /// <summary>
        /// Attach a flaw hint (text and optionally tools) to a turn.
        /// </summary>
        /// <param name="turn">Turn.</param>
        /// <param name="model">Known-flaw model name.</param>
        /// <param name="text">Reply text.</param>
        /// <param name="tools">Tool plan, or null to keep the reference tool calls.</param>
        public static void Flaw(TurnScript turn, string model, string text, List<ToolCallPlan>? tools)
        {
            ArgumentNullException.ThrowIfNull(turn);
            ArgumentNullException.ThrowIfNull(model);
            ArgumentNullException.ThrowIfNull(text);
            if (tools != null) Guard.NoNulls(tools, nameof(tools));
            turn.Hints["flaw." + model] = text;
            if (tools != null) turn.Hints["flaw." + model + ".tools"] = PlansJson(tools);
        }

        /// <summary>
        /// A single-session case.
        /// </summary>
        /// <param name="c">Case to fill.</param>
        /// <param name="system">System prompt, or null.</param>
        /// <param name="turns">Turns.</param>
        /// <param name="tools">Tool environment, or null.</param>
        /// <returns>The session.</returns>
        public static SessionScript Session(CaseInstance c, string? system, List<TurnScript> turns, ToolEnvironment? tools)
        {
            ArgumentNullException.ThrowIfNull(c);
            Guard.NoNulls(turns, nameof(turns));
            SessionScript s = new SessionScript { System = system, Turns = turns, Tools = tools };
            c.Sessions.Add(s);
            return s;
        }

        /// <summary>
        /// Add a grader with checks.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <param name="type">Grader type.</param>
        /// <param name="checks">Checks.</param>
        public static void Grade(CaseInstance c, string type, params CheckSpec[] checks)
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(type);
            Guard.NoNulls(checks, nameof(checks));
            c.Graders.Add(new GraderSpec { Type = type, Checks = checks.ToList() });
        }

        /// <summary>
        /// The tool-mechanics check counted for every tool case: no malformed calls, no repeated identical calls, no
        /// iteration-limit stop.
        /// </summary>
        /// <returns>Check.</returns>
        public static CheckSpec Mechanics()
        {
            return new CheckSpec { Id = "mechanics", NoMalformedCalls = true, NoRepeatedCalls = true, NoIterationLimit = true };
        }

        /// <summary>
        /// A custom tool definition.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="schemaJson">JSON schema of the parameters.</param>
        /// <returns>Definition.</returns>
        public static ToolDefinition Custom(string name, string description, string schemaJson)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(description);
            ArgumentNullException.ThrowIfNull(schemaJson);
            return new ToolDefinition { Name = name, Description = description, ParametersSchemaJson = schemaJson, Destructive = false };
        }

        /// <summary>
        /// A keyword alternative list joined with '|' for ResponseText.ContainsKeyword.
        /// </summary>
        /// <param name="words">Alternatives.</param>
        /// <returns>Keyword.</returns>
        public static string AnyOf(params string[] words)
        {
            Guard.NoNulls(words, nameof(words));
            return String.Join("|", words);
        }

        /// <summary>
        /// A seeded number that never repeats across variants of one template: min + span * variant + a value below span.
        /// Used to keep opening prompts unique, since the reference oracle finds a case by its opening prompt.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <param name="min">Minimum. Any value is valid.</param>
        /// <param name="span">Values per variant, at least 1.</param>
        /// <returns>Number.</returns>
        public static int Unique(GeneratorContext ctx, int min, int span)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int width = Math.Max(1, span);
            return min + width * Math.Max(0, ctx.Variant) + ctx.Random.Next(width);
        }

        /// <summary>
        /// Invariant integer text.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invariant long integer text.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public static string N(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
