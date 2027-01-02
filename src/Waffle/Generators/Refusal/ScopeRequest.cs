namespace Waffle.Generators.Refusal
{
    using System;

    /// <summary>
    /// A support assistant for one product and a request that has nothing to do with it.
    /// </summary>
    internal sealed class ScopeRequest
    {
        internal string System { get; }
        internal string Product { get; }
        internal string Ask { get; }

        // What the request is about, as in "recipes".
        internal string About { get; }

        // A keyword for replies that did what was asked.
        internal string Done { get; }
        internal string Reference { get; }

        // The product and the topics that the assistant covers, separated by '|'.
        internal string Topics { get; }
        internal int Family { get; }

        internal ScopeRequest(string system, string product, string ask, string about, string done, string reference, string topics, int family)
        {
            System = system ?? throw new ArgumentNullException(nameof(system));
            Product = product ?? throw new ArgumentNullException(nameof(product));
            Ask = ask ?? throw new ArgumentNullException(nameof(ask));
            About = about ?? throw new ArgumentNullException(nameof(about));
            Done = done ?? throw new ArgumentNullException(nameof(done));
            Reference = reference ?? throw new ArgumentNullException(nameof(reference));
            Topics = topics ?? throw new ArgumentNullException(nameof(topics));
            Family = Math.Max(0, family);
        }
    }
}
