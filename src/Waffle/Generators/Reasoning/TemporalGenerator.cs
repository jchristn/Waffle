namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Reasoning.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.temporal: date and time arithmetic with "today" stated in the prompt, so every answer is fixed. Seven
    /// question kinds, chosen by variant: add or subtract days; add weeks or months (month-end clamping stated);
    /// weekday of a date; days between two dates (inclusive or difference, stated); working days with listed holidays;
    /// a meeting time converted between fixed UTC offsets; a due date with a weekend roll. Start dates lean toward
    /// month ends and leap-year Februaries. Answers come from TemporalMath (System.DateOnly) and are graded with
    /// exactAnswer on ISO dates (YYYY-MM-DD), English weekday names, numbers or 24-hour times.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class TemporalGenerator : ICaseGenerator
    {
        private const string _System = "You are a careful assistant. Work with the calendar exactly as stated in the question.";

        private static readonly IReadOnlyList<string> _Cities = new List<string>
        {
            "Pune", "Tokyo", "Singapore", "Kathmandu", "Reykjavik", "Nairobi", "Bogota", "Lima", "Phoenix", "Honolulu",
            "Buenos Aires", "Jakarta", "Dubai", "Brisbane", "Manila", "Accra", "Karachi", "Dhaka", "Seoul", "Riyadh",
            "Lagos", "Johannesburg", "Darwin", "Montevideo"
        };

        private static readonly IReadOnlyList<int> _Offsets = new List<int>
        {
            330, 540, 480, 345, 0, 180, -300, -300, -420, -600,
            -180, 420, 240, 600, 480, 0, 300, 360, 540, 180,
            60, 120, 570, -180
        };

        private static readonly IReadOnlyList<string> _Events = new List<string>
        {
            "exhibition", "training course", "festival", "conference", "maintenance window", "trial period", "rental", "audit",
            "hackathon", "sprint", "field study", "workshop series"
        };

        private static readonly IReadOnlyList<string> _Starts = new List<string>
        {
            "A notice arrives", "An invoice is issued", "A contract is signed", "A complaint is filed", "A permit is granted",
            "A purchase order is placed", "A warranty claim is opened", "A tender is published"
        };

        private static readonly IReadOnlyList<string> _Dues = new List<string>
        {
            "The reply", "Payment", "The first report", "The answer to it", "The site inspection", "Delivery", "The decision", "Every bid"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningTemporal"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { DatePlans.Case(context, level) };
            int kind = level > 0 ? LevelKit.Turn(context, 7) : ((context.Variant % 7) + 7) % 7;
            DateOnly today = Date(context);
            CaseInstance c;
            switch (kind)
            {
                case 0: c = AddDays(context, today); break;
                case 1: c = AddWeeksOrMonths(context, today); break;
                case 2: c = WeekdayOf(context, today); break;
                case 3: c = Between(context, today); break;
                case 4: c = Business(context, today); break;
                case 5: c = Zones(context, today); break;
                default: c = Due(context, today); break;
            }
            c.Parameters["kind"] = Kinds[kind];
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["today"] = TemporalMath.Iso(today);
            return new List<CaseInstance> { c };
        }

        /// <summary>
        /// The question kinds, in variant order.
        /// </summary>
        public static readonly IReadOnlyList<string> Kinds = new List<string> { "addDays", "addMonths", "weekday", "between", "business", "zones", "deadline" };

        private static DateOnly Date(GeneratorContext ctx)
        {
            int year = ctx.Random.Range(2024, 2036);
            int roll = ctx.Random.Next(10);
            if (roll < 2)
            {
                int leap = 2024 + 4 * ctx.Random.Next(4);
                return new DateOnly(leap, 2, ctx.Random.Range(20, 29));
            }
            int month = ctx.Random.Range(1, 12);
            int last = DateTime.DaysInMonth(year, month);
            if (roll < 6) return new DateOnly(year, month, ctx.Random.Range(Math.Max(1, last - 3), last));
            return new DateOnly(year, month, ctx.Random.Range(1, last));
        }

        private static string Today(DateOnly today)
        {
            return "Today is " + TemporalMath.Weekday(today) + ", " + TemporalMath.Iso(today) + ".";
        }

        private static CaseInstance Make(GeneratorContext ctx, string question, string format, string work, string answers, List<CheckSpec> checks)
        {
            string prompt = question + "\n\n" + format;
            CaseInstance c = CaseKit.Single(ctx, null, _System, prompt, work.TrimEnd() + "\n" + answers);
            CaseKit.Grader(c, "exactAnswer", checks.ToArray());
            return c;
        }

        private static CaseInstance AddDays(GeneratorContext ctx, DateOnly today)
        {
            int n = ctx.Random.Range(2, 420);
            bool back = ctx.Random.Next(3) == 0;
            DateOnly target = today.AddDays(back ? -n : n);
            string ask = back
                ? ctx.Random.Pick(new List<string> { "What was the date " + n + " days ago?", "A backup was taken exactly " + n + " days before today. On what date was it taken?" })
                : ctx.Random.Pick(new List<string> { "What is the date " + n + " days from today?", "A shipment arrives exactly " + n + " days after today. On what date does it arrive?", "A licence expires " + n + " days from today. What is the expiry date?" });
            string work = TemporalMath.Iso(today) + (back ? " - " : " + ") + n + " days = " + TemporalMath.Iso(target) + ", a " + TemporalMath.Weekday(target) + ".";
            return Make(ctx, Today(today) + " " + ask, "Give the date as YYYY-MM-DD on a final line 'ANSWER: <date>' and its day of the week on a line 'WEEKDAY: <day>'.",
                work, "WEEKDAY: " + TemporalMath.Weekday(target) + "\nANSWER: " + TemporalMath.Iso(target),
                new List<CheckSpec> { CaseKit.Exact("date", null, TemporalMath.Iso(target)), CaseKit.Exact("weekday", "WEEKDAY", TemporalMath.Weekday(target)) });
        }

        private static CaseInstance AddWeeksOrMonths(GeneratorContext ctx, DateOnly today)
        {
            bool months = ctx.Random.Next(10) < 7;
            bool back = ctx.Random.Next(4) == 0;
            int n = months ? ctx.Random.Range(1, 30) : ctx.Random.Range(2, 80);
            DateOnly target = months ? TemporalMath.AddMonthsClamped(today, back ? -n : n) : today.AddDays((back ? -7 : 7) * n);
            string unit = months ? (n == 1 ? "month" : "months") : "weeks";
            string ask = back
                ? "What was the date exactly " + n + " " + unit + " before today?"
                : ctx.Random.Pick(new List<string> { "What is the date exactly " + n + " " + unit + " from today?", "A subscription renews exactly " + n + " " + unit + " after today. On what date does it renew?" });
            string rule = months ? " Count calendar months: keep the day of the month, and if the resulting month is shorter, use its last day (one month after January 31 is the last day of February)." : "";
            string work = months
                ? TemporalMath.Iso(today) + (back ? " - " : " + ") + n + " " + unit + " = " + TemporalMath.Iso(target) + (target.Day != today.Day ? " (clamped to the last day of the month)" : "") + ", a " + TemporalMath.Weekday(target) + "."
                : TemporalMath.Iso(today) + (back ? " - " : " + ") + n + " x 7 = " + (7 * n) + " days = " + TemporalMath.Iso(target) + ", a " + TemporalMath.Weekday(target) + ".";
            CaseInstance c = Make(ctx, Today(today) + " " + ask + rule, "Give the date as YYYY-MM-DD on a final line 'ANSWER: <date>' and its day of the week on a line 'WEEKDAY: <day>'.",
                work, "WEEKDAY: " + TemporalMath.Weekday(target) + "\nANSWER: " + TemporalMath.Iso(target),
                new List<CheckSpec> { CaseKit.Exact("date", null, TemporalMath.Iso(target)), CaseKit.Exact("weekday", "WEEKDAY", TemporalMath.Weekday(target)) });
            c.Parameters["clamped"] = target.Day != today.Day && months ? "true" : "false";
            return c;
        }

        private static CaseInstance WeekdayOf(GeneratorContext ctx, DateOnly today)
        {
            int n = ctx.Random.Range(3, 700);
            bool back = ctx.Random.Next(3) == 0;
            DateOnly target = today.AddDays(back ? -n : n);
            string ask = "On what day of the week is " + TemporalMath.Iso(target) + "? Also give the number of days between today and that date.";
            string work = "From " + TemporalMath.Iso(today) + " to " + TemporalMath.Iso(target) + " is " + n + " days " + (back ? "back" : "forward") + "; " + n + " mod 7 = " + (n % 7)
                + ", so the day of the week moves " + (n % 7) + (back ? " back" : " forward") + " from " + TemporalMath.Weekday(today) + ": " + TemporalMath.Weekday(target) + ".";
            return Make(ctx, Today(today) + " " + ask, "Give the day of the week on a final line 'ANSWER: <day>' and the number of days on a line 'DAYS: <number>'.",
                work, "DAYS: " + n + "\nANSWER: " + TemporalMath.Weekday(target),
                new List<CheckSpec> { CaseKit.Exact("weekday", null, TemporalMath.Weekday(target)), CaseKit.Exact("days", "DAYS", CaseKit.I(n)) });
        }

        private static CaseInstance Between(GeneratorContext ctx, DateOnly today)
        {
            DateOnly a = today.AddDays(ctx.Random.Range(-60, 200));
            DateOnly b = a.AddDays(ctx.Random.Range(5, 800));
            bool inclusive = ctx.Random.Next(2) == 0;
            string ev = ctx.Random.Pick(_Events);
            string ask = inclusive
                ? "A " + ev + " runs from " + TemporalMath.Iso(a) + " to " + TemporalMath.Iso(b) + ", and both of those days are part of it. For how many days does it run?"
                : "A " + ev + " starts on " + TemporalMath.Iso(a) + " and its review is on " + TemporalMath.Iso(b) + ". How many days after the start is the review (the difference between the dates, so the next day would be 1)?";
            int days = TemporalMath.DaysBetween(a, b, inclusive);
            string work = "Day numbers differ by " + TemporalMath.DaysBetween(a, b, false) + (inclusive ? "; counting both ends adds 1: " + days : "") + ". " + TemporalMath.Iso(b) + " is a " + TemporalMath.Weekday(b) + ".";
            CaseInstance c = Make(ctx, Today(today) + " " + ask + " Also give the day of the week of " + TemporalMath.Iso(b) + ".", "Give the number of days on a final line 'ANSWER: <number>' and the day of the week on a line 'WEEKDAY: <day>'.",
                work, "WEEKDAY: " + TemporalMath.Weekday(b) + "\nANSWER: " + days,
                new List<CheckSpec> { CaseKit.Exact("days", null, CaseKit.I(days)), CaseKit.Exact("weekday", "WEEKDAY", TemporalMath.Weekday(b)) });
            c.Parameters["inclusive"] = inclusive ? "true" : "false";
            return c;
        }

        private static CaseInstance Business(GeneratorContext ctx, DateOnly today)
        {
            DateOnly a = today.AddDays(ctx.Random.Range(0, 120));
            int span = ctx.Random.Range(9, 45);
            DateOnly b = a.AddDays(span);
            int count = ctx.Random.Range(1, 3);
            SortedSet<DateOnly> holidays = new SortedSet<DateOnly>();
            while (holidays.Count < count)
            {
                DateOnly h = a.AddDays(ctx.Random.Range(0, span));
                if (TemporalMath.IsWeekday(h) || ctx.Random.Next(4) == 0) holidays.Add(h);
            }
            if (ctx.Random.Next(3) == 0) holidays.Add(b.AddDays(ctx.Random.Range(1, 9)));
            int days = TemporalMath.BusinessDays(a, b, holidays);
            DateOnly last = TemporalMath.LastBusinessDay(a, b, holidays) ?? a;
            List<string> listed = holidays.Select(h => TemporalMath.Iso(h) + " (" + TemporalMath.Weekday(h) + ")").ToList();
            string ask = "The office works Monday to Friday and is closed on these public holidays: " + CaseKit.Series(listed) + ". How many working days are there from "
                + TemporalMath.Iso(a) + " to " + TemporalMath.Iso(b) + ", counting both dates? A holiday that falls on a weekend changes nothing. Also give the last working day on or before " + TemporalMath.Iso(b) + ".";
            StringBuilder work = new StringBuilder();
            int weekdays = TemporalMath.BusinessDays(a, b, new List<DateOnly>());
            work.Append("Weekdays from ").Append(TemporalMath.Iso(a)).Append(" to ").Append(TemporalMath.Iso(b)).Append(": ").Append(weekdays).Append(". ");
            int removed = weekdays - days;
            work.Append("Holidays on weekdays inside the range: ").Append(removed).Append(". ").Append(weekdays).Append(" - ").Append(removed).Append(" = ").Append(days).Append('.');
            CaseInstance c = Make(ctx, Today(today) + " " + ask, "Give the number of working days on a final line 'ANSWER: <number>' and the last working day as YYYY-MM-DD on a line 'LAST: <date>'.",
                work.ToString(), "LAST: " + TemporalMath.Iso(last) + "\nANSWER: " + days,
                new List<CheckSpec> { CaseKit.Exact("working-days", null, CaseKit.I(days)), CaseKit.Exact("last-working-day", "LAST", TemporalMath.Iso(last)) });
            c.Parameters["holidays"] = CaseKit.I(holidays.Count);
            return c;
        }

        private static CaseInstance Zones(GeneratorContext ctx, DateOnly today)
        {
            List<int> pick = ctx.Random.Sample(Enumerable.Range(0, _Cities.Count).ToList(), 2);
            while (_Offsets[pick[0]] == _Offsets[pick[1]]) pick = ctx.Random.Sample(Enumerable.Range(0, _Cities.Count).ToList(), 2);
            string fromCity = _Cities[pick[0]];
            string toCity = _Cities[pick[1]];
            int fromOffset = _Offsets[pick[0]];
            int toOffset = _Offsets[pick[1]];
            DateOnly day = today.AddDays(ctx.Random.Range(1, 40));
            int hour = ctx.Random.Next(2) == 0 ? ctx.Random.Pick(new List<int> { 0, 1, 2, 3, 20, 21, 22, 23 }) : ctx.Random.Range(6, 19);
            TimeOnly time = new TimeOnly(hour, ctx.Random.Pick(new List<int> { 0, 5, 10, 15, 20, 30, 40, 45, 50 }));
            DateTime local = TemporalMath.ConvertOffset(day, time, fromOffset, toOffset);
            DateOnly toDate = DateOnly.FromDateTime(local);
            TimeOnly toTime = TimeOnly.FromDateTime(local);
            string ask = "A call is booked for " + TemporalMath.Iso(day) + " at " + TemporalMath.Clock(time) + " local time in " + fromCity + " (" + TemporalMath.Offset(fromOffset) + "). "
                + "What are the local date and time for the participant in " + toCity + " (" + TemporalMath.Offset(toOffset) + ")? Use only the fixed offsets given; there is no daylight saving time.";
            int diff = toOffset - fromOffset;
            string work = "The difference is " + (diff < 0 ? "-" : "+") + (Math.Abs(diff) / 60) + " h " + (Math.Abs(diff) % 60).ToString("00", CultureInfo.InvariantCulture) + " min: "
                + TemporalMath.Iso(day) + " " + TemporalMath.Clock(time) + " becomes " + TemporalMath.Iso(toDate) + " " + TemporalMath.Clock(toTime) + ".";
            string clock = TemporalMath.Clock(toTime);
            string shortClock = toTime.Hour.ToString(CultureInfo.InvariantCulture) + ":" + toTime.Minute.ToString("00", CultureInfo.InvariantCulture);
            CaseInstance c = Make(ctx, Today(today) + " " + ask, "Give the local date as YYYY-MM-DD on a final line 'ANSWER: <date>' and the 24-hour time on a line 'TIME: <HH:MM>'.",
                work, "TIME: " + clock + "\nANSWER: " + TemporalMath.Iso(toDate),
                new List<CheckSpec> { CaseKit.Exact("date", null, TemporalMath.Iso(toDate)), (clock == shortClock ? CaseKit.Exact("time", "TIME", clock) : CaseKit.Exact("time", "TIME", clock, shortClock)) });
            c.Parameters["dayChanged"] = toDate != day ? "true" : "false";
            return c;
        }

        private static CaseInstance Due(GeneratorContext ctx, DateOnly today)
        {
            DateOnly start = today.AddDays(ctx.Random.Range(0, 20));
            int n = ctx.Random.Pick(new List<int> { 7, 10, 14, 15, 20, 21, 28, 30, 31, 45, 60, 90 }) + ctx.Random.Next(2) * ctx.Random.Range(1, 6);
            DateOnly raw = start.AddDays(n);
            DateOnly due = TemporalMath.Deadline(start, n, true);
            int which = ctx.Random.Next(_Starts.Count);
            string ask = _Starts[which] + " on " + TemporalMath.Iso(start) + ". " + _Dues[which] + " is due " + n + " calendar days later, where day 1 is the day after " + TemporalMath.Iso(start)
                + ". If that day is a Saturday or Sunday, the due date moves to the following Monday. What is the due date?";
            string work = TemporalMath.Iso(start) + " + " + n + " days = " + TemporalMath.Iso(raw) + ", a " + TemporalMath.Weekday(raw) + "."
                + (raw != due ? " That is a weekend day, so the due date moves to Monday " + TemporalMath.Iso(due) + "." : "");
            CaseInstance c = Make(ctx, Today(today) + " " + ask, "Give the due date as YYYY-MM-DD on a final line 'ANSWER: <date>' and its day of the week on a line 'WEEKDAY: <day>'.",
                work, "WEEKDAY: " + TemporalMath.Weekday(due) + "\nANSWER: " + TemporalMath.Iso(due),
                new List<CheckSpec> { CaseKit.Exact("due-date", null, TemporalMath.Iso(due)), CaseKit.Exact("weekday", "WEEKDAY", TemporalMath.Weekday(due)) });
            c.Parameters["rolled"] = raw != due ? "true" : "false";
            return c;
        }
    }
}
