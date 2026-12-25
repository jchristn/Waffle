namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A stored record.
    /// </summary>
    public interface IEntity
    {
        /// <summary>
        /// Id with a prefix for its kind.
        /// </summary>
        string Id { get; set; }

        /// <summary>
        /// When the record was created, in UTC.
        /// </summary>
        DateTime CreatedUtc { get; set; }
    }
}
