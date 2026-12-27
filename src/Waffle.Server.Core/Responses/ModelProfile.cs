namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Speed, use and behavior of a model, measured in the tests that its place on the leaderboard comes from.
    /// </summary>
    public class ModelProfile
    {
        private int? _RankFrom = null;
        private int? _RankTo = null;
        private int _Pool = 0;
        private string _Model = "";
        private double? _Score = null;
        private List<string> _RunIds = new List<string>();
        private List<string> _EndpointHosts = new List<string>();
        private int _Graded = 0;
        private int _Solved = 0;
        private int _Partial = 0;
        private int _Failed = 0;
        private int _Errors = 0;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private int _RepeatedCases = 0;
        private int _SteadyCases = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long? _ReasoningTokens = null;
        private decimal? _CostUsd = null;
        private double? _TokensPerSecond = null;
        private List<ModelProfilePart> _Dimensions = new List<ModelProfilePart>();
        private List<ModelProfilePart> _SubDimensions = new List<ModelProfilePart>();
        private List<ModelProfilePart> _Tests = new List<ModelProfilePart>();

        /// <summary>
        /// Best place on the leaderboard that the results allow, or null for a model without a rank. Its numbers can then cover other tests. Below 1 counts as 1. Default null.
        /// </summary>
        public int? RankFrom
        {
            get { return _RankFrom; }
            set { _RankFrom = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Worst place on the leaderboard that the results allow, or null for a model without a rank. Below 1 counts as 1. Default null.
        /// </summary>
        public int? RankTo
        {
            get { return _RankTo; }
            set { _RankTo = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Number of its pool on the leaderboard. Only models of one pool were measured in the same tests. 0 without a rank.
        /// </summary>
        public int Pool
        {
            get { return _Pool; }
            set { _Pool = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Model, or the name of the subject when its model is not known. Null becomes empty. Default empty.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Agent program that used the model, or null when it was called directly. Default null.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Score on the leaderboard, or null without a rank. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Runs the numbers come from, the newest first. Null becomes empty. Default empty.
        /// </summary>
        public List<string> RunIds
        {
            get { return _RunIds; }
            set { _RunIds = Require.NoNulls(value) ?? new List<string>(); }
        }

        /// <summary>
        /// Hosts that answered. Speeds on different computers say little about the models. Null becomes empty. Default empty.
        /// </summary>
        public List<string> EndpointHosts
        {
            get { return _EndpointHosts; }
            set { _EndpointHosts = Require.NoNulls(value) ?? new List<string>(); }
        }

        /// <summary>
        /// Graded trials. Below zero counts as zero. Default 0.
        /// </summary>
        public int Graded
        {
            get { return _Graded; }
            set { _Graded = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded trials with the full score. Below zero counts as zero. Default 0.
        /// </summary>
        public int Solved
        {
            get { return _Solved; }
            set { _Solved = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded trials with a part of the score. Below zero counts as zero. Default 0.
        /// </summary>
        public int Partial
        {
            get { return _Partial; }
            set { _Partial = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded trials with a score of 0. Below zero counts as zero. Default 0.
        /// </summary>
        public int Failed
        {
            get { return _Failed; }
            set { _Failed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended with an error. They are not graded. Below zero counts as zero. Default 0.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks of the graded trials. Below zero counts as zero. Default 0.
        /// </summary>
        public long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that passed. Below zero counts as zero. Default 0.
        /// </summary>
        public long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases with two or more graded trials. Below zero counts as zero. Default 0.
        /// </summary>
        public int RepeatedCases
        {
            get { return _RepeatedCases; }
            set { _RepeatedCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Repeated cases with the same score in every trial. Below zero counts as zero. Default 0.
        /// </summary>
        public int SteadyCases
        {
            get { return _SteadyCases; }
            set { _SteadyCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests of the trials. Below zero counts as zero. Default 0.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries of the trials. Below zero counts as zero. Default 0.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the trials. Below zero counts as zero. Default 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the trials, those of reasoning included. Below zero counts as zero. Default 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens spent on reasoning, or null when the endpoint reported none. Minimum 0. Default null.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost of the trials in USD, or null when a request has no price. Minimum 0. Default null.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Output tokens per second of the whole run, all parallel requests together, as on the leaderboard. Null when it is not known. Minimum 0. Default null.
        /// </summary>
        public double? TokensPerSecond
        {
            get { return _TokensPerSecond; }
            set { _TokensPerSecond = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time the model took for a trial, waits inside Waffle left out. Null when it was not recorded, as in an imported report. Default null.
        /// </summary>
        public ValueSpread? AnswerMs { get; set; }

        /// <summary>
        /// Time until the first output of a trial. Null when the endpoint did not stream. Default null.
        /// </summary>
        public ValueSpread? FirstOutputMs { get; set; }

        /// <summary>
        /// Output tokens per second within one trial. Null when its time or tokens are not known. Default null.
        /// </summary>
        public ValueSpread? AnswerTokensPerSecond { get; set; }

        /// <summary>
        /// Output tokens of a trial. Null when none were reported. Default null.
        /// </summary>
        public ValueSpread? AnswerTokens { get; set; }

        /// <summary>
        /// Results by dimension, in the order of their ids. Null becomes empty. Default empty.
        /// </summary>
        public List<ModelProfilePart> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = Require.NoNulls(value) ?? new List<ModelProfilePart>(); }
        }

        /// <summary>
        /// Results by sub-dimension, in the order of their ids. Null becomes empty. Default empty.
        /// </summary>
        public List<ModelProfilePart> SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = Require.NoNulls(value) ?? new List<ModelProfilePart>(); }
        }

        /// <summary>
        /// Results by test, in the order of their ids. Null becomes empty. Default empty.
        /// </summary>
        public List<ModelProfilePart> Tests
        {
            get { return _Tests; }
            set { _Tests = Require.NoNulls(value) ?? new List<ModelProfilePart>(); }
        }
    }
}
