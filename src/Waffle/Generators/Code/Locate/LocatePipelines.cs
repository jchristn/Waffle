namespace Waffle.Generators.Code.Locate
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Hashing;

    /// <summary>
    /// Builds the programs of code.locate: a shop order, a parking stay or a meter bill, each with modules that read the
    /// input, compute an amount in cents, adjust it and format it. Every number in a rule is seeded. Thread safe
    /// (stateless).
    /// </summary>
    public static class LocatePipelines
    {
        /// <summary>
        /// Number of kinds.
        /// </summary>
        public const int Count = 3;

        /// <summary>
        /// Fewest modules of a program.
        /// </summary>
        public const int MinStages = 5;

        /// <summary>
        /// Most modules of a program.
        /// </summary>
        public const int MaxStages = 13;

        /// <summary>
        /// The modules that can have a slip.
        /// </summary>
        public static readonly IReadOnlyList<string> Files = new string[] { "parse", "limits", "goods", "duration", "fee", "usage", "price", "discount", "service", "club", "handling", "deposit", "instalment", "tax", "ceiling", "rounding", "display" };

        /// <summary>
        /// Build a program of a seeded kind.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="level">Level, 1 to 5. Clamped. Each level has two modules more, from 5 to 13.</param>
        /// <returns>Program without a slip.</returns>
        public static LocatePipeline Random(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            LocatePipeline p;
            switch (random.Next(Count))
            {
                case 0: p = Shop(random); break;
                case 1: p = Parking(random); break;
                default: p = Meter(random); break;
            }
            List<LocateStage> adjust = Adjustments(random);
            int size = MinStages + 2 * (level - 1);
            List<LocateStage> chosen = random.Sample(adjust, size - p.Stages.Count - 1);
            p.Stages.AddRange(adjust.Where(chosen.Contains));
            p.Stages.Add(Format());
            return p;
        }

        private static LocatePipeline Shop(SeededRandom random)
        {
            int cap = random.Range(3, 6) * 5;
            int free = random.Range(4, 6);
            List<string> items = new List<string>();
            int count = random.Range(2, 4);
            for (int i = 0; i < count; i++) items.Add(random.Range(2, cap + 8) + " x " + (random.Range(12, 99) * 5));
            LocatePipeline p = new LocatePipeline { Id = "shop", Purpose = "the amount to pay for an order in a shop", Entry = "order_amount", Input = String.Join("; ", items) };
            p.Stages.Add(new LocateStage("parse", "An order is text such as `3 x 450; 12 x 95`: the quantity of an item, then the price of one piece in cents.", """
                def read_order(text):
                    items = []
                    for part in text.split(";"):
                        fields = part.strip().split(" x ")
                        items.append([int(fields[0]), int(fields[1])])
                    return items
                """, new SketchEdit(5, "items.append([int(fields[1]), int(fields[0])])")));
            p.Stages.Add(new LocateStage("limits", "At most " + cap + " pieces of an item are sold. A larger quantity is cut to " + cap + ".", Fill("""
                def limit_quantities(items):
                    kept = []
                    for i in range(len(items)):
                        item = items[i]
                        if not item[0] <= CAP:
                            item = [CAP, item[1]]
                        kept.append(item)
                    return kept
                """, "CAP", cap), new SketchEdit(5, "if not item[0] <= " + (cap + 10) + ":"), new SketchEdit(6, "item = [item[0] - " + cap + ", item[1]]")));
            p.Stages.Add(new LocateStage("goods", "Of every " + free + " pieces of the same item, one is free. The amount is the sum over all items.", Fill("""
                def goods_amount(items):
                    amount = 0
                    for item in items:
                        paid = item[0] - item[0] // FREE
                        amount += paid * item[1]
                    return amount
                """, "FREE", free), new SketchEdit(4, "paid = item[0] - item[0] // " + (free + 1)), new SketchEdit(4, "paid = item[0] - (item[0] + 1) // " + free), new SketchEdit(5, "amount = paid * item[1]")));
            return p;
        }

        private static LocatePipeline Parking(SeededRandom random)
        {
            int block = random.Pick(new int[] { 15, 20, 30, 45 });
            int first = random.Range(20, 60) * 5;
            int next = random.Range(8, 38) * 5;
            int start = random.Range(6 * 60, 23 * 60);
            int end = (start + random.Range(70, 600)) % 1440;
            LocatePipeline p = new LocatePipeline { Id = "parking", Purpose = "the fee for a stay in a parking garage", Entry = "stay_fee", Input = Clock(start) + " - " + Clock(end) };
            p.Stages.Add(new LocateStage("parse", "A stay is text such as `08:15 - 11:40`: when the car came in, then when it left. Times become minutes since midnight.", """
                def read_stay(text):
                    times = []
                    for part in text.split(" - "):
                        clock = part.split(":")
                        times.append(int(clock[1]) + 60 * int(clock[0]))
                    return times
                """, new SketchEdit(5, "times.append(int(clock[1]) + 100 * int(clock[0]))")));
            p.Stages.Add(new LocateStage("duration", "A car that leaves at an earlier time of day than it came in left on the next day.", """
                def stay_minutes(times):
                    minutes = times[1] - times[0]
                    if minutes < 0:
                        minutes += 1440
                    return minutes
                """, new SketchEdit(4, "minutes += 1400"), new SketchEdit(4, "minutes = -minutes")));
            p.Stages.Add(new LocateStage("fee", "The fee is per block of " + block + " minutes, and a block that has begun counts in full. The first block costs " + first + " cents, every further one " + next + " cents.", Fill(Fill(Fill("""
                def block_fee(minutes):
                    blocks = -(-minutes // BLOCK)
                    if blocks < 1:
                        return 0
                    return FIRST + (blocks - 1) * NEXT
                """, "BLOCK", block), "FIRST", first), "NEXT", next), new SketchEdit(2, "blocks = minutes // " + block), new SketchEdit(5, "return " + first + " + blocks * " + next)));
            return p;
        }

        private static LocatePipeline Meter(SeededRandom random)
        {
            int limit = random.Range(6, 16) * 10;
            int low = random.Range(11, 29);
            int high = low + random.Range(5, 20);
            int reading = random.Next(2) == 0 ? random.Range(9700, 9950) : random.Range(1200, 9000);
            List<int> readings = new List<int> { reading };
            int count = random.Range(3, 4);
            for (int i = 0; i < count; i++)
            {
                reading = (reading + random.Range(35, 140)) % 10000;
                readings.Add(reading);
            }
            LocatePipeline p = new LocatePipeline { Id = "meter", Purpose = "the bill for the water that a meter counted", Entry = "water_bill", Input = String.Join(", ", readings.Select(r => CodeText.I(r))) };
            p.Stages.Add(new LocateStage("parse", "The input is the readings of the meter, oldest first, such as `410, 477, 530`.", """
                def read_meter(text):
                    readings = []
                    for part in text.split(","):
                        readings.append(int(part.strip()))
                    return readings
                """));
            p.Stages.Add(new LocateStage("usage", "The usage is the sum of the steps from each reading to the next. After 9999 the meter goes on with 0.", """
                def used_units(readings):
                    used = 0
                    for i in range(1, len(readings)):
                        step = readings[i] - readings[i - 1]
                        if step < 0:
                            step += 10000
                        used += step
                    return used
                """, new SketchEdit(3, "for i in range(2, len(readings)):"), new SketchEdit(6, "step += 9999"), new SketchEdit(6, "step = -step"), new SketchEdit(7, "used = step")));
            p.Stages.Add(new LocateStage("price", "The first " + limit + " units cost " + low + " cents each, every unit after that " + high + " cents.", Fill(Fill(Fill("""
                def usage_price(used):
                    cheap = min(used, LIMIT)
                    return used * HIGH - cheap * (HIGH - LOW)
                """, "LIMIT", limit), "HIGH", high), "LOW", low), new SketchEdit(2, "cheap = min(used, " + (limit - 10) + ")"), new SketchEdit(3, "return used * " + high + " - cheap * " + low), new SketchEdit(3, "return cheap * " + low + " + used * " + high)));
            return p;
        }

        private static List<LocateStage> Adjustments(SeededRandom random)
        {
            int from = random.Range(8, 30) * 100;
            int percent = random.Range(3, 15);
            int charge = random.Range(40, 120) * 5;
            int freeFrom = random.Range(30, 70) * 100;
            int tax = random.Pick(new int[] { 7, 9, 13, 19, 21 });
            int most = random.Range(30, 90) * 100;
            int over = random.Range(6, 20) * 100;
            int less = random.Range(4, 12);
            int share = random.Range(2, 6);
            int low = random.Range(8, 16) * 5;
            int high = low + random.Range(12, 30) * 5;
            int each = random.Range(5, 12) * 100;
            int deposit = random.Range(5, 15) * 5;
            int parts = random.Range(3, 7);
            return new List<LocateStage>
            {
                new LocateStage("discount", "An amount of " + from + " cents or more gets " + percent + "% off. The reduction is rounded down to a whole cent.", Fill(Fill("""
                    def apply_discount(amount):
                        if amount < FROM:
                            return amount
                        return amount - amount * PERCENT // 100
                    """, "FROM", from), "PERCENT", percent), new SketchEdit(2, "if amount < " + (from + 1500) + ":"), new SketchEdit(4, "return amount - (amount * " + percent + " + 99) // 100"), new SketchEdit(4, "return amount - " + from + " * " + percent + " // 100")),
                new LocateStage("service", "A service charge of " + charge + " cents is added. It is left out when the amount before it is " + freeFrom + " cents or more.", Fill(Fill("""
                    def add_service(amount):
                        charge = CHARGE
                        if not amount < FREE:
                            charge = 0
                        return amount + charge
                    """, "CHARGE", charge), "FREE", freeFrom), new SketchEdit(3, "if not amount + charge < " + freeFrom + ":"), new SketchEdit(3, "if not amount < " + (freeFrom - 1000) + ":")),
                new LocateStage("club", "The part of the amount above " + over + " cents gets " + less + "% off. The reduction is rounded down to a whole cent.", Fill(Fill("""
                    def club_price(amount):
                        above = max(amount - OVER, 0)
                        return amount - above * LESS // 100
                    """, "OVER", over), "LESS", less), new SketchEdit(3, "return amount - amount * " + less + " // 100"), new SketchEdit(3, "return amount - above * " + (100 - less) + " // 100")),
                new LocateStage("handling", "Handling is " + share + "% of the amount, rounded down to a whole cent, but at least " + low + " and at most " + high + " cents. It is added.", Fill(Fill(Fill("""
                    def add_handling(amount):
                        cost = min(max(amount * SHARE // 100, LOW), HIGH)
                        return amount + cost
                    """, "SHARE", share), "LOW", low), "HIGH", high), new SketchEdit(2, "cost = max(min(amount * " + share + " // 100, " + low + "), " + high + ")"), new SketchEdit(2, "cost = min(max(amount * " + share + " // 100, " + high + "), " + high + ")")),
                new LocateStage("deposit", "For every full " + each + " cents of the amount, a deposit of " + deposit + " cents is added.", Fill(Fill("""
                    def add_deposit(amount):
                        full = amount // EACH
                        return amount + full * DEPOSIT
                    """, "EACH", each), "DEPOSIT", deposit), new SketchEdit(2, "full = (amount + " + (each - 1) + ") // " + each), new SketchEdit(2, "full = amount // " + (each + deposit))),
                new LocateStage("instalment", "The amount is paid in " + parts + " equal parts. A part is rounded up to a whole cent, and the amount becomes the sum of the parts.", Fill("""
                    def in_parts(amount):
                        part = -(-amount // PARTS)
                        return part * PARTS
                    """, "PARTS", parts), new SketchEdit(2, "part = amount // " + parts), new SketchEdit(2, "part = amount // " + parts + " + 1")),
                new LocateStage("tax", tax + "% tax is added. The tax is rounded to the nearest cent, half a cent up.", Fill("""
                    def add_tax(amount):
                        tax = (amount * TAX + 50) // 100
                        return amount + tax
                    """, "TAX", tax), new SketchEdit(2, "tax = amount * " + tax + " // 100"), new SketchEdit(2, "tax = (amount * " + tax + " + 99) // 100"), new SketchEdit(2, "tax = (amount + 50) * " + tax + " // 100")),
                new LocateStage("ceiling", "An amount above " + most + " cents is cut to " + most + " cents.", Fill("""
                    def apply_ceiling(amount):
                        above = max(amount - MOST, 0)
                        return amount - above
                    """, "MOST", most), new SketchEdit(2, "above = max(amount - " + (most + 500) + ", 0)"), new SketchEdit(3, "return amount - above // 2")),
                new LocateStage("rounding", "The amount is rounded to the nearest multiple of 5 cents.", """
                    def round_amount(amount):
                        steps = (amount + 2) // 5
                        return steps * 5
                    """, new SketchEdit(2, "steps = amount // 5"), new SketchEdit(2, "steps = (amount + 4) // 5"))
            };
        }

        private static LocateStage Format()
        {
            return new LocateStage("display", "The result is shown in euros with a dot and two digits for the cents, such as `7.05`.", """
                def show_amount(amount):
                    euros = amount // 100
                    cents = amount - euros * 100
                    return str(euros) + "." + str(cents).rjust(2, "0")
                """, new SketchEdit(4, "return str(euros) + \".\" + str(cents)"));
        }

        private static string Clock(int minutes)
        {
            return (minutes / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private static string Fill(string source, string name, int value)
        {
            return source.Replace(name, CodeText.I(value), StringComparison.Ordinal);
        }
    }
}
