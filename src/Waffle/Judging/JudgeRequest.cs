namespace Waffle.Judging
{
    using System;
    using Waffle.Execution;
    using Waffle.Hosting;

    /// <summary>
    /// One criterion for the judge to grade.
    /// </summary>
    public class JudgeRequest
    {
        private int _Vote = 0;
        private string _Criterion = "";
        private string _Context = "";
        private string _Response = "";
        private string _RubricVersion = "1";

        /// <summary>
        /// The criterion in plain language. Never null.
        /// </summary>
        public string Criterion
        {
            get { return _Criterion; }
            set { _Criterion = value ?? ""; }
        }

        /// <summary>
        /// The material the response is about (source document, task), or empty.
        /// </summary>
        public string Context
        {
            get { return _Context; }
            set { _Context = value ?? ""; }
        }

        /// <summary>
        /// The response being graded. Never null.
        /// </summary>
        public string Response
        {
            get { return _Response; }
            set { _Response = value ?? ""; }
        }

        /// <summary>
        /// Rubric prompt version, recorded with the verdict.
        /// </summary>
        public string RubricVersion
        {
            get { return _RubricVersion; }
            set { _RubricVersion = value ?? "1"; }
        }

        /// <summary>
        /// Which of several independent verdicts this is, from 0. Default 0.
        /// Clamped to 0 or more.
        /// </summary>
        public int Vote
        {
            get { return _Vote; }
            set { _Vote = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries, time limits, sampling and pacing from the run, or null (the default) for the judge's own options. A custom
        /// judge should take a place from Policy.Pacer around each of its requests.
        /// </summary>
        public RequestPolicy? Policy { get; set; }

        /// <summary>
        /// Context of the request whose outcome is judged, or null (the default). The judge's own requests carry it with the
        /// purpose Judge.
        /// </summary>
        public RequestContext? Origin { get; set; }

        /// <summary>
        /// Gives room in the limits of the run, or null (the default) when they do not count the judge. A judge asks it before each
        /// request. The requests of a judge that does not ask are counted afterwards, from AttemptEnded, so such a judge can pass a
        /// limit with the requests in flight.
        /// </summary>
        public JudgeAllowance? Allowance { get; set; }

        /// <summary>
        /// Called with the measurement of each attempt, or null.
        /// </summary>
        public Action<AttemptMeasurement>? AttemptEnded { get; set; }
    }
}
