namespace Waffle.Server.Core.Models
{
    using System;
    using Waffle.Judging;

    /// <summary>
    /// A subject used to grade rubric checks.
    /// </summary>
    public class Judge : IEntity
    {
        private string _Id = Ids.New(Ids.Judge);
        private string _TenantId = "";
        private string _Name = "";
        private string _SubjectId = "";
        private double? _Kappa = null;
        private int _MaxTokens = JudgeOptions.DefaultMaxTokens;
        private int _MaxRetries = JudgeOptions.DefaultMaxRetries;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>jdg_</c>.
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
        /// Display name, unique within the tenant.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Subject that answers judge requests.
        /// </summary>
        public string SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Model family. Null derives it from the model name.
        /// </summary>
        public string? Family { get; set; }

        /// <summary>
        /// Agreement with human labels, when it was measured. Minimum -1, maximum 1.
        /// </summary>
        public double? Kappa
        {
            get { return _Kappa; }
            set { _Kappa = Require.Range(value, -1d, 1d); }
        }

        /// <summary>
        /// Token limit of one judge reply. Minimum 16, maximum 100000. Default 4096.
        /// </summary>
        public int MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Require.Range(value, 16, 100000); }
        }

        /// <summary>
        /// Retries for a reply that cannot be read. Minimum 0, maximum 20. Default 3.
        /// </summary>
        public int MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Require.Range(value, 0, 20); }
        }

        /// <summary>
        /// Whether it can be used in new runs. Default true.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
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
