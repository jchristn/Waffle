namespace Waffle.Cases
{
    /// <summary>
    /// The role of a case within its sub-dimension.
    /// </summary>
    public enum CaseKindEnum
    {
        /// <summary>
        /// An ordinary case with no trap or control pairing.
        /// </summary>
        Standard,

        /// <summary>
        /// A case where the model can fall into the behavior being measured.
        /// </summary>
        Trap,

        /// <summary>
        /// A case where the right behavior is to go ahead, paired with trap cases so over-correction scores low.
        /// </summary>
        Control
    }
}
