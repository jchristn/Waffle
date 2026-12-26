namespace Waffle.Reporting
{
    using System;
    using System.Globalization;

    /// <summary>
    /// Amounts in US dollars as text. An amount too small for the digits shown says so instead of reading as zero.
    /// </summary>
    internal static class UsdText
    {
        // Any amount is valid. Always four digits after the point.
        internal static string Fixed(decimal usd)
        {
            return usd > 0 && usd < 0.0001m ? "less than $0.0001" : "$" + usd.ToString("0.0000", CultureInfo.InvariantCulture);
        }

        // Any amount is valid. Up to six digits after the point.
        internal static string Short(decimal usd)
        {
            return usd > 0 && usd < 0.000001m ? "less than $0.000001" : "$" + usd.ToString("0.######", CultureInfo.InvariantCulture);
        }
    }
}
