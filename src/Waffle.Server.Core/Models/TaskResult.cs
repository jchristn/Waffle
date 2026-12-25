namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of a pack task.
    /// </summary>
    public class TaskResult : IEntity
    {
        private string _Id = Ids.New(Ids.TaskResult);
        private string _TenantId = "";
        private string _RunId = "";
        private string _PackName = "";
        private string _Task = "";
        private int _TrialNumber = 0;
        private string _Outcome = "";
        private double? _Score = null;
        private double? _DurationMs = null;
        private List<TaskMutant> _Mutants = new List<TaskMutant>();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>tsk_</c>.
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
        /// Stored pack.
        /// </summary>
        public string? PackId { get; set; }

        /// <summary>
        /// Pack.
        /// </summary>
        public string PackName
        {
            get { return _PackName; }
            set { _PackName = Require.NotBlank(value); }
        }

        /// <summary>
        /// Pack content hash.
        /// </summary>
        public string? PackHash { get; set; }

        /// <summary>
        /// Task id.
        /// </summary>
        public string Task
        {
            get { return _Task; }
            set { _Task = Require.NotBlank(value); }
        }

        /// <summary>
        /// Trial number, from 1.
        /// </summary>
        public int TrialNumber
        {
            get { return _TrialNumber; }
            set { _TrialNumber = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>passed</c>, <c>failed</c>, <c>couldNotRun</c> or <c>notGraded</c>.
        /// </summary>
        public string Outcome
        {
            get { return _Outcome; }
            set { _Outcome = value ?? ""; }
        }

        /// <summary>
        /// Score, 0 to 1.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Explanation.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Duration.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trial that holds its trace.
        /// </summary>
        public string? TrialId { get; set; }

        /// <summary>
        /// Deliberate mistakes the tests of the subject had to find. Default empty.
        /// </summary>
        public List<TaskMutant> Mutants
        {
            get { return _Mutants; }
            set { _Mutants = Require.NoNulls(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
