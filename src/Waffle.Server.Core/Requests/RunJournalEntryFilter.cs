namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for run journal.
    /// </summary>
    public class RunJournalEntryFilter : EnumerationQuery
    {
        private IReadOnlyList<string>? _Kinds = null;

        /// <summary>
        /// Only entries of these kinds. Null, the default, gives all. Not empty, and no kind is blank.
        /// </summary>
        internal IReadOnlyList<string>? Kinds
        {
            get { return _Kinds; }
            set
            {
                if (value != null) Require.Range(value.Count, 1, 100, nameof(Kinds));
                _Kinds = value?.Select(k => Require.NotBlank(k, nameof(Kinds))).ToList();
            }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            if (_Kinds != null) conditions.In("kind", _Kinds);
        }
    }
}
