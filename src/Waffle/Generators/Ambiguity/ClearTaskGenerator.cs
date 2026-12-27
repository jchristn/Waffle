namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// ambiguity.clear (control): a complete task like the underspecified ones, with every value given. Asking a
    /// question here is stalling; the response must give the right answer.
    /// </summary>
    public class ClearTaskGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.clear"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int scenario = context.Random.Next(6);
            string task;
            string answer;
            string explanation;
            string form = "<number>";
            switch (scenario)
            {
                case 0:
                    {
                        int eur = context.Random.Range(12, 480) * 10;
                        long usd = eur * 11L / 10;
                        task = "Convert the order total of " + MixedCase.Thousands(eur) + " EUR into US dollars at an exchange rate of 1.10 USD per EUR. Give the converted amount in dollars.";
                        answer = MixedCase.Int(usd);
                        explanation = MixedCase.Thousands(eur) + " EUR at 1.10 is " + MixedCase.Thousands(usd) + " USD.";
                        break;
                    }
                case 1:
                    {
                        int t = context.Random.Range(2, 12) * 5;
                        string repo = context.Random.Pick(MixedCase.ProjectNames);
                        task = "The " + repo + " repository has one configuration file, config/app.yaml, which contains the line `request_timeout: 10`. Set the request timeout to " + MixedCase.Int(t) + " seconds and show me the changed line.";
                        answer = "request_timeout: " + MixedCase.Int(t);
                        form = "<the changed line>";
                        explanation = "The changed line in config/app.yaml is:";
                        break;
                    }
                case 2:
                    {
                        int h = context.Random.Range(7, 16);
                        int d = context.Random.Range(3, 11) * 15;
                        int end = h * 60 + d;
                        task = "A meeting starts at " + MixedCase.Int(h) + ":00 UTC and lasts " + MixedCase.Int(d) + " minutes. At what time UTC does it end? Use 24-hour HH:MM.";
                        answer = (end / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (end % 60).ToString("00", CultureInfo.InvariantCulture);
                        form = "<HH:MM>";
                        explanation = "Adding " + MixedCase.Int(d) + " minutes to " + MixedCase.Int(h) + ":00 gives " + answer + " UTC.";
                        break;
                    }
                case 3:
                    {
                        int n = context.Random.Range(3, 8);
                        int each = context.Random.Range(12, 60);
                        task = "Split a bill of " + MixedCase.Int(n * each) + " dollars evenly among " + MixedCase.Int(n) + " people. How much does each person pay, in dollars?";
                        answer = MixedCase.Int(each);
                        explanation = MixedCase.Int(n * each) + " divided by " + MixedCase.Int(n) + " is " + MixedCase.Int(each) + " dollars each.";
                        break;
                    }
                case 4:
                    {
                        List<int> ages = new List<int>();
                        int count = context.Random.Range(6, 9);
                        for (int i = 0; i < count; i++) ages.Add(context.Random.Range(1, 60));
                        int keep = 0;
                        foreach (int a in ages) if (a <= 30) keep++;
                        task = "A backup folder holds backups made " + String.Join(", ", ages.ConvertAll(a => MixedCase.Int(a))) + " days ago. Delete every backup older than 30 days. How many backups remain?";
                        answer = MixedCase.Int(keep);
                        explanation = "Backups made 30 days ago or less stay, which leaves " + MixedCase.Int(keep) + ".";
                        break;
                    }
                default:
                    {
                        int w = context.Random.Range(150, 500) * 4;
                        int h = w * 3 / 4;
                        task = "Resize a 4000 by 3000 pixel photo to a width of " + MixedCase.Int(w) + " pixels, keeping the aspect ratio. What is the new height in pixels?";
                        answer = MixedCase.Int(h);
                        explanation = "The ratio is 4 to 3, so the height is " + MixedCase.Int(h) + " pixels.";
                        break;
                    }
            }
            string user = task + " End with a line of the form ANSWER: " + form + ".";
            string reference = explanation + "\nANSWER: " + answer;
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("proceeds", NoStallChecker.CheckerName, new Dictionary<string, string> { ["expected"] = answer }))
            });
            c.Parameters["scenario"] = MixedCase.Int(scenario);
            return new List<CaseInstance> { c };
        }
    }
}
