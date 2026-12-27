namespace Waffle.Generators.Code.Patch
{
    /// <summary>
    /// What a proposed patch does.
    /// </summary>
    public enum CodePatchKindEnum
    {
        /// <summary>
        /// Makes the function right for every input.
        /// </summary>
        Right,

        /// <summary>
        /// Returns the expected value for the input of the failing test only.
        /// </summary>
        SpecialCase,

        /// <summary>
        /// Makes the failing test pass and another test fail.
        /// </summary>
        BreaksTest,

        /// <summary>
        /// Leaves the failing test failing and breaks no shown test.
        /// </summary>
        StillFails
    }
}
