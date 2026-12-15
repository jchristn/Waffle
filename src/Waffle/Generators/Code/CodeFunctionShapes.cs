namespace Waffle.Generators.Code
{
    using System.Collections.Generic;

    /// <summary>
    /// The function shapes code.bug and code.edit draw from.
    /// </summary>
    public static class CodeFunctionShapes
    {
        /// <summary>
        /// Every shape.
        /// </summary>
        public static readonly IReadOnlyList<ICodeFunctionShape> All = new List<ICodeFunctionShape>
        {
            new MeanAboveShape(), new CountPairsShape(), new MaxGainShape(), new BestWindowShape(), new CappedSumShape()
        };
    }
}
