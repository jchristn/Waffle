namespace Waffle.Generators.Code.Script
{
    /// <summary>
    /// Kinds of nodes of a script.
    /// </summary>
    internal enum ScriptNodeEnum
    {
        /// <summary>
        /// Whole or decimal number in Value.
        /// </summary>
        Number,

        /// <summary>
        /// Text.
        /// </summary>
        Text,

        /// <summary>
        /// True, False or None in Value.
        /// </summary>
        Constant,

        /// <summary>
        /// Name in Text.
        /// </summary>
        Name,

        /// <summary>
        /// List of the children.
        /// </summary>
        List,

        /// <summary>
        /// Tuple of the children.
        /// </summary>
        Tuple,

        /// <summary>
        /// Keys and values in turn.
        /// </summary>
        Dict,

        /// <summary>
        /// Set of the children.
        /// </summary>
        Set,

        /// <summary>
        /// Operator Text on one child.
        /// </summary>
        Unary,

        /// <summary>
        /// Operator Text on two children.
        /// </summary>
        Binary,

        /// <summary>
        /// Chain of comparisons; the operators are in Text, separated by commas.
        /// </summary>
        Compare,

        /// <summary>
        /// Children joined by and.
        /// </summary>
        And,

        /// <summary>
        /// Children joined by or.
        /// </summary>
        Or,

        /// <summary>
        /// Value, condition and other value.
        /// </summary>
        Choice,

        /// <summary>
        /// Called value, arguments and Keyword nodes.
        /// </summary>
        Call,

        /// <summary>
        /// Named argument Text.
        /// </summary>
        Keyword,

        /// <summary>
        /// Member Text of the child.
        /// </summary>
        Attribute,

        /// <summary>
        /// Item of the first child at the second.
        /// </summary>
        Index,

        /// <summary>
        /// Start, end and step, each maybe None.
        /// </summary>
        Slice,

        /// <summary>
        /// Parameters in Children, result in Body.
        /// </summary>
        Lambda,

        /// <summary>
        /// Text is list, set, dict or generator. The For nodes are in Body, the element in Children.
        /// </summary>
        Comprehension,

        /// <summary>
        /// Function Text with Parameter children.
        /// </summary>
        Function,

        /// <summary>
        /// Parameter Text with a default as child.
        /// </summary>
        Parameter,

        /// <summary>
        /// Result.
        /// </summary>
        Return,

        /// <summary>
        /// Condition; Body and Otherwise.
        /// </summary>
        If,

        /// <summary>
        /// Condition; Body and Otherwise.
        /// </summary>
        While,

        /// <summary>
        /// Target, values and, in a comprehension, conditions; Body and Otherwise.
        /// </summary>
        For,

        /// <summary>
        /// Leaves a loop.
        /// </summary>
        Break,

        /// <summary>
        /// Goes on with the next round of a loop.
        /// </summary>
        Continue,

        /// <summary>
        /// Does nothing.
        /// </summary>
        Pass,

        /// <summary>
        /// Targets, then the value.
        /// </summary>
        Assign,

        /// <summary>
        /// Operator Text, target and value.
        /// </summary>
        Change,

        /// <summary>
        /// A value that is not used.
        /// </summary>
        Expression,

        /// <summary>
        /// Names, separated by commas, that belong to a function around this one.
        /// </summary>
        Outer,

        /// <summary>
        /// Removes an item.
        /// </summary>
        Delete,

        /// <summary>
        /// The items of the child, in place of one value; as a target, the values that no other name takes.
        /// </summary>
        Star,

        /// <summary>
        /// Stores the second child under the name of the first one and has it as value.
        /// </summary>
        Named
    }
}
