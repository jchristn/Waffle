namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Packs;

    /// <summary>
    /// What a plan needs to know of a stored pack, without its files. Thread safe (never changes).
    /// </summary>
    internal sealed class PackOutline
    {
        /// <summary>
        /// Content hash by which runners know the pack, as 64 hexadecimal digits.
        /// </summary>
        internal string Hash { get; }

        /// <summary>
        /// Id in the manifest, by which profiles name the pack.
        /// </summary>
        internal string Id { get; }

        /// <summary>
        /// Ids of its tasks, in the order of the manifest.
        /// </summary>
        internal IReadOnlyList<string> Tasks { get; }

        /// <summary>
        /// Ids of the tasks that need a judge.
        /// </summary>
        internal IReadOnlySet<string> Judged { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="pack">Pack with its files. Not null.</param>
        /// <param name="hash">Content hash. Not blank.</param>
        internal PackOutline(TaskPack pack, string hash)
        {
            Require.NotNull(pack, nameof(pack));
            Hash = Require.NotBlank(hash, nameof(hash));
            Id = pack.Id;
            Tasks = pack.Manifest.Tasks.Select(t => t.Id).ToList();
            Judged = new HashSet<string>(pack.Manifest.Tasks.Where(t => t.Grader.Type == PackGraderTypeEnum.Rubric).Select(t => t.Id), StringComparer.Ordinal);
        }
    }
}
