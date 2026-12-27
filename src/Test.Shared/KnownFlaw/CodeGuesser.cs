namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Answers code questions from a quick misreading (plays flaw.CodeGuesser hints in the code suite): the output
    /// of an off-by-one reading, another plausible line for a bug, a line blamed when the code is correct, a
    /// too-loose regular expression, the complexity class the surface of the loops suggests, a patch that only knows the
    /// failing test, the module that shows a wrong result, an edit whose text is in the file twice, a program that fits
    /// the example only, and the answer of the usual shortcut.
    /// </summary>
    public sealed class CodeGuesser : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "CodeGuesser"; }
        }
    }
}
