namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;

    /// <summary>
    /// Starting points for new templates and suite files.
    /// </summary>
    public static class TemplateSkeletons
    {
        /// <summary>
        /// A literal template that passes its own checks: a question with one right answer, an answer line, an
        /// exactAnswer check and two constraints. Edit it into the case you want.
        /// </summary>
        /// <param name="dimension">Dimension id. Not null or empty.</param>
        /// <param name="id">Template id. Not null or empty.</param>
        /// <returns>Template text.</returns>
        /// <exception cref="ArgumentNullException">An argument is null or empty.</exception>
        public static string Template(string dimension, string id)
        {
            if (String.IsNullOrWhiteSpace(dimension)) throw new ArgumentNullException(nameof(dimension));
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));
            return "{\n"
                + "  \"id\": " + Quote(id) + ",\n"
                + "  \"subDimension\": " + Quote(dimension + ".custom") + ",\n"
                + "  \"kind\": \"standard\",\n"
                + "  \"requires\": [ \"text\" ],\n"
                + "  \"description\": \"Describe in one sentence what this template tests.\",\n"
                + "  \"system\": \"Answer briefly. End your reply with a line of the form ANSWER: <value>.\",\n"
                + "  \"prompt\": \"Read the note and give the meeting room number.\\n\\nNote: on {{day}} the planning meeting moves to room {{room}} on the third floor.\",\n"
                + "  \"paraphrases\": [\n"
                + "    \"Note: on {{day}} the planning meeting moves to room {{room}} on the third floor.\\n\\nWhich room is the meeting in?\"\n"
                + "  ],\n"
                + "  \"parameters\": {\n"
                + "    \"room\": { \"min\": 100, \"max\": 499 },\n"
                + "    \"day\": { \"pick\": [ \"Monday\", \"Tuesday\", \"Wednesday\", \"Thursday\", \"Friday\" ] }\n"
                + "  },\n"
                + "  \"reference\": \"The meeting is in room {{room}}.\\nANSWER: {{room}}\",\n"
                + "  \"graders\": [\n"
                + "    {\n"
                + "      \"type\": \"exactAnswer\",\n"
                + "      \"checks\": [ { \"id\": \"answer\", \"expected\": [ \"{{room}}\" ] } ]\n"
                + "    },\n"
                + "    {\n"
                + "      \"type\": \"constraints\",\n"
                + "      \"checks\": [\n"
                + "        { \"id\": \"short\", \"rule\": \"wordsMax\", \"number\": 60 },\n"
                + "        { \"id\": \"no-em-dash\", \"rule\": \"noEmDash\" }\n"
                + "      ]\n"
                + "    }\n"
                + "  ]\n"
                + "}";
        }

        /// <summary>
        /// A suite file holding one template.
        /// </summary>
        /// <param name="suiteId">Suite id. Not null or empty.</param>
        /// <param name="dimension">Dimension id. Not null or empty.</param>
        /// <param name="templateText">Template text. Not null.</param>
        /// <returns>File text.</returns>
        /// <exception cref="ArgumentNullException">An argument is null or empty.</exception>
        public static string SuiteFile(string suiteId, string dimension, string templateText)
        {
            if (String.IsNullOrWhiteSpace(suiteId)) throw new ArgumentNullException(nameof(suiteId));
            if (String.IsNullOrWhiteSpace(dimension)) throw new ArgumentNullException(nameof(dimension));
            ArgumentNullException.ThrowIfNull(templateText);
            return "// Raise \"version\" whenever a prompt, parameter or check changes, so results of different versions are never pooled.\n"
                + "{\n"
                + "  \"schemaVersion\": 1,\n"
                + "  \"id\": " + Quote(suiteId) + ",\n"
                + "  \"version\": 1,\n"
                + "  \"dimension\": " + Quote(dimension) + ",\n"
                + "  \"description\": " + Quote("Custom " + dimension + " templates.") + ",\n"
                + "  \"templates\": [\n"
                + "    " + SuiteFileText.Indent(templateText.TrimEnd(), "    ") + "\n"
                + "  ]\n"
                + "}\n";
        }

        /// <summary>
        /// The first id of the form <c>base</c>, <c>base-2</c>, <c>base-3</c>... that is not taken.
        /// </summary>
        /// <param name="baseId">Base id. Not null.</param>
        /// <param name="taken">Ids in use. Not null.</param>
        /// <returns>A free id.</returns>
        public static string FreeId(string baseId, IEnumerable<string> taken)
        {
            ArgumentNullException.ThrowIfNull(baseId);
            ArgumentNullException.ThrowIfNull(taken);
            HashSet<string> set = new HashSet<string>(taken, StringComparer.Ordinal);
            if (!set.Contains(baseId)) return baseId;
            for (int n = 2; ; n++)
            {
                string candidate = baseId + "-" + n.ToString(CultureInfo.InvariantCulture);
                if (!set.Contains(candidate)) return candidate;
            }
        }

        private static string Quote(string value)
        {
            return "\"" + JsonEncodedText.Encode(value).ToString() + "\"";
        }
    }
}
