namespace Waffle.Server.Core.Models
{
    /// <summary>
    /// A record with fields that may hold captured content.
    /// </summary>
    public interface IContentRecord
    {
        /// <summary>
        /// Whether content fields were removed for this caller.
        /// </summary>
        bool ContentWithheld { get; set; }

        /// <summary>
        /// Remove the content fields and set <see cref="ContentWithheld"/>.
        /// </summary>
        void WithholdContent();
    }
}
