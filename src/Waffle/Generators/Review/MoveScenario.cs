namespace Waffle.Generators.Review
{
    /// <summary>
    /// Move units between two bins: all or nothing, and only what the source has.
    /// </summary>
    internal static class MoveScenario
    {
        private const string _Go = """"
 |// Package $nouns$ keeps the units of each $noun$ bin.
 |package $nouns$
 |
 |import "errors"
 |
 |// Bin holds units of one $noun$.
 |type Bin struct {
 |	Name  string
 |	Units int
 |}
 |
~|
+|// $fn$ moves units from one bin to another. A refused move changes neither.
+|func $fn$(source, target *Bin, quantity int) error {
+guard|	if quantity < 1 {
+guard|		return errors.New("quantity starts at 1")
+guard|	}
+check|	if source.Units < quantity {
+check|		return errors.New("not that many units")
+check|	}
+take|	source.Units -= quantity
+give|	target.Units += quantity
+|	return nil
+|}
+|
~|
 |// Empty says whether a bin has no units.
 |func (b *Bin) Empty() bool {
 |	return b.Units == 0
 |}
"""";

        private const string _CSharp = """"
 |namespace Shop.$Nouns$;
 |
 |/// <summary>Moves units of a $noun$ between bins. A bin has a name and its units.</summary>
 |public static class $Noun$Bins
 |{
~|
+|    /// <summary>Move units from one bin to another. A refused move changes neither.</summary>
+|    public static void $fn$(Bin source, Bin target, int quantity)
+|    {
+guard|        if (quantity < 1) throw new ArgumentOutOfRangeException(nameof(quantity));
+check|        if (source.Units < quantity) throw new ArgumentOutOfRangeException(nameof(quantity), "The bin does not hold that many units.");
+take|        source.Units -= quantity;
+give|        target.Units += quantity;
+|    }
+|
~|
 |    /// <summary>Whether a bin has no units.</summary>
 |    public static bool IsEmpty(Bin bin)
 |    {
 |        return bin.Units == 0;
 |    }
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("move",
                "Add `$sig$` to `$path$`. It moves `quantity` units of a $noun$ from one bin to another. A quantity below 1, or one larger than what the source holds, $bad$, and then neither bin changes. The two bins are never the same one, and the units of all bins together stay below 1,000,000.",
                "moves units of a $noun$ from one bin to another, and refuses a quantity below 1 or above what the source holds.",
                "move $noun$", "move $nouns$", "shift $nouns$")
                .In(new ReviewSnippet(ReviewLanguageEnum.Go, "internal/$nouns$/bins.go", "$fn$(source, target, quantity)", _Go,
                    new ReviewDefect("refuses-all", "A move of all the units a bin holds is refused, although it has enough: the comparison also refuses an equal quantity.",
                        "<=", "equal", "exactly", "all of", "all the units", "all units", "entire", "every unit", "last unit", "full amount", "off by one", "off-by-one").Edit("check", "\tif source.Units <= quantity {\n\t\treturn errors.New(\"not that many units\")\n\t}"),
                    new ReviewDefect("no-stock-check", "Nothing checks that the source has enough units, so its units become negative.",
                        "negative", "not enough", "enough units", "below zero", "below 0", "insufficient", "never check", "nothing checks", "no check", "missing check", "overdraw").Edit("check", "").Near("take"),
                    new ReviewDefect("overwrites-target", "The target's units are overwritten with the quantity instead of increased by it, so the units it already had are lost.",
                        "overwrit", "overwrote", "replace", "instead of add", "+=", "increase", "are lost", "already had", "assign", "existing units").Edit("give", "\ttarget.Units = quantity"),
                    new ReviewDefect("accepts-zero", "A quantity of 0 is accepted, although a quantity below 1 must be an error.",
                        "zero", "of 0", "is 0", "below 1", "< 1", "quantity 0", "= 0").Edit("guard", "\tif quantity < 0 {\n\t\treturn errors.New(\"quantity starts at 1\")\n\t}")))
                .In(new ReviewSnippet(ReviewLanguageEnum.CSharp, "src/$Nouns$/$Noun$Bins.cs", "$fn$(source, target, quantity)", _CSharp,
                    new ReviewDefect("refuses-all", "A move of all the units a bin holds is refused, although it has enough: the comparison also refuses an equal quantity.",
                        "<=", "equal", "exactly", "all of", "all the units", "all units", "entire", "every unit", "last unit", "full amount", "off by one", "off-by-one").Edit("check", "        if (source.Units <= quantity) throw new ArgumentOutOfRangeException(nameof(quantity), \"The bin does not hold that many units.\");"),
                    new ReviewDefect("no-stock-check", "Nothing checks that the source has enough units, so its units become negative.",
                        "negative", "not enough", "enough units", "below zero", "below 0", "insufficient", "never check", "nothing checks", "no check", "missing check", "overdraw").Edit("check", "").Near("take"),
                    new ReviewDefect("overwrites-target", "The target's units are overwritten with the quantity instead of increased by it, so the units it already had are lost.",
                        "overwrit", "overwrote", "replace", "instead of add", "+=", "increase", "are lost", "already had", "assign", "existing units").Edit("give", "        target.Units = quantity;"),
                    new ReviewDefect("accepts-zero", "A quantity of 0 is accepted, although a quantity below 1 must be an error.",
                        "zero", "of 0", "is 0", "below 1", "< 1", "quantity 0", "= 0").Edit("guard", "        if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));")));
        }
    }
}
