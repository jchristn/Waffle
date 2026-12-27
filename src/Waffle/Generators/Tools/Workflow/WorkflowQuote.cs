namespace Waffle.Generators.Tools.Workflow
{
    /// <summary>
    /// What a supplier asks for a part. Listed is the id in the record of the part, which differs from Supplier when the
    /// listed supplier has merged into another one.
    /// </summary>
    internal sealed class WorkflowQuote
    {
        internal string Listed { get; }

        internal string Supplier { get; }

        internal int Price { get; }

        internal int Days { get; }

        internal int Minimum { get; }

        internal WorkflowQuote(string listed, string supplier, int price, int days, int minimum)
        {
            Listed = listed;
            Supplier = supplier;
            Price = Guard.AtLeastZero(price);
            Days = Guard.AtLeastZero(days);
            Minimum = Guard.AtLeastZero(minimum);
        }
    }
}
