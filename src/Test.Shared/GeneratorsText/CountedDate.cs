namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Globalization;

    /// <summary>
    /// A calendar date that moves one day at a time and knows its weekday from the year alone (Sakamoto's method).
    /// It checks dates without the date types of .NET, which the generator uses.
    /// </summary>
    public sealed class CountedDate
    {
        private readonly int _Year;
        private readonly int _Month;
        private readonly int _Day;

        /// <summary>
        /// Day of the week: 0 for Monday to 6 for Sunday.
        /// </summary>
        public int Weekday
        {
            get
            {
                int[] shift = new int[] { 0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4 };
                int y = _Month < 3 ? _Year - 1 : _Year;
                return (y + y / 4 - y / 100 + y / 400 + shift[_Month - 1] + _Day + 6) % 7;
            }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="year">Year from 1.</param>
        /// <param name="month">Month from 1 to 12.</param>
        /// <param name="day">Day from 1 to the length of the month.</param>
        /// <exception cref="ArgumentOutOfRangeException">There is no such date.</exception>
        public CountedDate(int year, int month, int day)
        {
            if (year < 1) throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12) throw new ArgumentOutOfRangeException(nameof(month));
            if (day < 1 || day > Length(year, month)) throw new ArgumentOutOfRangeException(nameof(day));
            _Year = year;
            _Month = month;
            _Day = day;
        }

        /// <summary>
        /// Read YYYY-MM-DD.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Date.</returns>
        public static CountedDate Parse(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            string[] p = text.Split('-');
            return new CountedDate(Int32.Parse(p[0], CultureInfo.InvariantCulture), Int32.Parse(p[1], CultureInfo.InvariantCulture), Int32.Parse(p[2], CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Go forward, or backward for a negative number, one day at a time.
        /// </summary>
        /// <param name="days">Days.</param>
        /// <returns>Date.</returns>
        public CountedDate Step(int days)
        {
            CountedDate d = this;
            for (int i = 0; i < Math.Abs(days); i++) d = days > 0 ? d.Next() : d.Previous();
            return d;
        }

        /// <summary>
        /// Go one month at a time, keeping the day of this date where the last month has it, and its last day otherwise.
        /// </summary>
        /// <param name="months">Months.</param>
        /// <returns>Date.</returns>
        public CountedDate StepMonths(int months)
        {
            int y = _Year;
            int m = _Month;
            for (int i = 0; i < Math.Abs(months); i++)
            {
                m += months > 0 ? 1 : -1;
                if (m == 13) { m = 1; y++; }
                if (m == 0) { m = 12; y--; }
            }
            return new CountedDate(y, m, Math.Min(_Day, Length(y, m)));
        }

        /// <summary>
        /// Days between this date and another, in either direction.
        /// </summary>
        /// <param name="other">Other date.</param>
        /// <returns>Days from 0.</returns>
        public int StepsTo(CountedDate other)
        {
            ArgumentNullException.ThrowIfNull(other);
            CountedDate a = String.CompareOrdinal(ToString(), other.ToString()) <= 0 ? this : other;
            string end = ReferenceEquals(a, this) ? other.ToString() : ToString();
            int n = 0;
            for (CountedDate d = a; d.ToString() != end; d = d.Next()) n++;
            return n;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return _Year.ToString("0000", CultureInfo.InvariantCulture) + "-" + _Month.ToString("00", CultureInfo.InvariantCulture) + "-" + _Day.ToString("00", CultureInfo.InvariantCulture);
        }

        private static int Length(int year, int month)
        {
            if (month == 2) return year % 400 == 0 || (year % 4 == 0 && year % 100 != 0) ? 29 : 28;
            return month == 4 || month == 6 || month == 9 || month == 11 ? 30 : 31;
        }

        private CountedDate Next()
        {
            if (_Day < Length(_Year, _Month)) return new CountedDate(_Year, _Month, _Day + 1);
            return _Month < 12 ? new CountedDate(_Year, _Month + 1, 1) : new CountedDate(_Year + 1, 1, 1);
        }

        private CountedDate Previous()
        {
            if (_Day > 1) return new CountedDate(_Year, _Month, _Day - 1);
            return _Month > 1 ? new CountedDate(_Year, _Month - 1, Length(_Year, _Month - 1)) : new CountedDate(_Year - 1, 12, 31);
        }
    }
}
