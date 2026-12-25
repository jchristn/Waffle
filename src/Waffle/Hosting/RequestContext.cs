namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Where a request belongs, so that the host's own subject can label, route and log it. It is for the host alone: do not
    /// put it into a prompt, a header or anything else that the evaluated model or agent can read. The built-in subjects send
    /// none of it.
    /// It holds nothing about the content of a case. It has no suite, template, dimension, variant, check or expected
    /// answer, and the case is only an opaque key, because a case id names its template and could tell a trap from its
    /// control. Immutable.
    /// </summary>
    public sealed class RequestContext
    {
        private readonly RequestPurposeEnum _Purpose = RequestPurposeEnum.Subject;
        private readonly int? _Trial = null;
        private readonly IReadOnlyDictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Why the request is sent. Default Subject.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public RequestPurposeEnum Purpose
        {
            get { return _Purpose; }
            init { _Purpose = Guard.Defined(value); }
        }

        /// <summary>
        /// True for a performance request that only warms the endpoint up and is not measured. Default false.
        /// </summary>
        public bool Warmup { get; init; } = false;

        /// <summary>
        /// Run id, or null when the host gave none to an evaluator that does not make its own.
        /// </summary>
        public string? RunId { get; init; }

        /// <summary>
        /// Same for all requests of one case, task or workload in a run, and different for others; null when there is none. Once
        /// the run is done, <see cref="KeyOf"/> gives the key of each case in the report.
        /// </summary>
        public string? CaseKey { get; init; }

        /// <summary>
        /// Trial as the result numbers it: from 1 in an evaluation, from 0 in a pack run, and the iteration from 0 for a
        /// performance workload. Null when there is none.
        /// Minimum 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative.</exception>
        public int? Trial
        {
            get { return _Trial; }
            init { _Trial = Guard.Range(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// Labels that the host set on the evaluation, performance or pack request, copied. Not null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public IReadOnlyDictionary<string, string> Labels
        {
            get { return _Labels; }
            init { _Labels = new Dictionary<string, string>(Guard.NotNull(value), StringComparer.Ordinal); }
        }

        /// <summary>
        /// The key of a case.
        /// </summary>
        /// <param name="runId">Run id of the report, or null when the request had none.</param>
        /// <param name="caseId">Case id of a report, pack/task of a pack result, or the name of a performance workload. Not
        /// null.</param>
        /// <returns>Key: case_ and 24 hexadecimal digits.</returns>
        /// <exception cref="ArgumentNullException">Case id is null.</exception>
        public static string KeyOf(string? runId, string caseId)
        {
            ArgumentNullException.ThrowIfNull(caseId);
            return "case_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((runId ?? "") + "\n" + caseId))).ToLowerInvariant().Substring(0, 24);
        }

        /// <summary>
        /// The context of a judge that reads the outcome of this request.
        /// </summary>
        internal RequestContext ForJudge()
        {
            return new RequestContext { Purpose = RequestPurposeEnum.Judge, RunId = RunId, CaseKey = CaseKey, Trial = Trial, Labels = Labels };
        }
    }
}
