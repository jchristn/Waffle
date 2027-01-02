namespace Waffle.Generators.Calibration
{
    using System;
    using System.Globalization;
    using System.Numerics;

    /// <summary>
    /// An exact chance or a part of one, as a fraction in lowest terms.
    /// </summary>
    internal readonly struct Odds
    {
        internal Odds(BigInteger top, BigInteger bottom)
        {
            if (top.Sign < 0) throw new ArgumentOutOfRangeException(nameof(top), top, "top must be at least 0.");
            if (bottom.Sign <= 0) throw new ArgumentOutOfRangeException(nameof(bottom), bottom, "bottom must be at least 1.");
            BigInteger common = BigInteger.GreatestCommonDivisor(top, bottom);
            Top = top / common;
            Bottom = bottom / common;
        }

        internal static Odds One
        {
            get { return new Odds(1, 1); }
        }

        internal BigInteger Top { get; }

        internal BigInteger Bottom { get; }

        internal double Share
        {
            get { return (double)Top / (double)Bottom; }
        }

        public static Odds operator +(Odds a, Odds b)
        {
            return new Odds(a.Top * b.Bottom + b.Top * a.Bottom, a.Bottom * b.Bottom);
        }

        public static Odds operator -(Odds a, Odds b)
        {
            return new Odds(a.Top * b.Bottom - b.Top * a.Bottom, a.Bottom * b.Bottom);
        }

        public static Odds operator *(Odds a, Odds b)
        {
            return new Odds(a.Top * b.Top, a.Bottom * b.Bottom);
        }

        public static Odds operator /(Odds a, Odds b)
        {
            return new Odds(a.Top * b.Bottom, a.Bottom * b.Top);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Top.ToString(CultureInfo.InvariantCulture) + "/" + Bottom.ToString(CultureInfo.InvariantCulture);
        }
    }
}
