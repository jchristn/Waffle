namespace Test.Shared.Core
{
    using System;
    using System.Reflection;

    /// <summary>
    /// Stands in for an interface that a test must pass but that must never be used.
    /// </summary>
    public class NullProxy : DispatchProxy
    {
        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            throw new NotSupportedException("A method worked with its arguments before it checked them: " + targetMethod?.Name);
        }
    }
}
