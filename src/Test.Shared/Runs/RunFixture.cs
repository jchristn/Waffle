namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Two small suites and helpers for tests of the run settings. Templates writing.a (writing.one), writing.b (writing.two) and code.a
    /// (code.one) want the answer red; writing.j (writing.two) is judged only.
    /// </summary>
    public static class RunFixture
    {
        private static string Template(string id, string sub, string grader)
        {
            return "{\"id\":\"" + id + "\",\"subDimension\":\"" + sub + "\",\"kind\":\"standard\",\"requires\":[\"text\"],\"prompt\":\"" + id + " question {{n}}{{m}}: say red\","
                + "\"parameters\":{\"n\":{\"pick\":[\"1\",\"2\",\"3\",\"4\",\"5\",\"6\",\"7\",\"8\",\"9\"]},\"m\":{\"pick\":[\"1\",\"2\",\"3\",\"4\",\"5\",\"6\",\"7\",\"8\",\"9\"]}},\"reference\":\"red\",\"graders\":[" + grader + "]}";
        }

        private const string _Keyword = "{\"type\":\"keyword\",\"checks\":[{\"id\":\"red\",\"value\":\"red\"}]}";
        private const string _Rubric = "{\"type\":\"rubric\",\"checks\":[{\"id\":\"clear\",\"criterion\":\"The answer is clear.\"}]}";

        /// <summary>
        /// The writing suite.
        /// </summary>
        public static string Writing
        {
            get { return Suite("writing", Template("writing.a", "writing.one", _Keyword) + "," + Template("writing.b", "writing.two", _Keyword) + "," + Template("writing.j", "writing.two", _Rubric)); }
        }

        /// <summary>
        /// The code suite.
        /// </summary>
        public static string Code
        {
            get { return Suite("code", Template("code.a", "code.one", _Keyword)); }
        }

        private static string Suite(string dimension, string templates)
        {
            return "{\"schemaVersion\":1,\"id\":\"fixture-" + dimension + "\",\"version\":1,\"dimension\":\"" + dimension + "\",\"templates\":[" + templates + "]}";
        }

        /// <summary>
        /// A request over both suites with two variants, one trial, a fixed seed and no retry delay.
        /// </summary>
        /// <param name="subject">Subject, or null.</param>
        /// <param name="profile">Rest of a profile document after its name, or null for no profile.</param>
        /// <returns>Request.</returns>
        public static EvaluationRequest Request(ISubject? subject, string? profile = null)
        {
            EvaluationRequest r = new EvaluationRequest { Subject = subject, IncludeBuiltInSuites = false, Seed = 7 };
            r.Dimensions = new List<string> { "writing", "code" };
            r.Scoring.BootstrapResamples = 100;
            r.SuiteSources.Add(new InMemorySuiteSource().Add("writing/w.json", Writing).Add("code/c.json", Code));
            if (profile == null)
            {
                r.Variants = 2;
                r.Trials = 1;
                r.RetryBaseDelayMs = 0;
            }
            else r.Profile = Profile(profile);
            return r;
        }

        /// <summary>
        /// A profile with two variants, one trial and no retry delay as defaults.
        /// </summary>
        /// <param name="steps">Content of steps.</param>
        /// <param name="defaults">More defaults, each followed by a comma.</param>
        /// <returns>Profile.</returns>
        public static RunProfile Profile(string steps, string defaults = "")
        {
            return RunProfileJson.Parse("{\"name\":\"fixture\",\"defaults\":{" + defaults + "\"variants\":2,\"trials\":1,\"retryBaseDelayMs\":0},\"steps\":{" + steps + "}}");
        }

        /// <summary>
        /// Run a request.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="events">Events, or null.</param>
        /// <returns>Report.</returns>
        public static Task<EvaluationReport> RunAsync(EvaluationRequest request, CancellationToken token, EvaluationEvents? events = null)
        {
            WaffleEvaluator ev = SuiteValidationTests.Evaluator();
            if (events != null) ev.Events.TrialMeasured = events.TrialMeasured;
            return ev.RunAsync(request, null, token);
        }

        /// <summary>
        /// Trials of a template.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <param name="template">Template id.</param>
        /// <returns>Trials.</returns>
        public static List<TrialResult> Trials(EvaluationReport report, string template)
        {
            ArgumentNullException.ThrowIfNull(report);
            return report.Cases.Where(c => c.Template == template).SelectMany(c => c.Trials).ToList();
        }

        /// <summary>
        /// Fail unless an action throws WaffleConfigurationException.
        /// </summary>
        /// <param name="action">Action.</param>
        /// <param name="texts">Texts the message must hold.</param>
        /// <returns>Task.</returns>
        public static async Task RefusedAsync(Func<Task> action, params string[] texts)
        {
            ArgumentNullException.ThrowIfNull(action);
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (WaffleConfigurationException ex)
            {
                foreach (string text in texts) CoreAssert.True(ex.Message.Contains(text, StringComparison.Ordinal), "'" + text + "' is missing from: " + ex.Message);
                return;
            }
            throw new InvalidOperationException("Expected a configuration error about " + String.Join(", ", texts) + ".");
        }
    }
}
