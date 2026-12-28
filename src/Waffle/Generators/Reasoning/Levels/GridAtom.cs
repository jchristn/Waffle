namespace Waffle.Generators.Reasoning.Levels
{
    /// <summary>
    /// The statement that two items of a grid puzzle belong to the same person, or that they do not. An item is a category times the
    /// number of people plus its place in the category; the people are category 0.
    /// </summary>
    internal sealed class GridAtom
    {
        internal GridAtom(int first, int second, bool same)
        {
            First = first;
            Second = second;
            Same = same;
        }

        internal int First { get; }

        internal int Second { get; }

        internal bool Same { get; }
    }
}
