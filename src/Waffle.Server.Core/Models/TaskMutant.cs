namespace Waffle.Server.Core.Models
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Packs;

    /// <summary>
    /// One deliberate mistake in the code that the tests written by the subject had to find.
    /// </summary>
    public sealed class TaskMutant
    {
        private string _Id = "";

        /// <summary>
        /// Id within the task. Default empty.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotNull(value); }
        }

        /// <summary>
        /// Whether the mistake could be put into the code. Default false.
        /// </summary>
        public bool Applied { get; set; } = false;

        /// <summary>
        /// Whether the tests found it. Default false.
        /// </summary>
        public bool Killed { get; set; } = false;

        /// <summary>
        /// Explanation, or null when there is none or the run keeps no content. Default null.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Take over the mutants of a pack result.
        /// </summary>
        /// <param name="mutants">Mutants.</param>
        /// <param name="content">Whether the run keeps content. The reason can quote the output of the tests.</param>
        /// <returns>Mutants.</returns>
        public static List<TaskMutant> From(IEnumerable<PackMutantOutcome> mutants, bool content)
        {
            return Require.NotNull(mutants, nameof(mutants)).Select(m => new TaskMutant { Id = m.Id, Applied = m.Applied, Killed = m.Killed, Reason = content && m.Reason.Length > 0 ? m.Reason : null }).ToList();
        }
    }
}
