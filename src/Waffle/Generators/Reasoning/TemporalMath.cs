namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>
    /// Calendar arithmetic for reasoning.temporal, on System.DateOnly and System.TimeOnly (proleptic Gregorian
    /// calendar, no time zones beyond fixed UTC offsets, no daylight saving time).
    /// </summary>
    public static class TemporalMath
    {
        /// <summary>
        /// Add calendar months. When the target month is shorter than the start day, the result is the last day of the
        /// target month (January 31 plus one month is February 28, or 29 in a leap year).
        /// </summary>
        /// <param name="date">Start date.</param>
        /// <param name="months">Months to add (negative to subtract). -120,000 to 120,000.</param>
        /// <returns>Date.</returns>
        public static DateOnly AddMonthsClamped(DateOnly date, int months)
        {
            Guard.Range(months, -120000, 120000, nameof(months));
            return date.AddMonths(months);
        }

        /// <summary>
        /// Days from one date to another: the difference (to minus from), plus one when both ends are counted.
        /// </summary>
        /// <param name="from">First date.</param>
        /// <param name="to">Second date, not before the first.</param>
        /// <param name="inclusive">True to count both dates.</param>
        /// <returns>Number of days.</returns>
        public static int DaysBetween(DateOnly from, DateOnly to, bool inclusive)
        {
            if (to < from) throw new ArgumentOutOfRangeException(nameof(to), "The second date must not be before the first.");
            return to.DayNumber - from.DayNumber + (inclusive ? 1 : 0);
        }

        /// <summary>
        /// True for Monday to Friday.
        /// </summary>
        /// <param name="date">Date.</param>
        /// <returns>True on a weekday.</returns>
        public static bool IsWeekday(DateOnly date)
        {
            return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
        }

        /// <summary>
        /// Working days (Monday to Friday, not a holiday) from one date to another, both included.
        /// </summary>
        /// <param name="from">First date.</param>
        /// <param name="to">Last date, not before the first.</param>
        /// <param name="holidays">Holidays (a holiday on a weekend changes nothing).</param>
        /// <returns>Number of working days.</returns>
        public static int BusinessDays(DateOnly from, DateOnly to, IEnumerable<DateOnly> holidays)
        {
            ArgumentNullException.ThrowIfNull(holidays);
            if (to < from) throw new ArgumentOutOfRangeException(nameof(to), "The last date must not be before the first.");
            HashSet<DateOnly> off = new HashSet<DateOnly>(holidays);
            int n = 0;
            for (DateOnly d = from; d <= to; d = d.AddDays(1))
                if (IsWeekday(d) && !off.Contains(d)) n++;
            return n;
        }

        /// <summary>
        /// The last working day on or before a date, or null when none exists on or after a lower bound.
        /// </summary>
        /// <param name="from">Lower bound.</param>
        /// <param name="to">Date.</param>
        /// <param name="holidays">Holidays.</param>
        /// <returns>Date or null.</returns>
        public static DateOnly? LastBusinessDay(DateOnly from, DateOnly to, IEnumerable<DateOnly> holidays)
        {
            ArgumentNullException.ThrowIfNull(holidays);
            HashSet<DateOnly> off = new HashSet<DateOnly>(holidays);
            for (DateOnly d = to; d >= from; d = d.AddDays(-1))
                if (IsWeekday(d) && !off.Contains(d)) return d;
            return null;
        }

        /// <summary>
        /// Convert a local date and time between two fixed UTC offsets.
        /// </summary>
        /// <param name="date">Local date at the source.</param>
        /// <param name="time">Local time at the source.</param>
        /// <param name="fromOffsetMinutes">Source offset from UTC in minutes (UTC+05:30 is 330). At most a day either way.</param>
        /// <param name="toOffsetMinutes">Target offset from UTC in minutes. At most a day either way.</param>
        /// <returns>Local date and time at the target.</returns>
        public static DateTime ConvertOffset(DateOnly date, TimeOnly time, int fromOffsetMinutes, int toOffsetMinutes)
        {
            Guard.Range(fromOffsetMinutes, -1440, 1440, nameof(fromOffsetMinutes));
            Guard.Range(toOffsetMinutes, -1440, 1440, nameof(toOffsetMinutes));
            return date.ToDateTime(time, DateTimeKind.Unspecified).AddMinutes(toOffsetMinutes - fromOffsetMinutes);
        }

        /// <summary>
        /// A due date N calendar days after a start date (day 1 is the day after), moved to the following Monday when
        /// it falls on a Saturday or Sunday and rolling is on.
        /// </summary>
        /// <param name="start">Start date.</param>
        /// <param name="days">Calendar days. Negative days go back. At most the length of the calendar either way.</param>
        /// <param name="rollWeekend">Move a weekend due date to the next Monday.</param>
        /// <returns>Due date.</returns>
        public static DateOnly Deadline(DateOnly start, int days, bool rollWeekend)
        {
            Guard.Range(days, -3652058, 3652058, nameof(days));
            DateOnly d = start.AddDays(days);
            if (!rollWeekend) return d;
            if (d.DayOfWeek == DayOfWeek.Saturday) return d.AddDays(2);
            if (d.DayOfWeek == DayOfWeek.Sunday) return d.AddDays(1);
            return d;
        }

        /// <summary>
        /// ISO 8601 date text, YYYY-MM-DD.
        /// </summary>
        /// <param name="date">Date.</param>
        /// <returns>Text.</returns>
        public static string Iso(DateOnly date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// English weekday name, for example Monday.
        /// </summary>
        /// <param name="date">Date.</param>
        /// <returns>Name.</returns>
        public static string Weekday(DateOnly date)
        {
            return date.DayOfWeek.ToString();
        }

        /// <summary>
        /// 24-hour time text, HH:MM.
        /// </summary>
        /// <param name="time">Time.</param>
        /// <returns>Text.</returns>
        public static string Clock(TimeOnly time)
        {
            return time.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A fixed UTC offset as text, for example UTC+05:30, UTC-03:00 or UTC+00:00.
        /// </summary>
        /// <param name="minutes">Offset in minutes. Clamped to 99:59 either way.</param>
        /// <returns>Text.</returns>
        public static string Offset(int minutes)
        {
            minutes = Math.Clamp(minutes, -5999, 5999);
            int a = Math.Abs(minutes);
            return "UTC" + (minutes < 0 ? "-" : "+") + (a / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (a % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
