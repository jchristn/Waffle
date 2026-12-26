namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Judge to create or change.
    /// </summary>
    public class JudgeRequestBody
    {
        private string? _Name = null;
        private string? _Description = null;
        private string? _SubjectId = null;
        private string? _Family = null;
        private double? _Kappa = null;
        private int? _MaxTokens = null;
        private int? _MaxRetries = null;

        /// <summary>
        /// Display name. Required to create.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// Subject of the same tenant with <c>api</c> access. Required to create.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Model family.
        /// </summary>
        public string? Family
        {
            get { return _Family; }
            set { _Family = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Agreement with human labels. Minimum -1, maximum 1.
        /// </summary>
        public double? Kappa
        {
            get { return _Kappa; }
            set { _Kappa = Require.Range(value, -1d, 1d); }
        }

        /// <summary>
        /// Token limit of one reply. Minimum 16, maximum 100000. Default 4096.
        /// </summary>
        public int? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Require.Range(value, 16, 100000); }
        }

        /// <summary>
        /// Retries for a reply that cannot be read. Minimum 0, maximum 20. Default 3.
        /// </summary>
        public int? MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Require.Range(value, 0, 20); }
        }

        /// <summary>
        /// Whether it can be used in new runs.
        /// </summary>
        public bool? Active { get; set; }
    }
}
