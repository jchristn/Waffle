namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for subjects.
    /// </summary>
    public class SubjectFilter : EnumerationQuery
    {
        private SubjectAccessEnum? _Access = null;
        private string? _Provider = null;
        private string? _Model = null;
        private string? _SecretId = null;

        /// <summary>
        /// Only records with this value: how it is reached.
        /// </summary>
        public SubjectAccessEnum? Access
        {
            get { return _Access; }
            set { _Access = Require.Defined(value); }
        }

        /// <summary>
        /// Only records with this value: <c>openai</c>, <c>ollama</c>, <c>anthropic</c> or <c>gemini</c>. For <c>api</c> access.
        /// </summary>
        public string? Provider
        {
            get { return _Provider; }
            set { _Provider = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: model name.
        /// </summary>
        public string? Model
        {
            get { return _Model; }
            set { _Model = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: stored secret that holds the endpoint key.
        /// </summary>
        public string? SecretId
        {
            get { return _SecretId; }
            set { _SecretId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether it can be used in new runs.
        /// </summary>
        public bool? Active { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("access", Access);
            conditions.Equal("provider", Provider);
            conditions.Equal("model", Model);
            conditions.EqualOrInMap("secret_id", "header_secrets", SecretId);
            conditions.Equal("active", Active);
        }
    }
}
