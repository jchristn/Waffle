namespace Waffle.Generators.Code.Script
{
    /// <summary>
    /// One token with the number of its line.
    /// </summary>
    internal sealed class ScriptToken
    {
        internal ScriptTokenEnum Kind { get; }

        internal string Text { get; }

        internal int Line { get; }

        internal ScriptToken(ScriptTokenEnum kind, string text, int line)
        {
            Kind = Guard.Defined(kind);
            Text = text;
            Line = Guard.AtLeastZero(line);
        }
    }
}
