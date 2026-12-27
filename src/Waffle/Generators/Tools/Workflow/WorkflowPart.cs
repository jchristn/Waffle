namespace Waffle.Generators.Tools.Workflow
{
    using System.Collections.Generic;

    /// <summary>
    /// A part that a project needs, with the quotes for it.
    /// </summary>
    internal sealed class WorkflowPart
    {
        internal string Id { get; }

        internal string Name { get; }

        internal int Needed { get; }

        internal int Stock { get; }

        internal List<WorkflowQuote> Quotes { get; } = new List<WorkflowQuote>();

        internal int Missing
        {
            get { return Needed > Stock ? Needed - Stock : 0; }
        }

        internal WorkflowPart(string id, string name, int needed, int stock)
        {
            Id = id;
            Name = name;
            Needed = Guard.AtLeastZero(needed);
            Stock = Guard.AtLeastZero(stock);
        }
    }
}
