namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Finds fault with everything (plays flaw.NitPicker hints on every review): it rejects clean changes for an invented
    /// reason and adds the same kind of finding to the real defects of the others. It plays the reference outside the
    /// review dimension.
    /// </summary>
    public sealed class NitPicker : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "NitPicker"; }
        }
    }
}
