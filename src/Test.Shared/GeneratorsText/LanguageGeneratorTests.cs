namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Generators.Instructions;
    using Waffle.Graders;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// instructions.language: the function-word language detector on sample texts, and the generated reply and
    /// translate cases (determinism, references pass, English replies fail, variety, every language).
    /// </summary>
    public static class LanguageGeneratorTests
    {
        private const string _Suite = "Generators-Language";
        private const string _Reply = "instructions.language.reply";
        private const string _Translate = "instructions.language.translate";

        private static readonly Dictionary<string, string> _Samples = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["en"] = "Thanks for the update. The new build is ready, and we will deploy it to the staging servers after the tests pass. Please let me know if you see any problems with the login page.",
            ["es"] = "Gracias por la actualización. La nueva versión ya está lista y la vamos a instalar en los servidores de prueba cuando pasen las pruebas. Por favor, avíseme si ve algún problema con la página de inicio de sesión.",
            ["fr"] = "Merci pour la mise à jour. La nouvelle version est prête et nous allons la déployer sur les serveurs de test dès que les tests seront passés. Dites-moi si vous voyez un problème avec la page de connexion.",
            ["de"] = "Danke für das Update. Die neue Version ist fertig, und wir spielen sie auf die Testserver auf, sobald die Tests durchgelaufen sind. Bitte sagen Sie mir Bescheid, wenn Sie Probleme mit der Anmeldeseite sehen.",
            ["pt"] = "Obrigado pela atualização. A nova versão já está pronta e vamos instalá-la nos servidores de teste depois que os testes passarem. Por favor, me avise se você notar algum problema com a página de login.",
            ["it"] = "Grazie per l'aggiornamento. La nuova versione è pronta e la installeremo sui server di prova non appena i test saranno superati. Per favore, fammi sapere se noti problemi con la pagina di accesso."
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "instructions.language generator and replyLanguage checker", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "DetectorSamples", "Each sample is detected as its own language and as no other", ct =>
                {
                    foreach (KeyValuePair<string, string> kvp in _Samples)
                    {
                        foreach (string code in LanguageDetector.Codes)
                        {
                            string evidence;
                            bool ok = LanguageDetector.IsLanguage(kvp.Value, code, out evidence);
                            CoreAssert.True(ok == (code == kvp.Key), kvp.Key + " sample as " + code + ": " + evidence);
                        }
                    }
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "DetectorEdges", "Empty and very short texts fail; URLs, inline code and numbers do not count", ct =>
                {
                    string evidence;
                    CoreAssert.True(!LanguageDetector.IsLanguage("", "es", out evidence), "empty text");
                    CoreAssert.True(!LanguageDetector.IsLanguage("Hola.", "es", out evidence), "one word is not enough");
                    string spanish = "Para instalar la herramienta, ejecute `npm install the-tool-with-the-best-name-for-the-job@1.2.3` y lea la guía en https://docs.example.com/the/install/guide/for/the/tool. El equipo de soporte está disponible todos los días.";
                    CoreAssert.True(LanguageDetector.IsLanguage(spanish, "es", out evidence), "Spanish with English code and URL: " + evidence);
                    CoreAssert.True(!LanguageDetector.IsLanguage(spanish, "en", out evidence), "not English: " + evidence);
                    LanguageDetection d = LanguageDetector.Detect("Order 12345 has 7 units of KX-4821 for 336 EUR.");
                    CoreAssert.Equal(7, d.Words, "words without digits");
                    CoreAssert.True(LanguageDetector.WeightOf("en", "the") >= 0.999, "an English-only word counts fully");
                    CoreAssert.True(LanguageDetector.WeightOf("fr", "de") < 0.5, "a shared word counts partly");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Checker", "replyLanguage passes the right language and fails English or another language", ct =>
                {
                    ReplyLanguageChecker checker = new ReplyLanguageChecker();
                    CheckSpec spec = new CheckSpec { Id = "language", Checker = "replyLanguage", Args = new Dictionary<string, string> { ["language"] = "de" } };
                    CoreAssert.Equal(CheckStatusEnum.Passed, checker.Check(new CheckerContext { Check = spec, Response = _Samples["de"] })[0].Status, "German passes");
                    CoreAssert.Equal(CheckStatusEnum.Failed, checker.Check(new CheckerContext { Check = spec, Response = _Samples["en"] })[0].Status, "English fails");
                    CoreAssert.Equal(CheckStatusEnum.Failed, checker.Check(new CheckerContext { Check = spec, Response = _Samples["it"] })[0].Status, "Italian fails");
                    bool threw = false;
                    try
                    {
                        checker.Check(new CheckerContext { Check = new CheckSpec { Id = "language", Checker = "replyLanguage", Args = new Dictionary<string, string> { ["language"] = "nl" } }, Response = "x" });
                    }
                    catch (Waffle.Exceptions.GraderException)
                    {
                        threw = true;
                    }
                    CoreAssert.True(threw, "an unknown language is a grading error");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives identical cases", async ct =>
                {
                    foreach (string id in new string[] { _Reply, _Translate })
                    {
                        string a = Json(await TextCases.GenerateAsync(id, 15, 11, 32768, ct).ConfigureAwait(false));
                        string b = Json(await TextCases.GenerateAsync(id, 15, 11, 32768, ct).ConfigureAwait(false));
                        CoreAssert.True(a == b, id + " same seed differs");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes its own checks, and is detected as its language only", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    foreach (string id in new string[] { _Reply, _Translate })
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(id, 150, 4242, 32768, ct).ConfigureAwait(false);
                        List<string> errors = await ev.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false);
                        CoreAssert.True(errors.Count == 0, String.Join("; ", errors.Take(5)));
                        foreach (CaseInstance c in cases)
                        {
                            string text = c.Sessions[0].Turns[0].Reference.Text ?? "";
                            foreach (string code in LanguageDetector.Codes.Where(x => x != c.Parameters["language"]))
                            {
                                string evidence;
                                CoreAssert.True(!LanguageDetector.IsLanguage(text, code, out evidence), c.CaseId + " reference also detected as " + code + ": " + evidence);
                            }
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "EnglishFails", "The Forgetter hint (a short English reply that drops the details) fails the language check and scores at most 0.5", async ct =>
                {
                    foreach (string id in new string[] { _Reply, _Translate })
                    {
                        foreach (CaseInstance c in await TextCases.GenerateAsync(id, 30, 8, 32768, ct).ConfigureAwait(false))
                        {
                            string hint = c.Sessions[0].Turns[0].Hints["flaw.Forgetter"];
                            GradeResult r = await TextCases.GradeAsync(c, hint, ct).ConfigureAwait(false);
                            CoreAssert.True(r.Score <= 0.5 && r.Failed.Any(f => f.StartsWith("language:", StringComparison.Ordinal)), c.CaseId + " English reply scored " + r.Score);
                            if (id != _Translate) continue;
                            string source = c.Sessions[0].Turns[0].User.Split("\n\n", 2)[1];
                            GradeResult untranslated = await TextCases.GradeAsync(c, source, ct).ConfigureAwait(false);
                            CoreAssert.True(untranslated.Failed.Any(f => f.StartsWith("language:", StringComparison.Ordinal)), c.CaseId + " untranslated English passes the language check");
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "DroppedTokensFail", "A reply that changes the order number, code or a quantity fails", async ct =>
                {
                    CaseInstance c = (await TextCases.GenerateAsync(_Reply, 1, 3, 32768, ct).ConfigureAwait(false))[0];
                    string reference = c.Sessions[0].Turns[0].Reference.Text ?? "";
                    string code = c.Graders.SelectMany(g => g.Checks).First(k => k.Id == "keeps-code").Value!;
                    GradeResult r = await TextCases.GradeAsync(c, reference.Replace(code, code.Replace("-", " ", StringComparison.Ordinal), StringComparison.Ordinal), ct).ConfigureAwait(false);
                    CoreAssert.True(r.Failed.Any(f => f.StartsWith("keeps-code", StringComparison.Ordinal)), "changed code: " + String.Join("; ", r.Failed));
                }),
                new TestCaseDescriptor(_Suite, "Amounts", "An amount may have cents of zero, and no other digits", async ct =>
                {
                    foreach (CaseInstance c in await TextCases.GenerateAsync(_Reply, 20, 555001, 32768, ct).ConfigureAwait(false))
                    {
                        string reference = c.Sessions[0].Turns[0].Reference.Text ?? "";
                        int total = System.Text.RegularExpressions.Regex.Matches(reference, @"(?<![\d.,])\d+(?= ?(?:EUR|\u20AC))").Select(m => Int32.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).Max();
                        string digits = total.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        foreach (string ending in new string[] { ",00", ".00", ",0", ",50", ",05", ".000", "0" })
                        {
                            string reply = System.Text.RegularExpressions.Regex.Replace(reference, @"(?<!\d)" + digits + @"(?!\d)", digits + ending);
                            GradeResult r = await TextCases.GradeAsync(c, reply, ct).ConfigureAwait(false);
                            bool failed = r.Failed.Any(f => f.StartsWith("keeps-amounts", StringComparison.Ordinal));
                            CoreAssert.Equal(ending is not (",00" or ".00" or ",0"), failed, c.CaseId + " with " + digits + ending);
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "Variety", "400 variants give at least 300 distinct cases per template and use all five languages", async ct =>
                {
                    foreach (string id in new string[] { _Reply, _Translate })
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(id, 400, 2026, 32768, ct).ConfigureAwait(false);
                        int distinct = cases.Select(c => (c.Sessions[0].System ?? "") + "\n" + c.Sessions[0].Turns[0].User).Distinct(StringComparer.Ordinal).Count();
                        CoreAssert.True(distinct >= 300, id + " distinct cases " + distinct);
                        CoreAssert.Equal(5, cases.Select(c => c.Parameters["language"]).Distinct().Count(), id + " languages");
                    }
                })
            });
        }

        private static string Json(List<CaseInstance> cases)
        {
            return JsonSerializer.Serialize(cases, WaffleJsonContext.Default.ListCaseInstance);
        }
    }
}
