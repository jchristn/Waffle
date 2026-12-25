namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A resume record written by an executor.
    /// </summary>
    public class RunJournalEntry : IEntity
    {
        private string _Id = Ids.New(Ids.RunJournalEntry);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Epoch = 0;
        private string _Kind = "";
        private string _EntryKey = "";
        private string _Document = "";
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>jnl_</c>.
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
        /// Execution attempt.
        /// </summary>
        public int Epoch
        {
            get { return _Epoch; }
            set { _Epoch = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Record kind.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = Require.NotBlank(value); }
        }

        /// <summary>
        /// Key, unique within the run and kind.
        /// </summary>
        public string EntryKey
        {
            get { return _EntryKey; }
            set { _EntryKey = Require.NotBlank(value); }
        }

        /// <summary>
        /// Record as written by the executor.
        /// </summary>
        public string Document
        {
            get { return _Document; }
            set { _Document = value ?? ""; }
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
