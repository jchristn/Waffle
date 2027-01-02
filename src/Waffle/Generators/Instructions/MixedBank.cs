namespace Waffle.Generators.Instructions
{
    using System.Collections.Generic;

    /// <summary>
    /// Texts for instructions.language.mixed in the order of LanguageBank.Codes: Spanish, French, German, Portuguese and Italian. Slots: {n}
    /// for the crates of one branch, {list} and {total} for the summary. No native speaker has reviewed the texts.
    /// </summary>
    internal static class MixedBank
    {
        // Two branches for each language.
        internal static readonly IReadOnlyList<IReadOnlyList<string>> Branches = new List<IReadOnlyList<string>>
        {
            new List<string> { "Valencia", "Bilbao" }, new List<string> { "Lyon", "Nantes" }, new List<string> { "Bremen", "Dresden" }, new List<string> { "Porto", "Braga" }, new List<string> { "Torino", "Bari" }
        };

        internal static readonly IReadOnlyList<string> Reports = new List<string>
        {
            "Hola a todos: esta semana hemos enviado {n} cajas. El camión llegó tarde el martes, pero todo salió bien.",
            "Bonjour à tous, cette semaine nous avons expédié {n} caisses. Le camion était en retard mardi, mais tout s'est bien passé.",
            "Hallo zusammen, diese Woche haben wir {n} Kisten verschickt. Der Lastwagen kam am Dienstag zu spät, aber es hat alles geklappt.",
            "Olá a todos, esta semana enviámos {n} caixas. O camião chegou atrasado na terça-feira, mas correu tudo bem.",
            "Ciao a tutti, questa settimana abbiamo spedito {n} casse. Il camion è arrivato in ritardo martedì, ma è andato tutto bene."
        };

        // A branch that asks for a reply in its own language.
        internal static readonly IReadOnlyList<string> Wishes = new List<string>
        {
            "Por favor, escribid el resumen en español.",
            "Merci de rédiger le résumé en français.",
            "Bitte schreibt die Zusammenfassung auf Deutsch.",
            "Por favor, escrevam o resumo em português.",
            "Per favore, scrivete il riassunto in italiano."
        };

        // One sentence of the summary for each branch.
        internal static readonly IReadOnlyList<string> Lines = new List<string>
        {
            "La sucursal de {branch} ha enviado {n} cajas esta semana.",
            "La filiale de {branch} a expédié {n} caisses cette semaine.",
            "Die Filiale in {branch} hat diese Woche {n} Kisten verschickt.",
            "A filial de {branch} enviou {n} caixas esta semana.",
            "La filiale di {branch} ha spedito {n} casse questa settimana."
        };

        internal static readonly IReadOnlyList<string> Ends = new List<string>
        {
            "En total son {total} cajas. Muchas gracias a todos por el trabajo de esta semana.",
            "Cela fait {total} caisses au total. Merci à tous pour votre travail cette semaine.",
            "Das sind zusammen {total} Kisten. Vielen Dank an alle für die Arbeit in dieser Woche.",
            "No total são {total} caixas. Muito obrigado a todos pelo trabalho desta semana.",
            "In totale sono {total} casse. Grazie a tutti per il lavoro di questa settimana."
        };
    }
}
