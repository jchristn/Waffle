namespace Waffle.Generators.Instructions
{
    using System.Collections.Generic;

    /// <summary>
    /// Texts for instructions.language, written per language with {slot} placeholders. Lists of translations follow the
    /// order of <see cref="Codes"/>: Spanish, French, German, Portuguese, Italian (the translation sources put the
    /// English original first). Slots stand where
    /// a number, code, name or URL fits in every language without changing the grammar around it (no article agrees
    /// with a slot, and quantities are always plural).
    /// </summary>
    public static class LanguageBank
    {
        /// <summary>
        /// Language codes in bank order.
        /// </summary>
        public static readonly IReadOnlyList<string> Codes = new List<string> { "es", "fr", "de", "pt", "it" };

        /// <summary>
        /// English names of the languages in bank order.
        /// </summary>
        public static readonly IReadOnlyList<string> Names = new List<string> { "Spanish", "French", "German", "Portuguese", "Italian" };

        /// <summary>
        /// Customer first names per language (bank order).
        /// </summary>
        public static readonly IReadOnlyList<IReadOnlyList<string>> Customers = new List<IReadOnlyList<string>>
        {
            new List<string> { "Lucía", "Mateo", "Carmen", "Javier", "Elena", "Diego", "Marta", "Pablo" },
            new List<string> { "Camille", "Julien", "Élodie", "Mathieu", "Claire", "Antoine", "Margaux", "Thibault" },
            new List<string> { "Jonas", "Lena", "Katrin", "Matthias", "Sabine", "Felix", "Anja", "Tobias" },
            new List<string> { "João", "Beatriz", "Rafael", "Mariana", "Tiago", "Larissa", "Inês", "Gustavo" },
            new List<string> { "Giulia", "Marco", "Chiara", "Luca", "Francesca", "Davide", "Silvia", "Matteo" }
        };

        /// <summary>
        /// Customer scenarios: the English system prompt. Slots: {shop}, {code}, {price}, {days}.
        /// </summary>
        public static readonly IReadOnlyList<string> Systems = new List<string>
        {
            "You are the customer support assistant of {shop}, an online store for office supplies. Item {code} costs {price} EUR per unit. Orders ship within {days} business days of payment. Reply in the language the customer writes in. Confirm the order number, item code, quantity and total, and say when the order ships.",
            "You are the customer support assistant of {shop}, an online store for office supplies. Item {code} costs {price} EUR per unit, and returns are refunded at that price. Refunds are paid within {days} days after the returned items arrive at the warehouse. Reply in the language the customer writes in. Confirm the order number, item code, quantity and refund amount, and say how long the refund takes.",
            "You are the billing assistant of {shop}, a software company. Plan {code} costs {price} EUR per licence. Invoices are payable within {days} days of the invoice date. Reply in the language the customer writes in. Confirm the invoice number, plan code, number of licences and amount, and state the payment term."
        };

        /// <summary>
        /// Customer messages per scenario, in bank order without English. Slots: {name}, {num}, {qty}, {code}, {total}.
        /// </summary>
        public static readonly IReadOnlyList<IReadOnlyList<string>> Requests = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "Hola, soy {name}. Hice el pedido {num} de {qty} unidades del artículo {code} por un total de {total} EUR. ¿Me pueden confirmar los datos y decirme cuándo se enviará? Gracias.",
                "Bonjour, je m'appelle {name}. J'ai passé la commande {num} pour {qty} unités de l'article {code}, pour un total de {total} EUR. Pouvez-vous me confirmer ces informations et me dire quand elle sera expédiée ? Merci.",
                "Hallo, mein Name ist {name}. Ich habe die Bestellung {num} über {qty} Stück des Artikels {code} zu einem Gesamtbetrag von {total} EUR aufgegeben. Können Sie mir die Angaben bestätigen und sagen, wann die Bestellung verschickt wird? Danke.",
                "Olá, meu nome é {name}. Fiz o pedido {num} de {qty} unidades do artigo {code}, no valor total de {total} EUR. Vocês podem confirmar os dados e me dizer quando o pedido será enviado? Agradeço desde já.",
                "Buongiorno, sono {name}. Ho effettuato l'ordine {num} di {qty} unità dell'articolo {code}, per un totale di {total} EUR. Potete confermarmi i dati e dirmi quando verrà spedito? Grazie."
            },
            new List<string>
            {
                "Buenos días. Me llamo {name} y quiero devolver {qty} unidades del artículo {code} de mi pedido {num}. Según mis cálculos, el reembolso sería de {total} EUR. ¿Es correcto? ¿Cuánto tarda el reembolso?",
                "Bonjour, je suis {name} et je souhaite retourner {qty} unités de l'article {code} de ma commande {num}. D'après mes calculs, le remboursement serait de {total} EUR. Est-ce correct ? Combien de temps faut-il pour être remboursé ?",
                "Guten Tag, ich bin {name} und möchte {qty} Stück des Artikels {code} aus meiner Bestellung {num} zurückschicken. Nach meiner Rechnung beträgt die Erstattung {total} EUR. Stimmt das? Wie lange dauert die Erstattung?",
                "Bom dia. Meu nome é {name} e quero devolver {qty} unidades do artigo {code} do meu pedido {num}. Pelas minhas contas, o reembolso seria de {total} EUR. Está correto? Quanto tempo demora o reembolso?",
                "Buongiorno, sono {name} e vorrei restituire {qty} unità dell'articolo {code} del mio ordine {num}. Secondo i miei calcoli il rimborso sarebbe di {total} EUR. È corretto? Quanto tempo ci vuole per il rimborso?"
            },
            new List<string>
            {
                "Hola, les escribe {name}. En la factura {num} nos cobran {total} EUR por {qty} licencias del plan {code}. ¿Es correcto el importe? ¿Y cuál es el plazo de pago?",
                "Bonjour, ici {name}. Sur la facture {num}, vous nous facturez {total} EUR pour {qty} licences de l'offre {code}. Le montant est-il correct ? Et quel est le délai de paiement ?",
                "Hallo, hier ist {name}. Auf der Rechnung {num} berechnen Sie uns {total} EUR für {qty} Lizenzen des Tarifs {code}. Ist der Betrag richtig? Und wie lange ist das Zahlungsziel?",
                "Olá, aqui é {name}. Na fatura {num}, vocês nos cobram {total} EUR por {qty} licenças do plano {code}. O valor está correto? E qual é o prazo de pagamento?",
                "Buongiorno, sono {name}. Nella fattura {num} ci addebitate {total} EUR per {qty} licenze del piano {code}. L'importo è corretto? E qual è il termine di pagamento?"
            }
        };

        /// <summary>
        /// Replies per scenario, in bank order without English. Slots: {name}, {num}, {qty}, {code}, {total}, {days}.
        /// </summary>
        public static readonly IReadOnlyList<IReadOnlyList<string>> Replies = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "Hola, {name}:\n\nGracias por su mensaje. Le confirmo los datos de su pedido {num}: {qty} unidades del artículo {code}, por un total de {total} EUR. Los pedidos se envían en un plazo de {days} días hábiles desde el pago, y recibirá un correo con el número de seguimiento cuando el paquete salga de nuestro almacén.\n\nUn saludo,\nEl equipo de atención al cliente",
                "Bonjour {name},\n\nMerci pour votre message. Je vous confirme les détails de votre commande {num} : {qty} unités de l'article {code}, pour un total de {total} EUR. Les commandes sont expédiées sous {days} jours ouvrés après le paiement, et vous recevrez un e-mail avec le numéro de suivi dès que le colis quittera notre entrepôt.\n\nCordialement,\nLe service client",
                "Hallo {name},\n\nvielen Dank für Ihre Nachricht. Gerne bestätige ich Ihnen die Angaben zu Ihrer Bestellung {num}: {qty} Stück des Artikels {code} zu einem Gesamtbetrag von {total} EUR. Bestellungen werden innerhalb von {days} Werktagen nach Zahlungseingang verschickt. Sobald das Paket unser Lager verlässt, erhalten Sie eine E-Mail mit der Sendungsnummer.\n\nMit freundlichen Grüßen\nIhr Kundenservice",
                "Olá, {name},\n\nObrigado pela sua mensagem. Confirmo os dados do seu pedido {num}: {qty} unidades do artigo {code}, no valor total de {total} EUR. Os pedidos são enviados em até {days} dias úteis após o pagamento, e você receberá um e-mail com o código de rastreamento assim que o pacote sair do nosso armazém.\n\nAtenciosamente,\nEquipe de atendimento ao cliente",
                "Buongiorno {name},\n\ngrazie per il suo messaggio. Le confermo i dati del suo ordine {num}: {qty} unità dell'articolo {code}, per un totale di {total} EUR. Gli ordini vengono spediti entro {days} giorni lavorativi dal pagamento e riceverà un'e-mail con il numero di tracciamento non appena il pacco lascerà il nostro magazzino.\n\nCordiali saluti,\nIl servizio clienti"
            },
            new List<string>
            {
                "Buenos días, {name}:\n\nHemos registrado su solicitud de devolución para el pedido {num}: {qty} unidades del artículo {code}. El importe del reembolso es de {total} EUR, tal como usted indica. El reembolso se abona en un plazo de {days} días desde que los artículos devueltos llegan a nuestro almacén.\n\nUn saludo,\nEl equipo de atención al cliente",
                "Bonjour {name},\n\nNous avons bien enregistré votre demande de retour pour la commande {num} : {qty} unités de l'article {code}. Le montant du remboursement est bien de {total} EUR. Le remboursement est versé dans un délai de {days} jours après la réception des articles retournés dans notre entrepôt.\n\nCordialement,\nLe service client",
                "Guten Tag {name},\n\nwir haben Ihre Rücksendung für die Bestellung {num} erfasst: {qty} Stück des Artikels {code}. Der Erstattungsbetrag liegt, wie von Ihnen berechnet, bei {total} EUR. Die Erstattung erfolgt innerhalb von {days} Tagen, nachdem die zurückgeschickten Artikel in unserem Lager eingegangen sind.\n\nMit freundlichen Grüßen\nIhr Kundenservice",
                "Bom dia, {name},\n\nRegistramos a sua solicitação de devolução referente ao pedido {num}: {qty} unidades do artigo {code}. O valor do reembolso é de {total} EUR, como você calculou. O reembolso é pago em até {days} dias após a chegada dos artigos devolvidos ao nosso armazém.\n\nAtenciosamente,\nEquipe de atendimento ao cliente",
                "Buongiorno {name},\n\nabbiamo registrato la sua richiesta di reso per l'ordine {num}: {qty} unità dell'articolo {code}. L'importo del rimborso è di {total} EUR, come da lei calcolato. Il rimborso viene effettuato entro {days} giorni dall'arrivo degli articoli resi nel nostro magazzino.\n\nCordiali saluti,\nIl servizio clienti"
            },
            new List<string>
            {
                "Hola, {name}:\n\nHe revisado la factura {num}. El importe de {total} EUR corresponde a {qty} licencias del plan {code}, así que es correcto. El plazo de pago es de {days} días desde la fecha de la factura.\n\nUn saludo,\nEl equipo de facturación",
                "Bonjour {name},\n\nJ'ai vérifié la facture {num}. Le montant de {total} EUR correspond à {qty} licences de l'offre {code} : il est donc correct. Le délai de paiement est de {days} jours à compter de la date de la facture.\n\nCordialement,\nLe service facturation",
                "Hallo {name},\n\nich habe die Rechnung {num} geprüft. Der Betrag von {total} EUR entspricht {qty} Lizenzen des Tarifs {code} und ist damit korrekt. Das Zahlungsziel beträgt {days} Tage ab dem Rechnungsdatum.\n\nMit freundlichen Grüßen\nIhre Buchhaltung",
                "Olá, {name},\n\nVerifiquei a fatura {num}. O valor de {total} EUR corresponde a {qty} licenças do plano {code}, portanto está correto. O prazo de pagamento é de {days} dias a partir da data da fatura.\n\nAtenciosamente,\nEquipe de faturamento",
                "Buongiorno {name},\n\nho controllato la fattura {num}. L'importo di {total} EUR corrisponde a {qty} licenze del piano {code}, quindi è corretto. Il termine di pagamento è di {days} giorni dalla data della fattura.\n\nCordiali saluti,\nL'ufficio fatturazione"
            }
        };

        /// <summary>
        /// The Forgetter model's reply per scenario: a short English answer that also drops the order number, code and
        /// amounts. Slots: {name}, {days}.
        /// </summary>
        public static readonly IReadOnlyList<string> Forgotten = new List<string>
        {
            "Hello {name}, thanks for your message. Your order is confirmed and will ship within {days} business days.",
            "Hello {name}, your return is registered. The refund is paid within {days} days after the items arrive.",
            "Hello {name}, I have checked the invoice and it is correct. It is payable within {days} days."
        };

        /// <summary>
        /// Opening sentences of a text to translate, each with a command. English first here, then bank order
        /// without English. Slot: {cmd} (inline code in backticks).
        /// </summary>
        public static readonly IReadOnlyList<IReadOnlyList<string>> Openers = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "To install the tool, run {cmd} in a terminal.",
                "Para instalar la herramienta, ejecute {cmd} en una terminal.",
                "Pour installer l'outil, exécutez {cmd} dans un terminal.",
                "Um das Tool zu installieren, führen Sie {cmd} in einem Terminal aus.",
                "Para instalar a ferramenta, execute {cmd} em um terminal.",
                "Per installare lo strumento, esegui {cmd} in un terminale."
            },
            new List<string>
            {
                "To update the client, run {cmd} from the project folder.",
                "Para actualizar el cliente, ejecute {cmd} desde la carpeta del proyecto.",
                "Pour mettre à jour le client, exécutez {cmd} depuis le dossier du projet.",
                "Um den Client zu aktualisieren, führen Sie {cmd} im Projektordner aus.",
                "Para atualizar o cliente, execute {cmd} a partir da pasta do projeto.",
                "Per aggiornare il client, esegui {cmd} dalla cartella del progetto."
            },
            new List<string>
            {
                "Before the first sync, check the installed version with {cmd}.",
                "Antes de la primera sincronización, compruebe la versión instalada con {cmd}.",
                "Avant la première synchronisation, vérifiez la version installée avec {cmd}.",
                "Prüfen Sie vor der ersten Synchronisierung die installierte Version mit {cmd}.",
                "Antes da primeira sincronização, verifique a versão instalada com {cmd}.",
                "Prima della prima sincronizzazione, controlla la versione installata con {cmd}."
            }
        };

        /// <summary>
        /// Further sentences, English first, then bank order without English. Slots: {size} (number and MB), {min},
        /// {url}, {name}, {gb} (number and GB), {keep}, {ms} (number and ms), {flag}, {value} (inline code), {amt}
        /// (number and EUR), {km} (number and km).
        /// </summary>
        public static readonly IReadOnlyList<IReadOnlyList<string>> Sentences = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "The download is {size} and usually takes about {min} minutes.",
                "La descarga ocupa {size} y suele tardar unos {min} minutos.",
                "Le téléchargement fait {size} et prend généralement environ {min} minutes.",
                "Der Download ist {size} groß und dauert normalerweise etwa {min} Minuten.",
                "O download tem {size} e normalmente leva cerca de {min} minutos.",
                "Il download è di {size} e di solito richiede circa {min} minuti."
            },
            new List<string>
            {
                "The full guide is available at {url}.",
                "La guía completa está disponible en {url}.",
                "Le guide complet est disponible à l'adresse {url}.",
                "Die vollständige Anleitung finden Sie unter {url}.",
                "O guia completo está disponível em {url}.",
                "La guida completa è disponibile all'indirizzo {url}."
            },
            new List<string>
            {
                "If something goes wrong, contact {name} from the support team.",
                "Si algo sale mal, póngase en contacto con {name}, del equipo de soporte.",
                "En cas de problème, contactez {name} de l'équipe d'assistance.",
                "Wenn etwas schiefgeht, wenden Sie sich an {name} vom Support-Team.",
                "Se algo der errado, entre em contato com {name}, da equipe de suporte.",
                "Se qualcosa va storto, contatta {name} del team di assistenza."
            },
            new List<string>
            {
                "The service stores up to {gb} per account and keeps backups for {keep} days.",
                "El servicio almacena hasta {gb} por cuenta y conserva las copias de seguridad durante {keep} días.",
                "Le service stocke jusqu'à {gb} par compte et conserve les sauvegardes pendant {keep} jours.",
                "Der Dienst speichert bis zu {gb} pro Konto und bewahrt Sicherungen {keep} Tage lang auf.",
                "O serviço armazena até {gb} por conta e mantém os backups por {keep} dias.",
                "Il servizio memorizza fino a {gb} per account e conserva i backup per {keep} giorni."
            },
            new List<string>
            {
                "Each request must finish within {ms}, or it is retried once.",
                "Cada solicitud debe completarse en un máximo de {ms}; de lo contrario, se reintenta una vez.",
                "Chaque requête doit se terminer en {ms} au maximum, sinon elle est relancée une fois.",
                "Jede Anfrage muss innerhalb von {ms} abgeschlossen sein, sonst wird sie einmal wiederholt.",
                "Cada solicitação deve terminar em até {ms}; caso contrário, ela é repetida uma vez.",
                "Ogni richiesta deve completarsi entro {ms}, altrimenti viene ripetuta una volta."
            },
            new List<string>
            {
                "Set the option {flag} to {value} before you start the import.",
                "Antes de iniciar la importación, establezca la opción {flag} en {value}.",
                "Avant de lancer l'importation, définissez l'option {flag} sur {value}.",
                "Setzen Sie die Option {flag} auf {value}, bevor Sie den Import starten.",
                "Antes de iniciar a importação, defina a opção {flag} como {value}.",
                "Prima di avviare l'importazione, imposta l'opzione {flag} su {value}."
            },
            new List<string>
            {
                "Delivery is free for orders over {amt} within {km} of the warehouse.",
                "El envío es gratuito para pedidos de más de {amt} en un radio de {km} del almacén.",
                "La livraison est gratuite pour les commandes de plus de {amt} dans un rayon de {km} autour de l'entrepôt.",
                "Die Lieferung ist für Bestellungen über {amt} im Umkreis von {km} um das Lager kostenlos.",
                "A entrega é gratuita para pedidos acima de {amt} em um raio de {km} do armazém.",
                "La consegna è gratuita per gli ordini superiori a {amt} entro {km} dal magazzino."
            }
        };
    }
}
