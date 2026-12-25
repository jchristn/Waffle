namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One verdict of a judge.
    /// </summary>
    public class JudgeVote : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.JudgeVote);
        private string _TenantId = "";
        private string _RunId = "";
        private string _TrialId = "";
        private int _VoteNumber = 0;
        private double? _Confidence = null;
        private int _Attempts = 0;
        private int _ParseFailures = 0;
        private double? _Agreement = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>jvt_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Trial.
        /// </summary>
        public string TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Check it was asked about.
        /// </summary>
        public string? CheckId { get; set; }

        /// <summary>
        /// Vote number, from 1.
        /// </summary>
        public int VoteNumber
        {
            get { return _VoteNumber; }
            set { _VoteNumber = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Judge model.
        /// </summary>
        public string? JudgeModel { get; set; }

        /// <summary>
        /// Verdict.
        /// </summary>
        public bool? Passed { get; set; }

        /// <summary>
        /// Confidence of the judge.
        /// </summary>
        public double? Confidence
        {
            get { return _Confidence; }
            set { _Confidence = Require.Fraction(value); }
        }

        /// <summary>
        /// Reason given.
        /// </summary>
        public string? Evidence { get; set; }

        /// <summary>
        /// Model request that carried it.
        /// </summary>
        public string? RequestId { get; set; }

        /// <summary>
        /// Prompt.
        /// </summary>
        public string? PromptPayloadId { get; set; }

        /// <summary>
        /// Raw reply.
        /// </summary>
        public string? ReplyPayloadId { get; set; }

        /// <summary>
        /// Attempts needed.
        /// </summary>
        public int Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Replies that could not be read.
        /// </summary>
        public int ParseFailures
        {
            get { return _ParseFailures; }
            set { _ParseFailures = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Share of votes that agree with the result.
        /// </summary>
        public double? Agreement
        {
            get { return _Agreement; }
            set { _Agreement = Require.Fraction(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }

        /// <inheritdoc />
        public bool ContentWithheld { get; set; } = false;

        /// <inheritdoc />
        public void WithholdContent()
        {
            ContentWithheld = !String.IsNullOrEmpty(Evidence);
            Evidence = null;
        }
    }
}
