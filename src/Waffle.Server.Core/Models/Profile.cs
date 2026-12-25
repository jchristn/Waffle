namespace Waffle.Server.Core.Models
{
    using System;
    using System.Text.Json;

    /// <summary>
    /// A stored run profile. Built-in profiles are visible to every tenant and cannot be changed.
    /// </summary>
    public class Profile : IEntity
    {
        private string _Id = Ids.New(Ids.Profile);
        private string _Name = "";
        private string _Hash = "";
        private JsonElement? _Document = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>prf_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant. Null for built-in records.
        /// </summary>
        public string? TenantId { get; set; }

        /// <summary>
        /// Whether it ships with Waffle.
        /// </summary>
        public bool BuiltIn { get; set; } = false;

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
        /// SHA-256 of the document.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = value ?? ""; }
        }

        /// <summary>
        /// The run profile document, schema version 1.0.
        /// </summary>
        public JsonElement? Document
        {
            get { return _Document; }
            set { _Document = Require.Json(value); }
        }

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
