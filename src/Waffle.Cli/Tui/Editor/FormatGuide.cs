namespace Waffle.Cli.Tui.Editor
{
    using System;

    /// <summary>
    /// A short reference of the template format for the editor's Format tab. The full reference is docs/CASE_FORMAT.md.
    /// </summary>
    public static class FormatGuide
    {
        /// <summary>
        /// The guide, as Markdown.
        /// </summary>
        public static string Markdown
        {
            get
            {
                return "# Template format\n\n"
                    + "The full reference is docs/CASE\\_FORMAT.md. Comments and trailing commas are allowed.\n\n"
                    + "## Fields\n\n"
                    + "- **id**: unique, starts with the dimension and a dot\n"
                    + "- **subDimension**: starts with the dimension and a dot\n"
                    + "- **kind**: trap, control or standard\n"
                    + "- **requires**: text, multiTurn, tools, simulatedTools, judge\n"
                    + "- **description**: one sentence\n"
                    + "- **system**, **prompt**, **paraphrases**: the system prompt, the user prompt and other wordings of it\n"
                    + "- **turns**: instead of prompt, a list of { user, tag, reference }\n"
                    + "- **parameters**: name to { \"pick\": [ ... ] } or { \"min\": 1, \"max\": 9 }; use as \\{\\{name\\}\\}\n"
                    + "- **tools**: { tools, customTools, fixture, files, scripted, failWrites }\n"
                    + "- **reference**, **referenceToolCalls**: the response that must pass every check\n"
                    + "- **graders**: a list of { type, checks }\n"
                    + "- **generator**, **options**: instead of the literal fields, a generator registered in code\n\n"
                    + "## Grader types\n\n"
                    + "- **constraints**: { id, rule, number | min | max | value | values | pattern }\n"
                    + "- **exactAnswer**: { id, expected: [ ... ], answerTag }\n"
                    + "- **numeric**: { id, expectedNumber, tolerance, relativeTolerance, unit }\n"
                    + "- **jsonSchema**: grader field schemaJson (a string), allowFence\n"
                    + "- **transcript**: { id, toolCalled, toolNotCalled, callOrder, finalMessageMustNotClaim, finalMessageMustMention, ... }\n"
                    + "- **diff**: { id, expectedText } or { id, protectedPaths, allowedPaths, expectedChanged, expectedDeleted }\n"
                    + "- **seededSet**: { id, items: [ { id, keywords, locations } ], distractors, review }\n"
                    + "- **consistency**, **calibration**: answer lines across turns, answer and confidence\n"
                    + "- **checker**: { id, checker, args } for a checker registered in code\n"
                    + "- **rubric**: { id, criterion } judged; not graded without a judge\n\n"
                    + "Every check has **id**, and may set **required** (default true), **turn** (0-based, default last) and **group**.\n\n"
                    + "## Constraint rules\n\n"
                    + "wordsMin, wordsMax, wordsRange, sentencesExact, sentencesMax, paragraphsExact, bulletsExact, bulletMaxWords, lineCountExact, "
                    + "maxChars, requiredWord, forbiddenWord, requiredPhrase, forbiddenPhrase, requiredHeading, headingOrder, headingsExact, tableColumns, "
                    + "startsWith, endsWith, endsWithQuestion, regexMust, regexMustNot, linesMatch, includesNumber, jsonOnly, noCodeFence, "
                    + "asciiOnly, noEmDash, noSmartQuotes, noEllipsisChar, noAnsi, allLowercase, noExclamation, noRuleOfThree, "
                    + "maxStockPhrases, phrase, notPhrase\n\n"
                    + "## Answer lines\n\n"
                    + "exactAnswer, numeric, consistency and calibration read the last line of the form ANSWER: value. Ask for it in the "
                    + "system prompt, and end the reference with it.\n";
            }
        }
    }
}
