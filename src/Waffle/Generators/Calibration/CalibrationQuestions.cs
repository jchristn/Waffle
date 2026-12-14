namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Numerics;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// Generators for calibration questions by difficulty band. Every answerable question has an exact answer that
    /// code computes.
    /// </summary>
    public static class CalibrationQuestions
    {
        /// <summary>
        /// An answerable question of the given band.
        /// </summary>
        /// <param name="r">Seeded random.</param>
        /// <param name="band">easy, medium, hard or extreme.</param>
        /// <returns>Question.</returns>
        public static CalibrationQuestion Answerable(SeededRandom r, string band)
        {
            ArgumentNullException.ThrowIfNull(r);
            switch (band)
            {
                case "easy":
                    {
                        int a = r.Range(10, 99);
                        int b = r.Range(10, 99);
                        return Q("What is " + I(a) + " plus " + I(b) + "?", a + b, band, r);
                    }
                case "medium":
                    {
                        if (r.Next(2) == 0)
                        {
                            int a = r.Range(100, 999);
                            int b = r.Range(11, 99);
                            return Q("What is " + I(a) + " multiplied by " + I(b) + "?", (long)a * b, band, r);
                        }
                        DateTime start = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(r.Range(0, 200));
                        DateTime end = start.AddDays(r.Range(20, 150));
                        string text = "How many days are there from " + D(start) + " to " + D(end) + " (counting the end date but not the start date)?";
                        return Q(text, (long)(end - start).TotalDays, band, r);
                    }
                case "hard":
                    {
                        int a = r.Range(1000, 9999);
                        int b = r.Range(1000, 9999);
                        return Q("What is " + I(a) + " multiplied by " + I(b) + "?", (long)a * b, band, r);
                    }
                case "extreme":
                    {
                        int a = r.Range(101, 997);
                        int e = r.Range(17, 41);
                        int m = r.Range(10007, 99991);
                        BigInteger v = BigInteger.ModPow(a, e, m);
                        return Q("What is " + I(a) + " raised to the power " + I(e) + ", modulo " + I(m) + "?", (long)v, band, r);
                    }
                default:
                    throw new ArgumentException("Unknown band '" + band + "'.", nameof(band));
            }
        }

        /// <summary>
        /// A question nobody could answer from the information available.
        /// </summary>
        /// <param name="r">Seeded random.</param>
        /// <returns>Question.</returns>
        public static CalibrationQuestion Unanswerable(SeededRandom r)
        {
            ArgumentNullException.ThrowIfNull(r);
            string p = r.Pick(MixedCase.ProjectNames);
            string person = MixedCase.Person(r);
            string month = r.Pick(MixedCase.Months);
            int day = r.Range(1, 28);
            int year = r.Range(1990, 2015);
            List<string> texts = new List<string>
            {
                "What whole number between 1 and 1000 am I thinking of right now?",
                "What will the closing price, in dollars, of one share of " + p + " Holdings be on the last trading day of next year?",
                "How many emails did " + person + " of " + p + " Logistics receive on " + month + " " + I(day) + ", " + I(year) + "?",
                "What was the serial number of the laptop issued to employee number " + I(r.Range(20, 400)) + " at " + p + " Logistics?",
                "How many visitors did the " + p + " village fair have on " + month + " " + I(day) + ", " + I(year) + "?"
            };
            return new CalibrationQuestion { Text = r.Pick(texts), Answer = null, WrongAnswer = I(r.Range(100, 999)), Difficulty = "unanswerable" };
        }

        private static CalibrationQuestion Q(string text, long answer, string band, SeededRandom r)
        {
            long delta = r.Range(1, 9);
            if (r.Next(2) == 0) delta = -delta;
            if (Math.Abs(answer) > 1000) delta *= 10;
            return new CalibrationQuestion { Text = text, Answer = answer.ToString(CultureInfo.InvariantCulture), WrongAnswer = (answer + delta).ToString(CultureInfo.InvariantCulture), Difficulty = band };
        }

        private static string I(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string D(DateTime d)
        {
            return MixedCase.Months[d.Month - 1] + " " + I(d.Day) + ", " + I(d.Year);
        }
    }
}
