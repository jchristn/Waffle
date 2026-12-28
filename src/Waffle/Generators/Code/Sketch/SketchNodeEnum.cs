namespace Waffle.Generators.Code.Sketch
{
    /// <summary>
    /// The kind of a node in a sketch program.
    /// </summary>
    public enum SketchNodeEnum
    {
        /// <summary>
        /// Whole number.
        /// </summary>
        Number,

        /// <summary>
        /// Text literal.
        /// </summary>
        Text,

        /// <summary>
        /// Variable.
        /// </summary>
        Name,

        /// <summary>
        /// List literal.
        /// </summary>
        List,

        /// <summary>
        /// Operator with two operands.
        /// </summary>
        Binary,

        /// <summary>
        /// Operator with one operand: "-" or "not".
        /// </summary>
        Unary,

        /// <summary>
        /// Call of a built-in or a sketch function.
        /// </summary>
        Call,

        /// <summary>
        /// Call of a method. The first child is the receiver.
        /// </summary>
        Method,

        /// <summary>
        /// Element of a list by index.
        /// </summary>
        Index,

        /// <summary>
        /// Assignment to a variable.
        /// </summary>
        Assign,

        /// <summary>
        /// Addition to a variable.
        /// </summary>
        AddAssign,

        /// <summary>
        /// An expression as a statement.
        /// </summary>
        Expression,

        /// <summary>
        /// Condition with an optional else branch.
        /// </summary>
        If,

        /// <summary>
        /// Loop over a range of whole numbers.
        /// </summary>
        ForRange,

        /// <summary>
        /// Loop over the elements of a list.
        /// </summary>
        ForEach,

        /// <summary>
        /// Loop while a condition holds: one child and a body.
        /// </summary>
        While,

        /// <summary>
        /// Return statement.
        /// </summary>
        Return,

        /// <summary>
        /// Function definition. The children are its parameters.
        /// </summary>
        Function
    }
}
