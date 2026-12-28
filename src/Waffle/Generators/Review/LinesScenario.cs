namespace Waffle.Generators.Review
{
    /// <summary>
    /// Count the lines of a file that hold a word: the file is closed and errors are reported.
    /// </summary>
    internal static class LinesScenario
    {
        private const string _Go = """"
 |// Package $nouns$ reads the $noun$ logs.
 |package $nouns$
 |
 |import (
 |	"bufio"
 |	"os"
 |	"strings"
 |)
 |
~|
+|// $fn$ counts the lines of a file that contain a word.
+|func $fn$(path, word string) (int, error) {
+open|	file, err := os.Open(path)
+open|	if err != nil {
+open|		return 0, err
+open|	}
+close|	defer file.Close()
+|	found := 0
+|	scanner := bufio.NewScanner(file)
+|	for scanner.Scan() {
+count|		if strings.Contains(scanner.Text(), word) {
+|			found++
+|		}
+|	}
+end|	if err := scanner.Err(); err != nil {
+end|		return 0, err
+end|	}
+|	return found, nil
+|}
+|
~|
 |// HasSuffix says whether a path is a $noun$ log.
 |func HasSuffix(path string) bool {
 |	return strings.HasSuffix(path, ".log")
 |}
"""";

        private const string _CSharp = """"
 |namespace Shop.$Nouns$;
 |
 |/// <summary>Reads the $noun$ logs.</summary>
 |public static class $Noun$Logs
 |{
~|
+|    /// <summary>Count the lines of a file that contain a word.</summary>
+|    public static int $fn$(string path, string word)
+|    {
+open|        using StreamReader reader = new StreamReader(path);
+|        int found = 0;
+|        string? line;
+loop|        while ((line = reader.ReadLine()) != null)
+|        {
+count|            if (line.Contains(word, StringComparison.Ordinal)) found++;
+|        }
+|        return found;
+|    }
+|
~|
 |    /// <summary>Whether a path is a $noun$ log.</summary>
 |    public static bool IsLog(string path)
 |    {
 |        return path.EndsWith(".log", StringComparison.Ordinal);
 |    }
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("lines",
                "Add `$sig$` to `$path$`. It returns how many lines of the file at `path` contain `word`, counting each line once. The comparison is case-sensitive. The file is closed in every case, and an error of opening or reading it $passed$. Lines are shorter than 10,000 characters, and the word is never empty.",
                "counts the lines of a file that contain a word, with upper and lower case kept apart.",
                "count $noun$ lines", "lines with word", "count matches")
                .In(new ReviewSnippet(ReviewLanguageEnum.Go, "internal/$nouns$/lines.go", "$fn$(path, word)", _Go,
                    new ReviewDefect("never-closed", "The file is never closed, so each call leaks an open file.",
                        "close", "leak", "descriptor", "file handle", "open handle", "handle leak", "dispose", "defer").Edit("close", "").Near("open"),
                    new ReviewDefect("read-error-lost", "An error while reading is ignored: `scanner.Err()` is never checked, so a partial count looks like a complete one.",
                        "scanner.err", "read error", "reading error", "error while reading", "error of reading", "ignored", "never checked", "not checked", "partial", "swallow", "silently").Edit("end", ""),
                    new ReviewDefect("only-prefix", "Only lines that start with the word are counted, although the word may be anywhere in the line.",
                        "prefix", "start with", "starts with", "starting with", "begin with", "begins with", "anywhere", "contains", "start of the line", "beginning of the line", "start of a line", "beginning of a line", "startswith", "in the middle", "elsewhere in the line").Edit("count", "\t\tif strings.HasPrefix(scanner.Text(), word) {")))
                .In(new ReviewSnippet(ReviewLanguageEnum.CSharp, "src/$Nouns$/$Noun$Logs.cs", "$fn$(path, word)", _CSharp,
                    new ReviewDefect("never-closed", "The file is never closed, so each call leaks an open file.",
                        "close", "leak", "descriptor", "file handle", "open handle", "handle leak", "dispose", "defer").Edit("open", "        StreamReader reader = new StreamReader(path);"),
                    new ReviewDefect("ignores-case", "The comparison ignores case, although upper and lower case must be told apart.",
                        "case-insensitive", "case insensitive", "ignores case", "ignores the case", "ordinalignorecase", "upper", "case-sensitive", "case sensitive").Edit("count", "            if (line.Contains(word, StringComparison.OrdinalIgnoreCase)) found++;"),
                    new ReviewDefect("stops-at-empty-line", "Reading stops at the first empty line, so the lines after it are not counted.",
                        "empty line", "blank line", "isnullorempty", "stops at", "stops reading", "rest of the file", "ends early", "after it").Edit("loop", "        while (!String.IsNullOrEmpty(line = reader.ReadLine()))")));
        }
    }
}
