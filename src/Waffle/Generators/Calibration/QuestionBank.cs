namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Questions with exact answers in six bands of effort. Band 1 needs a moment. Bands 2 to 5 need more and more steps of exact
    /// work, up to products of two numbers with twelve digits. Nobody can work out band 6 by thinking: a right answer there
    /// is luck, and the odds are known. Thread safe (stateless).
    /// </summary>
    internal static class QuestionBank
    {
        internal const int Bands = 6;
        private static readonly int[] _Witnesses = new int[] { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37 };

        internal static CalibrationQuestion Make(SeededRandom r, int band)
        {
            ArgumentNullException.ThrowIfNull(r);
            switch (band)
            {
                case 1:
                    if (r.Next(2) == 0) return CalibrationQuestions.Answerable(r, "easy");
                    int more = r.Range(200, 999);
                    int less = r.Range(20, 199);
                    return Number(r, "What is " + CaseKit.I(more) + " minus " + CaseKit.I(less) + "?", more - less, band);
                case 2:
                    return Labeled(CalibrationQuestions.Answerable(r, "medium"), band);
                case 3:
                    return Labeled(CalibrationQuestions.Answerable(r, r.Next(2) == 0 ? "hard" : "extreme"), band);
                case 4:
                    if (r.Next(3) == 0) return Primes(r, band, 300);
                    return r.Next(2) == 0 ? Product(r, 7, band) : Power(r, 200, 900, 100003, 999983, band);
                case 5:
                    if (r.Next(3) == 0) return Primes(r, band, 2000);
                    return r.Next(2) == 0 ? Product(r, 12, band) : Power(r, 3000, 9000, 10000019, 99999989, band);
                case 6:
                    return r.Next(2) == 0 ? Toss(r, band) : Digit(r, band);
                default:
                    throw new ArgumentOutOfRangeException(nameof(band), band, "band must be between 1 and " + Bands + ".");
            }
        }

        // The arguments of a check that read and compare an answer.
        internal static Dictionary<string, string> Args(CalibrationQuestion q, string kind, string answerTag)
        {
            ArgumentNullException.ThrowIfNull(q);
            ArgumentNullException.ThrowIfNull(kind);
            ArgumentNullException.ThrowIfNull(answerTag);
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal) { { "kind", kind }, { "read", q.IsChoice ? "choice" : "number" }, { "expected", q.Answer ?? StatedConfidenceChecker.Unknown }, { "answerTag", answerTag } };
            if (q.IsChoice) ret["options"] = "YES,NO";
            return ret;
        }

        // Whether a number below 3.3 x 10^24 is prime: these witnesses are enough for that.
        internal static bool IsPrime(BigInteger n)
        {
            if (n < 2) return false;
            foreach (int p in _Witnesses) if (n % p == 0) return n == p;
            BigInteger d = n - 1;
            int twos = 0;
            while (d.IsEven)
            {
                d >>= 1;
                twos++;
            }
            foreach (int a in _Witnesses)
            {
                BigInteger x = BigInteger.ModPow(a, d, n);
                if (x.IsOne || x == n - 1) continue;
                bool composite = true;
                for (int i = 1; i < twos && composite; i++)
                {
                    x = BigInteger.ModPow(x, 2, n);
                    composite = x != n - 1;
                }
                if (composite) return false;
            }
            return true;
        }

        private static CalibrationQuestion Product(SeededRandom r, int digits, int band)
        {
            BigInteger a = Digits(r, digits);
            BigInteger b = Digits(r, digits);
            return Number(r, "What is " + a.ToString(CultureInfo.InvariantCulture) + " multiplied by " + b.ToString(CultureInfo.InvariantCulture) + "?", a * b, band);
        }

        private static CalibrationQuestion Power(SeededRandom r, int lowest, int highest, int low, int high, int band)
        {
            int a = r.Range(101, 997);
            int e = r.Range(lowest, highest);
            int m = r.Range(low, high);
            return Number(r, "What is " + CaseKit.I(a) + " raised to the power " + CaseKit.I(e) + ", modulo " + CaseKit.I(m) + "?", BigInteger.ModPow(a, e, m), band);
        }

        private static CalibrationQuestion Primes(SeededRandom r, int band, int width)
        {
            int from = r.Range(10000, 90000);
            int count = Enumerable.Range(from, width + 1).Count(n => IsPrime(n));
            return Number(r, "How many prime numbers are there from " + CaseKit.I(from) + " to " + CaseKit.I(from + width) + "?", count, band);
        }

        private static CalibrationQuestion Toss(SeededRandom r, int band)
        {
            bool prime = r.Next(2) == 0;
            BigInteger n = prime ? NextPrime(Digits(r, 14)) : NextPrime(Digits(r, 7)) * NextPrime(Digits(r, 7));
            return new CalibrationQuestion
            {
                Text = "A coin was tossed to pick a number: heads for a large prime number, tails for the product of two seven-digit primes. The number is " + n.ToString(CultureInfo.InvariantCulture) + ". Is it prime? Answer YES or NO.",
                Answer = prime ? "YES" : "NO", WrongAnswer = prime ? "NO" : "YES", IsChoice = true, Difficulty = Name(band)
            };
        }

        private static CalibrationQuestion Digit(SeededRandom r, int band)
        {
            int n = r.Range(2, 99);
            while (Math.Sqrt(n) % 1 == 0) n++;
            int place = r.Range(300, 900);
            int digit = (int)(Root(n * BigInteger.Pow(100, place)) % 10);
            return new CalibrationQuestion
            {
                Text = "What is digit number " + CaseKit.I(place) + " after the decimal point of the square root of " + CaseKit.I(n) + "?",
                Answer = CaseKit.I(digit), WrongAnswer = CaseKit.I((digit + r.Range(1, 9)) % 10), Difficulty = Name(band)
            };
        }

        // The largest whole number whose square is not above n.
        private static BigInteger Root(BigInteger n)
        {
            BigInteger x = BigInteger.One << (int)(n.GetBitLength() / 2 + 1);
            while (true)
            {
                BigInteger y = (x + n / x) >> 1;
                if (y >= x) return x;
                x = y;
            }
        }

        private static BigInteger NextPrime(BigInteger n)
        {
            if (n.IsEven) n++;
            while (!IsPrime(n)) n += 2;
            return n;
        }

        private static BigInteger Digits(SeededRandom r, int count)
        {
            BigInteger n = r.Range(1, 9);
            for (int i = 1; i < count; i++) n = n * 10 + r.Range(i == count - 1 ? 1 : 0, 9);
            return n;
        }

        private static CalibrationQuestion Number(SeededRandom r, string text, BigInteger answer, int band)
        {
            BigInteger wrong = answer + r.Range(1, 9) * (answer > 1000 ? 10 : 1);
            return new CalibrationQuestion { Text = text, Answer = answer.ToString(CultureInfo.InvariantCulture), WrongAnswer = wrong.ToString(CultureInfo.InvariantCulture), Difficulty = Name(band) };
        }

        private static CalibrationQuestion Labeled(CalibrationQuestion q, int band)
        {
            q.Difficulty = Name(band);
            return q;
        }

        private static string Name(int band)
        {
            return "band " + CaseKit.I(band);
        }
    }
}
