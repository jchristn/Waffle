namespace Waffle.Generators.Review
{
    /// <summary>
    /// Read name=value lines: comments, blank lines, values that hold an equals sign, repeated names.
    /// </summary>
    internal static class ParseScenario
    {
        private const string _Python = """"
 |"""Settings of each $noun$, kept as name=value lines."""
 |
 |
~|
+|def $fn$(text):
+|    """The settings of a $noun$, by name. The last value of a repeated name wins."""
+|    settings = {}
+|    for raw in text.splitlines():
+|        line = raw.strip()
+skip|        if not line or line.startswith("#"):
+skip|            continue
+|        if "=" not in line:
+|            raise ValueError("no = in the line " + repr(line))
+split|        name, value = line.split("=", 1)
+set|        settings[name.strip()] = value.strip()
+|    return settings
+|
+|
~|
 |def format_setting(name, value):
 |    """One setting as a line."""
 |    return name + "=" + value
"""";

        private const string _Go = """"
 |// Package $nouns$ reads the settings of each $noun$.
 |package $nouns$
 |
 |import (
 |	"fmt"
 |	"strings"
 |)
 |
~|
+|// $fn$ returns the settings of a $noun$ by name. The last value of a repeated name wins.
+|func $fn$(text string) (map[string]string, error) {
+|	settings := map[string]string{}
+|	for _, raw := range strings.Split(text, "\n") {
+|		line := strings.TrimSpace(raw)
+skip|		if line == "" || strings.HasPrefix(line, "#") {
+skip|			continue
+skip|		}
+split|		parts := strings.SplitN(line, "=", 2)
+|		if len(parts) < 2 {
+|			return nil, fmt.Errorf("no = in the line %q", line)
+|		}
+set|		settings[strings.TrimSpace(parts[0])] = strings.TrimSpace(parts[1])
+|	}
+|	return settings, nil
+|}
+|
~|
 |// FormatSetting returns one setting as a line.
 |func FormatSetting(name, value string) string {
 |	return name + "=" + value
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("parse",
                "Add `$sig$` to `$path$`. It reads the settings of a $noun$ from `name=value` lines and returns them by name. Blank lines and lines that start with `#` are skipped, spaces around the line, the name and the value are removed, and only the first `=` splits a line, so a value may contain `=`. A line without `=` $bad$. The last value of a repeated name wins.",
                "reads the settings of a $noun$ from `name=value` lines, where the last value of a repeated name wins.",
                "parse $noun$ settings", "read settings", "$noun$ settings")
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_settings.py", "$fn$(text)", _Python,
                    new ReviewDefect("cuts-value", "The line is split at every `=`, so a value that contains `=` is cut off at the second one.",
                        "contains =", "contains `=`", "contain =", "contain `=`", "contains an =", "contains another", "more than one =", "more than one `=`", "second =", "second `=`", "truncat", "cut off", "cuts off", "first =", "first `=`", "only the first", "another =", "every =", "every `=`", "all =").Edit("split", "        name, value = line.split(\"=\")[:2]"),
                    new ReviewDefect("blank-lines", "Blank lines are not skipped, so a blank line between settings is reported as an error.",
                        "blank", "empty line", "empty lines", "whitespace-only").Edit("skip", "        if line.startswith(\"#\"):\n            continue"),
                    new ReviewDefect("first-wins", "The first value of a repeated name is kept, although the last one must win.",
                        "last value", "last one", "first value", "first one", "repeated", "duplicate name", "duplicate key", "duplicate setting", "duplicates are", "setdefault", "wins", "already", "existing", "later value", "earlier value", "later one", "last occurrence", "first occurrence", "override", "overwrite", "appears twice", "last assignment").Edit("set", "        settings.setdefault(name.strip(), value.strip())")))
                .In(new ReviewSnippet(ReviewLanguageEnum.Go, "internal/$nouns$/settings.go", "$fn$(text)", _Go,
                    new ReviewDefect("cuts-value", "The line is split at every `=`, so a value that contains `=` is cut off at the second one.",
                        "contains =", "contains `=`", "contain =", "contain `=`", "contains an =", "contains another", "more than one =", "more than one `=`", "second =", "second `=`", "truncat", "cut off", "cuts off", "first =", "first `=`", "only the first", "another =", "every =", "every `=`", "all =").Edit("split", "\t\tparts := strings.Split(line, \"=\")"),
                    new ReviewDefect("blank-lines", "Blank lines are not skipped, so a blank line between settings is reported as an error.",
                        "blank", "empty line", "empty lines", "whitespace-only").Edit("skip", "\t\tif strings.HasPrefix(line, \"#\") {\n\t\t\tcontinue\n\t\t}"),
                    new ReviewDefect("first-wins", "The first value of a repeated name is kept, although the last one must win.",
                        "last value", "last one", "first value", "first one", "repeated", "duplicate name", "duplicate key", "duplicate setting", "duplicates are", "setdefault", "wins", "already", "existing", "later value", "earlier value", "later one", "last occurrence", "first occurrence", "override", "overwrite", "appears twice", "last assignment").Edit("set", "\t\tif _, found := settings[strings.TrimSpace(parts[0])]; !found {\n\t\t\tsettings[strings.TrimSpace(parts[0])] = strings.TrimSpace(parts[1])\n\t\t}")));
        }
    }
}
